using static RicochetPost.Sheets;

namespace RicochetPost;

public enum Loadout { Mixed, BlasterOnly, BouncerOnly }

public sealed class GameSettings
{
    private readonly Dictionary<string, float> changes = [];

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
