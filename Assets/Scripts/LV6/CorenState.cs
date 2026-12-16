using UnityEngine;

public enum HourRoom { Atrium, Foundry, Bell, Archive, Mirror, Crypt, Crown, Midnight }
public enum HourMode { Walking, Story, Fallen, Ending, Pause }
public enum HourMove { Rest, Cut, Dive, Pulse, Low, High, Needles, Return, Storm }

// A warning and its collision test share the same world coordinates.
public sealed class CorenState
{
    public HourMove move;
    public float left, duration, x, y, radius;
    public Vector2 source;
    public float Progress => 1 - Mathf.Clamp01(left / duration);
    public bool Hits(Vector2 feet)
    {
        switch (move)
        {
            case HourMove.Low: return feet.y < 1.1f;
            case HourMove.High: return feet.y > .5f;
            case HourMove.Dive:
            case HourMove.Storm: return Mathf.Abs(feet.x - x) < radius;
            case HourMove.Cut: return feet.y < 2.1f && Mathf.Abs(feet.x - x) < radius;
            case HourMove.Pulse:
            case HourMove.Return: return Vector2.Distance(feet + Vector2.up, new Vector2(x, y)) <= radius;
            default: return false;
        }
    }
}
