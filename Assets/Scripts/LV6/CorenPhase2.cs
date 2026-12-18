public static class CorenPhase2
{
    static readonly HourMove[] midnight = { HourMove.Return, HourMove.Low, HourMove.Needles,
        HourMove.Dive, HourMove.High, HourMove.Pulse, HourMove.Storm, HourMove.Cut };
    static readonly HourMove[] final = { HourMove.Storm, HourMove.Needles, HourMove.Low,
        HourMove.High, HourMove.Return, HourMove.Dive, HourMove.Cut, HourMove.Pulse };
    public static HourMove Pattern(int turn, bool enraged)
    {
        var order = enraged ? final : midnight;
        return order[turn % order.Length];
    }
}
