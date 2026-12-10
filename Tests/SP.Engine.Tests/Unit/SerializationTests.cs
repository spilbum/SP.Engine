using SP.Core.Serialization;
using SP.Engine.Runtime.Channel;
using SP.Engine.Runtime.Protocol;
using Xunit;

namespace SP.Engine.Tests.Unit;

[ProtocolData(5001)]
public partial class UnitFixedPacket
{
    public long Timestamp;
    public int EntityId;
    public float X;
    public float Y;
    public bool Active;
}

[ProtocolData(5002, Channel = ChannelKind.Unreliable, Encrypt = Toggle.Off)]
public partial class UnitVariablePacket
{
    public long SessionId;
    public string Name = string.Empty;
    public byte[]? Payload;
    public int[] Values = Array.Empty<int>();
}

[Trait("Category", "Unit")]
public sealed class SerializationTests
{
    [Fact]
    public void SourceGenerator_FixedPacket_Roundtrip_PreservesAllFields()
    {
        var input = new UnitFixedPacket
        {
            Timestamp = 987654321012345L,
            EntityId = 42,
            X = 12.5f,
            Y = -99.25f,
            Active = true
        };

        Span<byte> buffer = stackalloc byte[256];
        var writer = new NetWriter(buffer);
        input.Serialize(ref writer);

        var output = new UnitFixedPacket();
        var reader = new NetReader(writer.WrittenSpan);
        output.Deserialize(ref reader);

        Assert.Equal(0, reader.Remaining);
        Assert.Equal(input.Timestamp, output.Timestamp);
        Assert.Equal(input.EntityId, output.EntityId);
        Assert.Equal(input.X, output.X);
        Assert.Equal(input.Y, output.Y);
        Assert.Equal(input.Active, output.Active);
    }

    [Fact]
    public void SourceGenerator_VariablePacket_Roundtrip_PreservesStringsAndArrays()
    {
        var input = new UnitVariablePacket
        {
            SessionId = 123456789L,
            Name = "SP.Engine_유저_01",
            Payload = new byte[] { 1, 2, 3, 250, 255 },
            Values = new[] { -10, 0, 100, 99999 }
        };

        var buffer = new byte[1024];
        var writer = new NetWriter(buffer);
        input.Serialize(ref writer);

        var output = new UnitVariablePacket();
        var reader = new NetReader(writer.WrittenSpan);
        output.Deserialize(ref reader);

        Assert.Equal(0, reader.Remaining);
        Assert.Equal(input.SessionId, output.SessionId);
        Assert.Equal(input.Name, output.Name);
        Assert.Equal(input.Payload, output.Payload);
        Assert.Equal(input.Values, output.Values);
        Assert.Equal(ChannelKind.Unreliable, output.Channel);
    }

    [Fact]
    public void SourceGenerator_VariablePacket_NullArray_Roundtrip()
    {
        var input = new UnitVariablePacket
        {
            SessionId = 77L,
            Name = string.Empty,
            Payload = null,
            Values = Array.Empty<int>()
        };

        var buffer = new byte[256];
        var writer = new NetWriter(buffer);
        input.Serialize(ref writer);

        var output = new UnitVariablePacket { Payload = new byte[] { 9 } };
        var reader = new NetReader(writer.WrittenSpan);
        output.Deserialize(ref reader);

        Assert.Equal(0, reader.Remaining);
        Assert.Equal(77L, output.SessionId);
        Assert.Equal(string.Empty, output.Name);
        Assert.True(output.Payload == null || output.Payload.Length == 0);
        Assert.Empty(output.Values);
    }
}
