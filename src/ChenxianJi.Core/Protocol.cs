using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChenxianJi.Core;

public enum ActionKind : byte
{
    None = 0,
    SwordSlash = 1,
    CastSpell = 2,
    Dodge = 3,
    Interact = 4,
}

public sealed class ClientJoinMessage
{
    public string Name { get; set; } = "无名散修";
}

public sealed class ClientInputMessage
{
    [JsonPropertyName("mx")] public float MoveX { get; set; }
    [JsonPropertyName("mz")] public float MoveZ { get; set; }
    [JsonPropertyName("ax")] public float AimX { get; set; }
    [JsonPropertyName("az")] public float AimZ { get; set; } = 1f;
    [JsonPropertyName("el")] public ElementType Element { get; set; } = ElementType.Frost;
    [JsonPropertyName("ac")] public ActionKind Action { get; set; } = ActionKind.None;
}

public sealed class ClientMortalActionMessage
{
    public string SiteId { get; set; } = "";
    public string Action { get; set; } = "";
}

public sealed class ActorSnapshot
{
    [JsonPropertyName("i")] public int Id { get; set; }
    [JsonPropertyName("n")] public string Name { get; set; } = "";
    [JsonPropertyName("b")] public bool IsBot { get; set; }
    [JsonPropertyName("r")] public int RealmRank { get; set; }
    [JsonPropertyName("h")] public int Hp { get; set; }
    [JsonPropertyName("mh")] public int MaxHp { get; set; }
    [JsonPropertyName("s")] public int Spirit { get; set; }
    [JsonPropertyName("ms")] public int MaxSpirit { get; set; }
    [JsonPropertyName("x")] public float X { get; set; }
    [JsonPropertyName("z")] public float Z { get; set; }
    [JsonPropertyName("fx")] public float FacingX { get; set; }
    [JsonPropertyName("fz")] public float FacingZ { get; set; } = 1f;
    [JsonPropertyName("el")] public ElementType Element { get; set; } = ElementType.Frost;
    [JsonPropertyName("mk")] public ElementType MarkedElement { get; set; } = ElementType.None;
    [JsonPropertyName("dt")] public float DodgeTimer { get; set; }
    [JsonPropertyName("at")] public float AttackTimer { get; set; }
}

public sealed class CombatEffectEvent
{
    [JsonPropertyName("id")] public int EventId { get; set; }
    [JsonPropertyName("src")] public int SourceActorId { get; set; }
    [JsonPropertyName("k")] public ActionKind Kind { get; set; }
    [JsonPropertyName("el")] public ElementType Element { get; set; }
    [JsonPropertyName("x")] public float X { get; set; }
    [JsonPropertyName("z")] public float Z { get; set; }
    [JsonPropertyName("dx")] public float DirX { get; set; }
    [JsonPropertyName("dz")] public float DirZ { get; set; }
    [JsonPropertyName("l")] public string Label { get; set; } = "";
}

public sealed class ServerWelcomeMessage
{
    public int PlayerId { get; set; }
    public string ZoneName { get; set; } = "尘仙山门 · 凡居坊与问剑台";
}

public sealed class ServerNoticeMessage
{
    public string Text { get; set; } = "";
}

public sealed class WorldSnapshotMessage
{
    [JsonPropertyName("t")] public long Tick { get; set; }
    [JsonPropertyName("o")] public int OnlinePlayers { get; set; }
    [JsonPropertyName("a")] public List<ActorSnapshot> Actors { get; set; } = [];
    [JsonPropertyName("e")] public List<CombatEffectEvent> Events { get; set; } = [];
}

public static class WirePacket
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    };

    public const byte TypeJoin = 1;
    public const byte TypeInput = 2;
    public const byte TypeWelcome = 3;
    public const byte TypeSnapshot = 4;
    public const byte TypeMortalAction = 5;
    public const byte TypeMortalState = 6;
    public const byte TypeNotice = 7;

    public static byte[] Encode<T>(byte packetType, T payload)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        var buf = new byte[json.Length + 1];
        buf[0] = packetType;
        Buffer.BlockCopy(json, 0, buf, 1, json.Length);
        return buf;
    }

    public static (byte PacketType, ReadOnlyMemory<byte> Body) Split(ReadOnlySpan<byte> raw)
    {
        if (raw.Length < 2) return (0, ReadOnlyMemory<byte>.Empty);
        return (raw[0], raw[1..].ToArray());
    }

    public static T? Decode<T>(ReadOnlyMemory<byte> body)
    {
        if (body.IsEmpty) return default;
        return JsonSerializer.Deserialize<T>(body.Span, JsonOptions);
    }
}
