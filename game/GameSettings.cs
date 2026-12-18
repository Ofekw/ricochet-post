using static RicochetPost.Sheets;

namespace RicochetPost;

public enum Loadout { Mixed, BlasterOnly, BouncerOnly }

public sealed class GameSettings
{
    private readonly Dictionary<string, float> changes = [];
    public int Changed => changes.Count;
    public void Reset() => changes.Clear();

    internal PickupRow PickupFor(PickupRow item)
    {
        if (item == Pickup.Shield) return Pickup.ShieldFor(this);
        if (item == Pickup.Relay) return Pickup.RelayFor(this);
        var ammo = item == Pickup.Ammo ? Pickup.AmmoFor(this)
            : item == Pickup.Fork ? Pickup.ForkFor(this)
            : throw new InvalidOperationException($"No reward defined for {item.Id}.");
        return this[Dial.Loadout] == (int)Loadout.Mixed ? ammo : ammo with { Respawn = 0 };
    }

    public void Nudge(DialRow dial, int direction)
    {
        float next = this[dial] + direction * dial.Step;
        if (dial == Dial.Loadout && (next < dial.Min || next > dial.Max))
            next = direction > 0 ? dial.Min : dial.Max;
        this[dial] = Math.Clamp(next, dial.Min, dial.Max);
    }

    public static string Format(DialRow dial, float value) => dial.Unit switch
    {
        "loadout" => (Loadout)value switch
        {
            Loadout.Mixed => "Mixed",
            Loadout.BlasterOnly => "Blaster only",
            Loadout.BouncerOnly => "Bouncer only",
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        },
        "rate" => value == 0 ? "Off" : $"{value:0.##} s",
        "percent" => $"{value * 100:0}%",
        "number" => $"{value:0}",
        "px/s2" => $"{value:0} px/s^2",
        _ => $"{value:0.##} {dial.Unit}"
    };

    public float this[DialRow dial]
    {
        get => changes.GetValueOrDefault(dial.Id, dial.Initial);
        set
        {
            if (!float.IsFinite(value) || value < dial.Min - 0.0001f || value > dial.Max + 0.0001f)
                throw new ArgumentOutOfRangeException(dial.Id, value, $"Expected {dial.Min} to {dial.Max}.");
            var steps = MathF.Round((value - dial.Min) / dial.Step);
            float snapped = MathF.Round(dial.Min + steps * dial.Step, 4);
            if (Math.Abs(snapped - value) > 0.0001f)
                throw new ArgumentException($"{dial.Id} must use steps of {dial.Step}.");
            if (snapped == dial.Initial) changes.Remove(dial.Id);
            else changes[dial.Id] = snapped;
        }
    }
}
