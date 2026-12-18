using static RicochetPost.Sheets;

namespace RicochetPost;

public readonly partial record struct PickupRow
{
    public int SpawnKind => Station.SpawnKind;
    public float Delay => Station.Delay;
    public float Respawn => Station.Respawn;
}

// A station has one clock and one visible offer, even when it cycles through several packs.
internal sealed class Drop(StationRow station)
{
    private static readonly Dictionary<string, PickupRow[]> stock = Pickup.All.GroupBy(p => p.Station.Id)
        .ToDictionary(group => group.Key, group => group.ToArray());
    private int index;
    public StationRow Station { get; } = station;
    public PickupRow Item { get; private set; } = Offer(station, 0);
    public float Wait { get; private set; } = station.Delay;

    public static PickupRow Offer(StationRow station, int index)
    {
        var choices = stock[station.Id];
        return choices[station.Choice == 0 ? index % choices.Length : station.Choice - 1];
    }

    public static string Label(StationRow station, int choice) =>
        choice == 0 ? "Cycle" : stock[station.Id][choice - 1].Id;

    public void Start(int first)
    {
        index = first;
        Item = Offer(Station, index);
        Wait = Station.Delay;
    }

    public bool Tick()
    {
        if (Wait <= 0) return true;
        Wait -= Duel.Step;
        return false;
    }

    public void Taken()
    {
        Item = Offer(Station, ++index);
        Wait = Station.Respawn;
    }
}
