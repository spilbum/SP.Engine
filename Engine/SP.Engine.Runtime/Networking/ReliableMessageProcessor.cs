using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using SP.Core;

namespace SP.Engine.Runtime.Networking
{
    public class RetransmissionTrackerPool
    {
        private readonly ConcurrentQueue<RetransmissionTracker> _pool = new ConcurrentQueue<RetransmissionTracker>();

        public RetransmissionTracker Rent(TcpMessage message, int initialRtoMs, int maxAttempts)
        {
            if (!_pool.TryDequeue(out var tracker))
                return new RetransmissionTracker(message, initialRtoMs, maxAttempts);
                    
            tracker.Reset(message, initialRtoMs, maxAttempts);
            return tracker;   
        }

        public void Return(RetransmissionTracker tracker)
        {
            tracker.Clear();
            _pool.Enqueue(tracker);   
        }

        public void Clear()
        {
            _pool.Clear();
        }
    }
    
    public class RetransmissionTracker
    {
        private int _maxAttempts;
        private int _currentRtoMs;
        private long _nextTimeoutTicks;

        public TcpMessage Message { get; private set; }
        public int CurrentAttempt { get; private set; }

        public RetransmissionTracker(TcpMessage message, int initialRtoMs, int maxAttempts)
        {
            Reset(message, initialRtoMs, maxAttempts);
        }

        public void Reset(int initialRtoMs)
        {
            Reset(Message, initialRtoMs, _maxAttempts);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsTimeout(DateTime nowUtc)
            => nowUtc.Ticks >= Volatile.Read(ref _nextTimeoutTicks);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ScheduleNextTimeout(DateTime nowUtc)
        {
            var timeoutUtc = nowUtc.AddMilliseconds(_currentRtoMs);
            Volatile.Write(ref _nextTimeoutTicks, timeoutUtc.Ticks);
        }

        public bool IsExhausted => CurrentAttempt >= _maxAttempts;

        public void RecordRetryAttempt(int nextRtoMs, DateTime nowUtc)
        {
            CurrentAttempt++;
            _currentRtoMs = nextRtoMs;
            ScheduleNextTimeout(nowUtc);
        }
        
        public void Reset(TcpMessage message, int initialRtoMs, int maxAttempts)
        {
            Message = message;
            CurrentAttempt = 0;
            _currentRtoMs = initialRtoMs;
            _maxAttempts = maxAttempts;
            ScheduleNextTimeout(DateTime.UtcNow);
        }

        public void Clear()
        {
            Message = null;
        }
    }

    public sealed class ReliableSendWindow : IDisposable
    {
        private readonly int _windowSize;
        private readonly int _mask;
        private readonly int _initialRtoMs;
        private readonly int _maxRetransmitCount;
        private readonly int _maxRetransmitPerTick;
        
        private readonly RetransmissionTracker[] _windowSlots;
        private readonly RetransmissionTrackerPool _pool = new RetransmissionTrackerPool();
        private readonly object _lock = new object();
        
        /// <summary>
        /// Ack를 받지 못한 가장 오래된 시퀀스 번호
        /// </summary>
        private long _sendUnaSeq = 1;
        /// <summary>
        /// 현재까지 발송된 가장 높은 시퀀스 번호
        /// </summary>
        private long _sendMaxSeq;
        /// <summary>
        /// 발급 대기 중인 시퀀스 번호
        /// </summary>
        private long _nextReliableSeq;
        private int _disposed;

        public ReliableSendWindow(int windowSize, int initialRtoMs, int maxRetransmitCount, int maxRetransmitPerTick)
        {
            _windowSize = windowSize;
            _mask = windowSize - 1;
            _windowSlots = new RetransmissionTracker[windowSize];
            _initialRtoMs = initialRtoMs;
            _maxRetransmitCount = maxRetransmitCount;
            _maxRetransmitPerTick = maxRetransmitPerTick;
        }

