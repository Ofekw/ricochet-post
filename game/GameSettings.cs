using static RicochetPost.Sheets;

namespace RicochetPost;

public sealed class GameSettings
{
    private readonly Dictionary<string, float> changes = [];
    public int Changed => changes.Count;
    public void Reset() => changes.Clear();

    internal StationRow StationFor(StationRow station)
    {
        if (station == Station.Shield) return Station.ShieldFor(this);
        if (station == Station.Power) return Station.PowerFor(this);
        if (station == Station.Ward) return Station.WardFor(this);
        var ammo = station == Station.Ammo ? Station.AmmoFor(this)
            : station == Station.Crate ? Station.CrateFor(this)
            : station == Station.Rack ? Station.RackFor(this)
            : throw new InvalidOperationException($"No station defined for {station.Id}.");
        return this[Dial.Loadout] == (int)Loadout.Mixed ? ammo : ammo with { Respawn = 0 };
    }

    internal PickupRow PickupFor(PickupRow item, int seed = 0)
    {
        var station = StationFor(item.Station);
        if (item != Drop.Offer(station, seed, (int)this[Dial.Hearts])) station = station with { Respawn = 0 };
        return item with { Station = station };
    }

    public void Nudge(DialRow dial, int direction)
    {
        float next = this[dial] + direction * dial.Step;
        if (dial.Unit is "loadout" or "crate" or "rack" or "power" or "ward" && (next < dial.Min || next > dial.Max))
            next = direction > 0 ? dial.Min : dial.Max;
        this[dial] = Math.Clamp(next, dial.Min, dial.Max);
    }

    public static string Format(DialRow dial, float value) => dial.Unit switch
    {
        "loadout" => value == 0 ? "Mixed" : $"{Weapon.All[(int)value - 1].Id} only",
        "crate" => Drop.Label(Station.Crate, (int)value),
        "rack" => Drop.Label(Station.Rack, (int)value),
        "power" => Drop.Label(Station.Power, (int)value),
        "ward" => Drop.Label(Station.Ward, (int)value),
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
