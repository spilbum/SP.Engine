using System.Text.Json;
using BenchmarkDotNet.Attributes;
using SP.Core.Serialization;
using SP.Engine.Runtime.Protocol;

namespace SP.Engine.Benchmarks.Micro.Benchmarks;

[ProtocolData(1001)]
public partial class SmallFixedPacket
{
    public long TimestampTicks;
    public int EntityId;
    public float PosX;
    public float PosY;
    public float PosZ;
    public byte StateFlags;
}

[ProtocolData(1002)]
public partial class VariablePayloadPacket
{
    public long SessionId;
    public string PlayerName = string.Empty;
    public string Message = string.Empty;
    public int[] ItemIds = [];
}

[MemoryDiagnoser]
public class SerializationBenchmarks
{
    private byte[] _buffer = null!;
    private byte[] _smallSerialized = null!;
    private byte[] _variableSerialized = null!;
    private byte[] _smallJsonBytes = null!;
    private byte[] _variableJsonBytes = null!;

    private SmallFixedPacket _smallPacket = null!;
    private VariablePayloadPacket _variablePacket = null!;

    private SmallFixedPacket _smallOut = null!;
    private VariablePayloadPacket _variableOut = null!;

    [GlobalSetup]
    public void Setup()
    {
        _buffer = new byte[4096];

        _smallPacket = new SmallFixedPacket
        {
            TimestampTicks = 123456789012345L,
            EntityId = 42,
            PosX = 123.45f,
            PosY = 67.89f,
            PosZ = -10.5f,
            StateFlags = 0x07
        };

        _variablePacket = new VariablePayloadPacket
        {
            SessionId = 9876543210L,
            PlayerName = "Player_Alpha_01",
            Message = "Hello SP.Engine micro benchmark payload!",
            ItemIds = [101, 202, 303, 404, 505, 606, 707, 808]
        };

        _smallOut = new SmallFixedPacket();
        _variableOut = new VariablePayloadPacket();

        var smallWriter = new NetWriter(_buffer);
        _smallPacket.Serialize(ref smallWriter);
        _smallSerialized = smallWriter.WrittenSpan.ToArray();

        var varWriter = new NetWriter(_buffer);
        _variablePacket.Serialize(ref varWriter);
        _variableSerialized = varWriter.WrittenSpan.ToArray();

        _smallJsonBytes = JsonSerializer.SerializeToUtf8Bytes(_smallPacket);
        _variableJsonBytes = JsonSerializer.SerializeToUtf8Bytes(_variablePacket);
    }

    [Benchmark(Description = "SourceGen Serialize (Small Fixed)")]
    public int SourceGen_Serialize_Small()
    {
        var writer = new NetWriter(_buffer);
        _smallPacket.Serialize(ref writer);
        return writer.WrittenCount;
    }

    [Benchmark(Description = "SourceGen Deserialize (Small Fixed)")]
    public int SourceGen_Deserialize_Small()
    {
        var reader = new NetReader(_smallSerialized);
        _smallOut.Deserialize(ref reader);
        return _smallOut.EntityId;
    }

    [Benchmark(Description = "SourceGen Serialize (Variable)")]
    public int SourceGen_Serialize_Variable()
    {
        var writer = new NetWriter(_buffer);
        _variablePacket.Serialize(ref writer);
        return writer.WrittenCount;
    }

    [Benchmark(Description = "SourceGen Deserialize (Variable)")]
    public long SourceGen_Deserialize_Variable()
    {
        var reader = new NetReader(_variableSerialized);
        _variableOut.Deserialize(ref reader);
        return _variableOut.SessionId;
    }

    [Benchmark(Description = "NetWriter/NetReader Raw Primitives")]
    public int Raw_NetWriter_NetReader_Roundtrip()
    {
        var writer = new NetWriter(_buffer);
        writer.WriteInt64(_smallPacket.TimestampTicks);
        writer.WriteInt32(_smallPacket.EntityId);
        writer.WriteSingle(_smallPacket.PosX);
        writer.WriteSingle(_smallPacket.PosY);
        writer.WriteSingle(_smallPacket.PosZ);
        writer.WriteByte(_smallPacket.StateFlags);

        var reader = new NetReader(writer.WrittenSpan);
        _ = reader.ReadInt64();
        var id = reader.ReadInt32();
        _ = reader.ReadSingle();
        _ = reader.ReadSingle();
        _ = reader.ReadSingle();
        _ = reader.ReadByte();
        return id;
    }

    [Benchmark(Description = "System.Text.Json Serialize (Small Fixed, Baseline)")]
    public byte[] Json_Serialize_Small()
        => JsonSerializer.SerializeToUtf8Bytes(_smallPacket);

    [Benchmark(Description = "System.Text.Json Deserialize (Small Fixed, Baseline)")]
    public SmallFixedPacket? Json_Deserialize_Small()
        => JsonSerializer.Deserialize<SmallFixedPacket>(_smallJsonBytes);

    [Benchmark(Description = "System.Text.Json Serialize (Variable, Baseline)")]
    public byte[] Json_Serialize_Variable()
        => JsonSerializer.SerializeToUtf8Bytes(_variablePacket);

    [Benchmark(Description = "System.Text.Json Deserialize (Variable, Baseline)")]
    public VariablePayloadPacket? Json_Deserialize_Variable()
        => JsonSerializer.Deserialize<VariablePayloadPacket>(_variableJsonBytes);
}