        public bool TryPush(TcpMessage message, out TcpMessage inFlightMessage)
        {
            inFlightMessage = null;
            if (Volatile.Read(ref _disposed) == 1) return false;
            
            var seq = (uint)Interlocked.Increment(ref _nextReliableSeq);
            var unaSeq = (uint)Volatile.Read(ref _sendUnaSeq);
            
            if (seq - unaSeq >= _windowSize)
            {
                Interlocked.Decrement(ref _nextReliableSeq);
                //Console.WriteLine("seq={0}, unaSeq={1}, windowSize={2}", seq, unaSeq, _windowSize);
                return false;
            }
            
            var index = (int)(seq & _mask);
            var newMessage = message.Extract();
            var tracker = _pool.Rent(newMessage, _initialRtoMs, _maxRetransmitCount);
            newMessage.SetSequenceNumber(seq);

            lock (_lock)
            {
                if (_windowSlots[index] != null)
                {
                    newMessage.Dispose();
                    _pool.Return(tracker);
                    Interlocked.Decrement(ref _nextReliableSeq);
                    //Console.WriteLine("_windowSlots[{0}] != null", index);
                    return false;
                }
                
                _windowSlots[index] = tracker;
                
                if (seq > _sendMaxSeq)
                    _sendMaxSeq = seq;
            }
            
            inFlightMessage = newMessage;
            return true;   
        }

        public void Acknowledge(uint nextExpectedSeq)
        {
            if (Volatile.Read(ref _disposed) == 1) return;

            var unaSeq = Volatile.Read(ref _sendUnaSeq);
            if ((int)(nextExpectedSeq - unaSeq) <= 0) return;

            lock (_lock)
            {
                for (var seq = unaSeq; seq != nextExpectedSeq; seq++)
                {
                    var index = (int)(seq & _mask);
                    var tracker = _windowSlots[index];
                    if (tracker == null) continue;
                
                    _windowSlots[index] = null;
                    tracker.Message.Dispose();
                    _pool.Return(tracker); 
                }
                
                Volatile.Write(ref _sendUnaSeq, nextExpectedSeq);
            }
        }

        public TcpMessage PrepareRetransmissions(RtoEstimator rtoEstimator, List<TcpMessage> destinationList)
        {
            if (Volatile.Read(ref _disposed) == 1) throw new ObjectDisposedException(nameof(ReliableMessageProcessor));
            
            TcpMessage failed = null;

            var nowUtc = DateTime.UtcNow;

            lock (_lock)
            {
                var unaSeq = _sendUnaSeq;
                var maxSeq = _sendMaxSeq;
                var proceeded = 0;
                var noTimeoutCount = 0;
                
                for (var seq = unaSeq; seq <= maxSeq; seq++)
                {
                    if (proceeded >= _maxRetransmitPerTick) break;
                    
                    var index = (int)(seq & _mask);
                    var tracker = _windowSlots[index];
                    if (tracker == null) continue;

                    if (!tracker.IsTimeout(nowUtc))
                    {
                        noTimeoutCount++;
                        if (noTimeoutCount >= 10) break;
                        continue;
                    }
                    
                    noTimeoutCount = 0;

                    if (tracker.IsExhausted)
                    {
                        failed = tracker.Message;
                        break;
                    }
                
                    var rtoMs = rtoEstimator.GetRtoMs(tracker.CurrentAttempt);
                    tracker.RecordRetryAttempt(rtoMs, nowUtc);
                
                    destinationList.Add(tracker.Message.Clone());
                    proceeded++;
                }  
            
                return failed;
            }
        }
        
        public void ResetAll()
        {
            if (Volatile.Read(ref _disposed) == 1) return;

            var currUna = Volatile.Read(ref _sendUnaSeq);
            var currMax = Volatile.Read(ref _sendMaxSeq);
            
            for (var seq = currUna; seq <= currMax; seq++)
            {
                var index = (int)(seq & _mask);
                var tracker = Volatile.Read(ref _windowSlots[index]);
                tracker?.Reset(_initialRtoMs);
            }  
        }

