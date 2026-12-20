using System.Collections.Concurrent;
using System.Text.Json;
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Framework;

public static class PacketCodec
{
    private static readonly ConcurrentDictionary<Type, Type> PacketTypes = new();

    public static DataPacket CreatePacket(Type valueType, object value, DataReference? reference = null)
    {
        ArgumentNullException.ThrowIfNull(valueType);
        ArgumentNullException.ThrowIfNull(value);
        if (!valueType.IsInstanceOfType(value))
            throw new ArgumentException(
                $"Packet payload must be assignable to {valueType}, not {value.GetType()}.",
                nameof(value)
            );
        return (DataPacket)Activator.CreateInstance(PacketType(valueType), value, reference)!;
    }

    public static byte[] Encode(Type valueType, DataPacket packet)
    {
        ArgumentNullException.ThrowIfNull(valueType);
        ArgumentNullException.ThrowIfNull(packet);
        if (!valueType.IsInstanceOfType(packet.Payload))
            throw new ArgumentException(
                $"Packet payload must be assignable to {valueType}, not {packet.Payload.GetType()}.",
                nameof(packet)
            );
        var packetType = PacketType(valueType);
        var typed = packet.GetType() == packetType ? packet : CreatePacket(valueType, packet.Payload, packet.Reference);
        return JsonSerializer.SerializeToUtf8Bytes(typed, packetType, WorkflowJson.Options);
    }

    public static DataPacket Decode(Type valueType, ReadOnlySpan<byte> utf8Json)
    {
        ArgumentNullException.ThrowIfNull(valueType);
        var packetType = PacketType(valueType);
        return
            JsonSerializer.Deserialize(utf8Json, packetType, WorkflowJson.Options)
                is DataPacket { Payload: not null } packet
            ? packet
            : throw new JsonException("A packet needs a value.");
    }

    public static DataPacket<T> Decode<T>(ReadOnlySpan<byte> utf8Json)
        where T : notnull =>
        JsonSerializer.Deserialize<DataPacket<T>>(utf8Json, WorkflowJson.Options) is { Value: not null } packet
            ? packet
            : throw new JsonException("A packet needs a value.");

    private static Type PacketType(Type valueType) =>
        PacketTypes.GetOrAdd(valueType, static type => typeof(DataPacket<>).MakeGenericType(type));
}
