using System.Globalization;
using System.Text.Json;

namespace Cs2MusicStop.Core;

public enum RoundPhase { Unknown, FreezeTime, Live, Over }

public enum PlayerStatus { Unknown, Alive, Dead, OtherPlayer }

public readonly record struct GameSnapshot(RoundPhase Phase, PlayerStatus Player, long? Timestamp = null)
{
    public static bool TryParse(JsonElement root, out GameSnapshot snapshot)
    {
        snapshot = default;
        if (root.ValueKind != JsonValueKind.Object
            || !TryField(root, "round", JsonValueKind.Object, out var round)
            || !TryString(round, "phase", out var phase)
            || !TryField(root, "provider", JsonValueKind.Object, out var provider)
            || !TrySteamId(provider, out var localId)
            || !TryField(provider, "timestamp", JsonValueKind.Number, out var timestampField)
            || !TryField(root, "player", JsonValueKind.Object, out var player)
            || !TrySteamId(player, out var playerId)
            || !TryField(player, "state", JsonValueKind.Object, out var state)
            || !TryField(state, "health", JsonValueKind.Number, out var health))
        {
            return false;
        }

        var roundPhase = phase switch
        {
            "freezetime" => RoundPhase.FreezeTime,
            "live" => RoundPhase.Live,
            "over" => RoundPhase.Over,
            _ => RoundPhase.Unknown
        };

        int? hitPoints = null;
        if (health.ValueKind != JsonValueKind.Undefined)
        {
            if (!health.TryGetInt32(out int value) || value < 0)
                return false;
            hitPoints = value;
        }

        var playerStatus = PlayerStatus.Unknown;
        if (localId.HasValue && playerId.HasValue)
        {
            if (localId != playerId)
                playerStatus = PlayerStatus.OtherPlayer;
            else if (hitPoints.HasValue)
                playerStatus = hitPoints == 0 ? PlayerStatus.Dead : PlayerStatus.Alive;
        }

        long? timestamp = null;
        if (timestampField.ValueKind != JsonValueKind.Undefined)
        {
            if (!timestampField.TryGetInt64(out long value) || value <= 0)
                return false;
            timestamp = value;
        }

        snapshot = new GameSnapshot(roundPhase, playerStatus, timestamp);
        return true;
    }

    private static bool TrySteamId(JsonElement parent, out ulong? steamId)
    {
        steamId = null;
        if (!TryString(parent, "steamid", out var field))
            return false;

        if (field is null)
            return true;

        if (!ulong.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out ulong value) || value == 0)
            return false;

        steamId = value;
        return true;
    }

    private static bool TryString(JsonElement parent, string name, out string? value)
    {
        value = null;
        if (!TryField(parent, name, JsonValueKind.String, out var field))
            return false;

        if (field.ValueKind != JsonValueKind.Undefined)
        {
            try
            {
                value = field.GetString();
            }
            catch (InvalidOperationException)
            {
                // The JSON reader can accept an undecodable escape until the string is read.
                return false;
            }
        }

        return true;
    }

    private static bool TryField(JsonElement parent, string name, JsonValueKind kind, out JsonElement value)
    {
        value = default;
        if (parent.ValueKind == JsonValueKind.Undefined)
            return true;

        foreach (var property in parent.EnumerateObject())
        {
            bool matches;
            try
            {
                matches = property.NameEquals(name);
            }
            catch (InvalidOperationException)
            {
                return false;
            }

            if (!matches)
                continue;
            if (value.ValueKind != JsonValueKind.Undefined || property.Value.ValueKind != kind)
                return false;
            value = property.Value;
        }

        return true;
    }
}