        public void Dispose()
        {
            if (Interlocked.CompareExchange(ref _disposed, 1, 0) != 0) return;
            
            for (var i = 0; i < _windowSize; i++)
            {
                var tracker = Interlocked.Exchange(ref _windowSlots[i], null);
                tracker?.Message.Dispose();
            }
                
            _pool.Clear();
            _nextReliableSeq = 0;
        }
    }

    public sealed class RtoEstimator
    {
        private readonly int _minRtoMs;
        private readonly int _maxRtoMs;
        private readonly int _minRtoVarianceMs;
        private readonly double _jitterMultiplier;

        private readonly EwmaFilter _rttVar;
        private readonly EwmaFilter _rttFilter;

        public double SRttMs => _rttFilter.Value;
        public double JitterMs => _rttVar.Value;
        public double LastRttMs { get; private set; }

        public RtoEstimator(double ewmaAlpha, double ewmaBeta, double jitterMultiplier, int minRtoMs = 200, int maxRtoMs = 5000, int minRtoVarianceMs = 100)
        {
            if (minRtoMs < 10) throw new ArgumentException("RTO estimator minRtoMs must be >= 50");
            if (maxRtoMs < minRtoMs) throw new ArgumentException("RTO estimator maxRtoMs must be >= minRtoMs");
            
            _minRtoMs = minRtoMs;
            _maxRtoMs = maxRtoMs;
            _minRtoVarianceMs = minRtoVarianceMs;
            _jitterMultiplier = jitterMultiplier;
            _rttVar = new EwmaFilter(ewmaBeta);
            _rttFilter = new EwmaFilter(ewmaAlpha);
        }

        public void AddSample(double rttMs)
        {
            if (!_rttFilter.IsInitialized)
            {
                _rttFilter.Update(rttMs);
                _rttVar.Update(rttMs/ 2);
            }
            else
            {
                // RTTVAR = (1 - beta) * RTTVAR + beta * |SRTT - R'|
                var delta = Math.Abs(_rttFilter.Value - rttMs);
                _rttVar.Update(delta);
                _rttFilter.Update(rttMs);
            }
            
            LastRttMs = rttMs;
        }

        public int GetRtoMs(int retryCount)
        {
            // RTO = SRTT + max(G, K*RTTVAR)
            var baseRto = _rttFilter.Value + Math.Max(_minRtoVarianceMs, _jitterMultiplier * _rttVar.Value);

            if (double.IsNaN(baseRto) || double.IsInfinity(baseRto) || baseRto <= 0)
            {
                baseRto = _minRtoMs;
            }
            
            var safeRetryCount = Math.Min(retryCount, 10);
            var backoffRto = baseRto * (1 << safeRetryCount);
            
            return (int)Math.Clamp(backoffRto, _minRtoMs, _maxRtoMs);
        }
    }

    public enum ReceiveIngestResult
    {
        Success,
        Buffered,
        Duplicate,
        BufferOverflow,
    }
    
    public sealed class ReceiveSequenceReorderer : IDisposable
    {
        private readonly int _maxOutOfOrderCount;
        private readonly int _mask;
        private uint _nextExpectedSeq = 1;
        private readonly TcpMessage[] _outOfOrderSlots;
        private int _bufferedCount;
        private bool _disposed;

        public uint NextExpectedSeq => _nextExpectedSeq;

        public ReceiveSequenceReorderer(int maxOutOfOrderCount)
        {
            if (maxOutOfOrderCount <= 0 || (maxOutOfOrderCount & (maxOutOfOrderCount - 1)) != 0)
            {
                throw new ArgumentException("MaxOutOfOrderCount must be a power of 2.");
            }
            
            _maxOutOfOrderCount = maxOutOfOrderCount;
            _mask = maxOutOfOrderCount - 1;
            _outOfOrderSlots = new TcpMessage[maxOutOfOrderCount];
        }

