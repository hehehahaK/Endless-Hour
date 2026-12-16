using UnityEngine;

public static class CorenMovement
{
    public static Vector2 Approach(CorenState cue, Vector2 target, Vector2 current, float dt)
    {
        if (cue.move == HourMove.Rest)
            return Vector2.MoveTowards(current, new Vector2(current.x, 1.65f), dt * 14);
        float t = cue.Progress;
        if (cue.move == HourMove.Dive)
        {
            Vector2 peak = new Vector2(cue.x, 6.8f);
            if (t < .68f) return Vector2.Lerp(cue.source, peak, t / .68f);
            return Vector2.Lerp(peak, new Vector2(cue.x, 1.6f), Mathf.Pow((t - .68f) / .32f, 2));
        }
        if (cue.move == HourMove.Cut)
            return Vector2.Lerp(cue.source, new Vector2(cue.x, 1.65f), Mathf.SmoothStep(0, 1, (t - .52f) / .48f));
        if (cue.move == HourMove.Pulse) return cue.source;
        float x = Mathf.Clamp(target.x + (current.x < target.x ? -4 : 4), -11, 11);
        return Vector2.MoveTowards(current, new Vector2(x, 3 + Mathf.Sin(t * Mathf.PI)), dt * 5);
    }
}
