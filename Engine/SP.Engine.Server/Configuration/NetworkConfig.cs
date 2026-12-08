namespace SP.Engine.Server.Configuration;

public sealed class NetworkConfig
{
    /// <summary>
    /// 소켓 송신 타임아웃
    /// </summary>
    public int SendTimeoutMs { get; set; } = 5_000;
    /// <summary>
    /// 소켓 수신 버퍼 크기
    /// </summary>
    public int ReceiveBufferSize { get; set; } = 64 * 1024;
    /// <summary>
    /// 소켓 송신 버퍼 크기
    /// </summary>
    public int SendBufferSize { get; set; } = 4 * 1024;
    /// <summary>
    /// 단일 패킷 최대 허용 크기
    /// </summary>
    public int MaxPayloadLength { get; set; } = 64 * 1024;

    /// <summary>
    /// Keep-alive 사용 여부
    /// </summary>
    public bool EnableKeepAlive { get; set; } = true;
    /// <summary>
    /// Keep-alive 시작 대기 시간
    /// </summary>
    public int KeepAliveTimeSec { get; set; } = 30;
    /// <summary>
    /// Keep-alive 재시도 간격
    /// </summary>
    public int KeepAliveIntervalSec { get; set; } = 2;
    
    /// <summary>
    /// 패킷 암호화 사용 여부
    /// </summary>
    public bool UseEncrypt { get; set; } = true;
    /// <summary>
    /// 패킷 압축 사용 여부
    /// </summary>
    public bool UseCompress { get; set; } = false;
    /// <summary>
    /// 압축을 시도할 최소 패킷 크기 (Bytes)
    /// </summary>
    public ushort CompressionThreshold { get; set; } = 512;
    
    /// <summary>
    /// 최대 재전송 횟수
    /// </summary>
    public int ReliableMaxRetransmitCount { get; set; } = 5;
    /// <summary>
    /// 초기 재전송 타임아웃 
    /// </summary>
    public int ReliableInitialRetransmitTimeoutMs { get; set; } = 500;
    /// <summary>
    /// Delayed ACK 대기 시간 (송신 데이터가 없을 때)
    /// </summary>
    public int ReliableMaxAckDelayMs { get; set; } = 50;
    /// <summary>
    /// ACK 없이 수신 가능한 최대 패킷 수 (도달 시 즉시 ACK)
    /// </summary>
    public int ReliableAckFrequency { get; set; } = 10;
    /// <summary>
    /// 순서 어긋난 패킷을 보관할 최대 갯수
    /// </summary>
    public int ReliableMaxOutOfOrderCount { get; set; } = 1024;
    /// <summary>
    /// 신뢰성 전송에서 동시에 전송할 수 있는 패킷 수 
    /// </summary>
    public int ReliableInFlightLimit { get; set; } = 2048;
    /// <summary>
    /// 신뢰성 전송에서 오프라인 시 전송 대기할 수 있는 패킷 수
    /// </summary>
    public int ReliablePendingQueueCapacity { get; set; } = 1024;
    
    /// <summary>
    /// UDP 활성화 여부
    /// </summary>
    public bool EnableUdp { get; set; } = true;
    /// <summary>
    /// 최소 전송 단위 (MTU)
    /// </summary>
    public ushort UdpMinMtu { get; set; } = 576;
    /// <summary>
    /// 최대 전송 단위 (MTU)
    /// </summary>
    public ushort UdpMaxMtu { get; set; } = 1400;
    /// <summary>
    /// UDP 소켓 송신 버퍼 크기
    /// </summary>
    public int UdpSendBufferSize { get; set; } = 1024 * 1024;
    /// <summary>
    /// UDP 소켓 수신 버퍼 크기
    /// </summary>
    public int UdpReceiveBufferSize { get; set; } = 1024 * 1024;
    /// <summary>
    /// UDP 파편화 조립기 정리 주기
    /// </summary>
    public int FragmentAssemblerCleanupPeriodSec { get; set; } = 3;
    /// <summary>
    /// UDP 파편화 조립기 정리 타임아웃
    /// </summary>
    public int FragmentAssemblerCleanupTimeoutSec { get; set; } = 3;
    /// <summary>
    /// UDP 파편화 조립기 대기 메시지 임계치
    /// </summary>
    public int FragmentAssemblerPendingMessageThreshold { get; set; } = 100;
}