        public ReceiveIngestResult TryIngest(TcpMessage message, List<TcpMessage> destinationList)
        {
            if (_disposed) return ReceiveIngestResult.Success;

            var seq = message.SequenceNumber;
            var diff = (int)(seq - _nextExpectedSeq);
            
            if (diff < 0) return ReceiveIngestResult.Duplicate;
            
            if (diff >= _maxOutOfOrderCount || _bufferedCount >= _maxOutOfOrderCount)
            {
                return ReceiveIngestResult.BufferOverflow;
            }

            var index = (int)(seq & _mask);
            
            if (diff > 0)
            {
                if (_outOfOrderSlots[index] != null)
                {
                    return ReceiveIngestResult.Duplicate;
                }
                
                _outOfOrderSlots[index] = message;
                _bufferedCount++;
                return ReceiveIngestResult.Buffered;
            }

            destinationList.Add(message);
            _nextExpectedSeq++;

            while (_bufferedCount > 0)
            {
                var nextIndex = (int)(_nextExpectedSeq & _mask);
                var nextMessage = _outOfOrderSlots[nextIndex];
                if (nextMessage == null) break;

                _outOfOrderSlots[nextIndex] = null;
                _bufferedCount--;
                
                destinationList.Add(nextMessage);
                _nextExpectedSeq++;
            }
                
            return ReceiveIngestResult.Success;
        }
        
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (var i = 0; i < _maxOutOfOrderCount; i++)
            {
                var message = _outOfOrderSlots[i];
                if (message != null)
                {
                    message.Dispose();
                    _outOfOrderSlots[i] = null;
                }
            }
            _bufferedCount = 0;
        }
    }
    
    public class ReliableMessageProcessor : IDisposable
    {
        private readonly ReliableSendWindow _reliableSendWindow;
        private readonly ReceiveSequenceReorderer _receiveSequenceReorderer;
        private readonly RtoEstimator _rtoEstimator;
        private readonly ConcurrentQueue<TcpMessage> _pendingQueue = new ConcurrentQueue<TcpMessage>();
        private int _currentPendingCount;
        private readonly int _pendingQueueCapacity;
        
        public int MaxAckDelayMs { get; private set; }
        public int AckFrequency { get; private set; }
        public uint NextExpectedSeq => _receiveSequenceReorderer.NextExpectedSeq;

        private ReliableMessageProcessor(Builder builder)
        {
            _reliableSendWindow = new ReliableSendWindow(
                builder.InFlightLimit,
                builder.InitialRetransmitTimeoutMs,
                builder.MaxRetransmitCount,
                builder.MaxRetransmitPerTick);
            _pendingQueueCapacity = builder.PendingQueueCapacity;
            _receiveSequenceReorderer = new ReceiveSequenceReorderer(builder.MaxOutOfOrderCount);
            _rtoEstimator = new RtoEstimator(
                builder.EwmaAlpha,
                builder.EwmaBeta,
                builder.JitterMultiplier);
            
            MaxAckDelayMs = builder.MaxAckDelayMs;
            AckFrequency = builder.AckFrequency;
        }

        public static Builder CreateBuilder() => new Builder();

        public bool EnqueuePendingMessage(TcpMessage message)
        {
            if (Interlocked.Increment(ref _currentPendingCount) > _pendingQueueCapacity)
            {
                Interlocked.Decrement(ref _currentPendingCount);
                message.Dispose();
                return false;
            }
            
            var tcp = message.Extract();
            _pendingQueue.Enqueue(tcp);
            return false;
        }

        public bool TryPeekPendingMessage(out TcpMessage message)
            => _pendingQueue.TryPeek(out message);

        public void DequeuePendingMessage()
        {
            if (_pendingQueue.TryDequeue(out var _))
            {
                Interlocked.Decrement(ref _currentPendingCount);
            }
        }

