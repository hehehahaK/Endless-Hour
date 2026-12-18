using System.Collections.Generic;
using UnityEngine;

// A single transparent layer between the painted observatory and the fighters.
[DefaultExecutionOrder(150)]
public sealed class ChronovarArena : MonoBehaviour
{
    private Chronovar boss;
    private Camera lens;
    private AudioSource rewind;
    private Vector2 origin;
    private Mesh mesh;
    private Material material;
    private readonly List<Vector3> positions = new List<Vector3>(2400);
    private readonly List<Color32> colors = new List<Color32>(2400);
    private readonly List<int> indices = new List<int>(3600);
    private float age, clock, heat;
    public bool ManualZoom { get; set; }

    public void Initialize(Chronovar owner, Camera camera, Vector2 center)
    {
        boss = owner;
        lens = camera;
        origin = center;
        rewind = owner.GetComponent<AudioSource>();
        if (owner.isActiveAndEnabled)
            lens.orthographicSize = Mathf.Min(lens.orthographicSize, 6.7f);

        var layer = new GameObject("Observatory atmosphere");
        layer.transform.SetParent(transform, false);
        layer.transform.localPosition = Vector3.forward * 10f;
        mesh = new Mesh { name = "Observatory" };
        mesh.MarkDynamic();
        layer.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = layer.AddComponent<MeshRenderer>();
        material = new Material(Shader.Find("Sprites/Default"));
        renderer.sharedMaterial = material;
        renderer.sortingOrder = 1;
    }

    public float FrameSize(float requested)
    {
        if (ManualZoom || boss == null || !boss.isActiveAndEnabled || boss.player == null) return requested;
        Vector2 gap = boss.transform.position - boss.player.position;
        float width = (Mathf.Abs(gap.x) + 10f) / (2f * Mathf.Max(lens.aspect, 0.1f));
        float height = Mathf.Abs(gap.y) * 0.5f + 5.5f;
        float size = Mathf.Clamp(Mathf.Max(width, height), 7.4f, 9f);
        return Mathf.SmoothStep(6.7f, size, age / 1.65f);
    }

    public Vector2 Focus(Vector2 player)
    {
        if (boss == null || !boss.isActiveAndEnabled) return player;
        Vector2 delta = (Vector2)boss.transform.position - player;
        // When the dragon is too far away to fit, keep the player in the inner half.
        float lead = lens.aspect * lens.orthographicSize * 0.48f;
        float x = Mathf.Clamp(delta.x * 0.5f, -lead, lead);
        float y = Mathf.Clamp(1.6f + delta.y * 0.36f, 1f, lens.orthographicSize * 0.62f);
        return player + new Vector2(x, y);
    }

    private void LateUpdate()
    {
        if (boss == null || mesh == null || Time.deltaTime <= 0f) return;
        age += Time.deltaTime;
        bool backwards = (rewind != null && rewind.isPlaying) || (boss.isDead && boss.LoopNumber < 3);
        clock += Time.deltaTime * (backwards ? -3.5f : 1f);
        float intensity = (boss.LoopNumber - 1) * 0.26f + (boss.isEnraged ? 0.48f : 0f);
        heat = Mathf.MoveTowards(heat, intensity, Time.deltaTime);
        positions.Clear();
        colors.Clear();
        indices.Clear();
        Vector2 travel = (Vector2)transform.position - origin;
        float halfHeight = lens.orthographicSize;
        float halfWidth = halfHeight * lens.aspect;
        Color horizon = Color.Lerp(new Color(1f, 0.39f, 0.05f), new Color(0.76f, 0.19f, 1f), heat);
        horizon.a = 0.09f + 0.08f * heat + 0.018f * Mathf.Sin(clock * 2f);
        Glow(Vector2.down * halfHeight, halfWidth * 1.5f, halfHeight * 1.3f, horizon);
        DrawClock(new Vector2(3.5f, 2.8f) - travel * 0.22f, backwards);

        // Fixed seeds give every mote a continuous reversible path without touching gameplay RNG.
        int count = 56 + (int)(heat * 32);
        for (int i = 0; i < count; i++)
        {
            bool ash = i % 3 == 0;
            float depth = ash ? 0.82f : 0.38f;
            float seed = i * 23.47f;
            float x = seed + Mathf.Sin(clock * 0.74f + seed) * 0.62f - travel.x * depth;
            float y = i * 7.74f + clock * (ash ? -0.68f : 0.98f + i % 5 * 0.21f) - travel.y * depth;
            Vector2 p = new Vector2(Mathf.Repeat(x, 48f) - 24f, Mathf.Repeat(y, 20f) - 10f);
            if (Mathf.Abs(p.x) > halfWidth + 0.2f || Mathf.Abs(p.y) > halfHeight + 0.2f) continue;
            Color c = ash ? new Color(0.81f, 0.72f, 0.66f) : new Color(1f, 0.67f, 0.24f);
            c.a = (ash ? 0.21f : 0.55f) * (0.72f + 0.28f * Mathf.Sin(clock * 3f + seed));
            Glow(p, ash ? 0.065f : 0.046f, ash ? 0.036f : 0.09f, c);
        }
        mesh.Clear();
        mesh.SetVertices(positions);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
    }

    private void DrawClock(Vector2 center, bool backwards)
    {
        Color brass = new Color(1f, 0.75f, 0.38f, backwards ? 0.48f : 0.17f + heat * 0.08f);
        const float angle = Mathf.PI * 2f / 60f;
        for (int i = 0; i < 60; i++)
        {
            if (i == 8 || i == 26 || i == 51 || (boss.LoopNumber > 1 && i % 17 == 0)) continue;
            float fracture = (boss.LoopNumber - 1) * 0.13f;
            float drift = fracture * Mathf.Sin(i / 5 * 2f + clock * 0.52f);
            Vector2 d = Direction(i * angle);
            Vector2 pivot = center + Direction(i / 5 * 5 * angle) * drift;
            Line(pivot + d * 3.75f, pivot + Direction((i + 1) * angle) * 3.75f, 0.032f, brass);
            Line(pivot + d * 3.66f, pivot + d * (i % 5 == 0 ? 3.21f : 3.51f),
                i % 5 == 0 ? 0.067f : 0.028f, brass);
        }
        Line(center, center + Direction(clock * -0.065f + 2.4f) * 2f, 0.072f, brass);
        Line(center, center + Direction(clock * -0.28f + 0.8f) * 3.16f, 0.045f, brass);
        Glow(center, 0.32f, 0.32f, brass);
    }

    private static Vector2 Direction(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));

    private void Line(Vector2 a, Vector2 b, float width, Color32 color)
    {
        Vector2 n = Vector2.Perpendicular(b - a).normalized * (width * 0.5f);
        int first = positions.Count;
        Add(a - n, color); Add(a + n, color); Add(b + n, color); Add(b - n, color);
        Triangle(first, first + 1, first + 2);
        Triangle(first, first + 2, first + 3);
    }

    private void Glow(Vector2 p, float x, float y, Color color)
    {
        int first = positions.Count;
        Add(p, color);
        color.a = 0f;
        Add(p + Vector2.up * y, color); Add(p + Vector2.right * x, color);
        Add(p + Vector2.down * y, color); Add(p + Vector2.left * x, color);
        for (int i = 0; i < 4; i++) Triangle(first, first + i + 1, first + (i + 1) % 4 + 1);
    }

    private void Add(Vector2 p, Color32 c) { positions.Add(p); colors.Add(c); }
    private void Triangle(int a, int b, int c) { indices.Add(a); indices.Add(b); indices.Add(c); }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (material != null) Destroy(material);
    }
}
