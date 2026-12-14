using UnityEngine;

public class ChronovarLavaWarning : MonoBehaviour
{
    private static Material sharedMaterial;
    private Chronovar owner;
    private LineRenderer rim;
    private LineRenderer sweep;
    private const int Segments = 60;
    private float startTime;
    private float duration;
    public bool IsDue => Time.time >= startTime + duration;
    private float sweepRadius;
    private int completedSegments = -1;

    public static ChronovarLavaWarning Create(Chronovar encounterOwner, Vector2 position, float radius, float duration = 1f)
    {
        GameObject warning = new GameObject("Lava Warning");
        warning.transform.position = position;
        ChronovarLavaWarning marker = warning.AddComponent<ChronovarLavaWarning>();
        marker.owner = encounterOwner;
        marker.duration = Mathf.Max(0.01f, duration);
        marker.startTime = Time.time;
        marker.BuildDial(radius);
        if (encounterOwner != null && encounterOwner.spriteRenderer != null)
        {
            foreach (var line in warning.GetComponentsInChildren<LineRenderer>())
                line.sortingLayerID = encounterOwner.spriteRenderer.sortingLayerID;
        }
        marker.DrawCountdown(0f);
        if (encounterOwner != null) encounterOwner.RegisterHazard(warning);
        return marker;
    }

    private static LineRenderer AddLine(GameObject target, float width, int order, bool loop)
    {
        LineRenderer line = target.AddComponent<LineRenderer>();
        if (sharedMaterial == null) sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        line.sharedMaterial = sharedMaterial;
        line.useWorldSpace = false;
        line.loop = loop;
        line.startWidth = line.endWidth = width;
        line.sortingOrder = order;
        return line;
    }

    private static Vector3 ClockPoint(float turns, float radius)
    {
        float angle = turns * Mathf.PI * 2f;
        return new Vector3(Mathf.Sin(angle) * radius, Mathf.Cos(angle) * radius);
    }

    private void BuildDial(float radius)
    {
        // The root ring always marks the actual damage boundary.
        rim = AddLine(gameObject, 0.12f, 50, true);
        rim.positionCount = 40;
        for (int i = 0; i < rim.positionCount; i++)
            rim.SetPosition(i, ClockPoint(i / (float)rim.positionCount, radius));

        // Draw twelve notches in one continuous inner rail, emphasizing quarters.
        var rail = new GameObject("Hour Marks");
        rail.transform.SetParent(transform, false);
        var dial = AddLine(rail, 0.05f, 51, true);
        dial.startColor = dial.endColor = new Color(1f, 0.85f, 0.48f, 0.85f);
        dial.positionCount = Segments;
        for (int i = 0; i < Segments; i++)
        {
            float scale = i % 15 == 0 ? 0.71f : i % 5 == 0 ? 0.8f : 0.9f;
            dial.SetPosition(i, ClockPoint(i / (float)Segments, radius * scale));
        }

        var hand = new GameObject("Countdown");
        hand.transform.SetParent(transform, false);
        sweep = AddLine(hand, 0.09f, 52, false);
        sweepRadius = radius * 0.64f;
    }

    private void Update()
    {
        // Match scaled combat time so hit stop freezes the hand with the attack.
        if (sweep != null) DrawCountdown(Mathf.Clamp01((Time.time - startTime) / duration));
    }

    private void DrawCountdown(float progress)
    {
        Color heat = Color.Lerp(new Color(1f, 0.72f, 0.09f), new Color(1f, 0.12f, 0.015f), progress);
        rim.startColor = rim.endColor = heat;
        sweep.startColor = heat;
        sweep.endColor = new Color(1f, 0.94f, 0.68f);

        // The final segment doubles as the hand. Keep completed arc vertices in place.
        int steps = Mathf.CeilToInt(progress * Segments);
        if (steps != completedSegments)
        {
            sweep.positionCount = steps + 2;
            for (int i = Mathf.Max(0, completedSegments); i < steps; i++)
                sweep.SetPosition(i, ClockPoint(i / (float)Segments, sweepRadius));
            sweep.SetPosition(steps + 1, Vector3.zero);
            completedSegments = steps;
        }
        sweep.SetPosition(steps, ClockPoint(progress, sweepRadius));
    }

    public void Remove()
    {
        if (owner != null) owner.UnregisterHazard(gameObject);
        Destroy(gameObject);
    }
}