        public bool RegisterInFlight(TcpMessage message, out TcpMessage inFlightMessage)
            => _reliableSendWindow.TryPush(message, out inFlightMessage);

        public void AcknowledgeInFlight(uint nextExpectedSeq)
            => _reliableSendWindow.Acknowledge(nextExpectedSeq);

        public TcpMessage PrepareRetransmissions(List<TcpMessage> destinationList)
            => _reliableSendWindow.PrepareRetransmissions(_rtoEstimator, destinationList);
        
        public ReceiveIngestResult ReceiveIngestMessage(TcpMessage message, List<TcpMessage> destinationList)
            => _receiveSequenceReorderer.TryIngest(message, destinationList);

        public void ResetInFlightMessages()
            => _reliableSendWindow.ResetAll();
        
        public void AddRtoSample(double rttMs) => _rtoEstimator.AddSample(rttMs);

        public void Dispose()
        {
            while (_pendingQueue.TryDequeue(out var message)) message.Dispose();
            _reliableSendWindow.Dispose();
            _receiveSequenceReorderer.Dispose();
        }

        public sealed class Builder
        {
            internal int InFlightLimit { get; private set; } = 2048;
            internal int PendingQueueCapacity { get; private set; } = 1024;
            internal int MaxOutOfOrderCount { get; private set; } = 128;
            internal int MaxRetransmitCount { get; private set; } = 3;
            internal int InitialRetransmitTimeoutMs { get; private set; } = 500;
            internal int MaxAckDelayMs { get; private set; } = 30;
            internal int AckFrequency { get; private set; } = 10;
            internal double JitterMultiplier { get; private set; } = 4.0;
            internal double EwmaAlpha { get; private set; } = 0.125;
            internal double EwmaBeta { get; private set; } = 0.25;
            internal int MaxRetransmitPerTick { get; private set; } = 2;
            
            internal Builder() {}

            public Builder SetInFlightLimit(int limit)
            {
                if (limit <= 0 || (limit & (limit - 1)) != 0)
                {
                    throw new ArgumentException("InFlightLimit must be a power of 2.");
                }
                
                InFlightLimit = limit;
                return this;
            }

            public Builder SetPendingQueueCapacity(int capacity)
            {
                if (capacity <= 0) throw new ArgumentException("Capacity must be greater than zero.");
                PendingQueueCapacity = capacity;
                return this;
            }

            public Builder SetRetransmitPolicy(int maxCount, int timeoutMs)
            {
                MaxRetransmitCount = maxCount > 0 ? maxCount : 3;
                InitialRetransmitTimeoutMs = timeoutMs > 0 ? timeoutMs : 500;
                return this;
            }

            public Builder SetAckPolicy(int delayMs, int frequency)
            {
                MaxAckDelayMs = delayMs > 0 ? delayMs : 30;
                AckFrequency = frequency > 0 ? frequency : 10;
                return this;
            }
            
            private int GetNextPowerOfTwo(int value)
            {
                var n = value - 1;
                n |= n >> 1;
                n |= n >> 2;
                n |= n >> 4;
                n |= n >> 8;
                n |= n >> 16;
                return n + 1;
            }

            public Builder SetMaxOutOfOrderCount(int count)
            {
                MaxOutOfOrderCount = count > 0 ? GetNextPowerOfTwo(count) : 128;
                return this;
            }
            
            public Builder SetRtoConfig(double jitterMultiplier = 4.0, double ewmaAlpha = 0.125, double ewmaBeta = 0.25, int maxRetransmitPerTick = 2)
            {
                JitterMultiplier = jitterMultiplier;
                EwmaAlpha = ewmaAlpha;
                EwmaBeta = ewmaBeta;
                MaxRetransmitPerTick = maxRetransmitPerTick > 0 ? maxRetransmitPerTick : 2;
                return this;
            }

            public ReliableMessageProcessor Build()
            {
                return new ReliableMessageProcessor(this);
            }
        }
    }
}
