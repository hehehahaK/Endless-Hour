// Each opening lasts long enough for a full three-hit combination.
public static class CorenPhase1
{
    static readonly HourMove[] bell = { HourMove.Low, HourMove.Dive, HourMove.High, HourMove.Cut };
    static readonly HourMove[] first = { HourMove.Dive, HourMove.Pulse, HourMove.Low, HourMove.Return,
        HourMove.Cut, HourMove.Needles, HourMove.High, HourMove.Cut };
    public static HourMove Pattern(int turn, bool guardian)
    {
        var order = guardian ? bell : first;
        return order[turn % order.Length];
    }
}
