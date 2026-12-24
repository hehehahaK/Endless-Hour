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
    private float age, clock, heat, ruin;
    private readonly BoxCollider2D[] bridges = new BoxCollider2D[2];
    private readonly SpriteRenderer[] trail = new SpriteRenderer[5];
    private readonly bool[] playerStamp = new bool[5];
    private readonly float[] born = new float[5];
    private int cursor;
    private float nextStamp;
    private Vector3 previous;
    private SpriteRenderer hero;
    private Atreus5 actor;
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
        Color grade = boss.LoopNumber == 1 ? new Color(1,.62f,.28f) :
            boss.LoopNumber == 2 ? new Color(.17f,.68f,1) : new Color(.67f,.12f,.95f);
        foreach (var art in FindObjectsOfType<SpriteRenderer>())
            if (art.name.StartsWith("LV5S")) art.color *= Color.Lerp(Color.white, grade, .24f);
        previous = boss.transform.position;
        if (!boss.player) return;
        hero = boss.player.GetComponentInChildren<SpriteRenderer>();
        actor = boss.player.GetComponent<Atreus5>();
        if (boss.LoopNumber < 2) return;
        if (!actor) return;
        // Keep the one-way ledges out of the dragon's floor and wall sweeps.
        int ledge = LayerMask.NameToLayer("Ignore Raycast");
        actor.whatIsGround |= 1 << ledge;
        for (int i=0; i<2; i++)
        {
            float x = Mathf.Lerp(actor.transform.position.x, boss.transform.position.x, i==0 ? .28f : .72f);
            var floor = Physics2D.Raycast(new Vector2(x, actor.transform.position.y + 4), Vector2.down, 30, boss.groundLayer);
            if (!floor.collider) continue;
            var go = new GameObject("Fractured bridge " + i);
            go.layer = ledge;
            go.transform.position = floor.point + Vector2.up * 2.25f;
            var col = bridges[i] = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(4.4f, .18f);
            col.usedByEffector = true;
            var surface = go.AddComponent<PlatformEffector2D>();
            surface.useOneWay = true;
            surface.surfaceArc = 150;
            Physics2D.IgnoreCollision(col, boss.GetComponent<Collider2D>());
        }
    }

    public float FrameSize(float requested)
    {
        if (ManualZoom || boss == null || !boss.isActiveAndEnabled || boss.player == null) return requested;
        Vector2 gap = boss.transform.position - boss.player.position;
        float width = (Mathf.Abs(gap.x) + 10f) / (2f * Mathf.Max(lens.aspect, 0.1f));
        float height = Mathf.Abs(gap.y) * 0.5f + 5.5f;
        float size = Mathf.Clamp(Mathf.Max(width, height), 7.4f, 9f);
        if (boss.isDead) return 6.1f;
        if (boss.isAttacking && width < 6 && height < 6.5f) size -= .65f;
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
        Vector2 dial = new Vector2(3.5f, 2.8f) - travel * 0.22f;
        float damage = 1f - (float)boss.currentHealth / Mathf.Max(1,boss.maxHealth);
        ruin = damage <= 0 ? 0 : Mathf.MoveTowards(ruin, damage, Time.deltaTime * .65f);
        DrawClock(dial, backwards);
        DrawBreaks(dial);
        UpdateTrails();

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

    private void UpdateTrails()
    {
        bool fast = boss.isAttacking && (boss.transform.position - previous).sqrMagnitude >
            36 * Time.deltaTime * Time.deltaTime;
        previous = boss.transform.position;
        if (Time.time >= nextStamp && (fast || (hero && actor && actor.IsDodging && !actor.isAttacking)))
        {
            var source = fast ? boss.spriteRenderer : hero;
            if (source)
            {
                nextStamp = Time.time + .052f;
                var s = trail[cursor];
                if (!s) s = trail[cursor] = new GameObject("Time trail").AddComponent<SpriteRenderer>();
                s.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                s.transform.localScale = source.transform.lossyScale;
                s.sprite = source.sprite;
                s.flipX = source.flipX;
                s.sortingLayerID = source.sortingLayerID;
                s.sortingOrder = source.sortingOrder - 1;
                born[cursor] = Time.time;
                playerStamp[cursor] = !fast;
                cursor = (cursor + 1) % trail.Length;
            }
        }
        for (int i=0; i<trail.Length; i++)
        {
            if (!trail[i]) continue;
            float alpha = Mathf.Clamp01(1 - (Time.time - born[i]) / (playerStamp[i] ? .14f : .25f));
            trail[i].enabled = alpha > 0;
            trail[i].color = new Color(.52f,.78f,1,alpha * (playerStamp[i] ? .20f : .38f));
        }
    }

    private void DrawBreaks(Vector2 dial)
    {
        Color light = Color.Lerp(new Color(1,.62f,.2f,.62f),new Color(.78f,.55f,1,.85f), heat);
        for (int i=0; i<boss.LoopNumber+3; i++)
        {
            var direction = Direction(i*2.4f);
            Vector2 p = dial + direction * 3.7f;
            float length = ruin * 11 + boss.LoopNumber-1;
            for (int j=0; j<length; j++)
            {
                Vector2 step = direction*.76f + Vector2.Perpendicular(direction) * Mathf.Sin(i+4*j)*.43f;
                Vector2 q = p + step*Mathf.Clamp01(length-j);
                Line(p,q,.085f,new Color(.09f,.02f,.12f,.85f));
                Line(p,q,.026f,light);
                if (j%3==2) Line(q,q+Vector2.Perpendicular(step)*.62f,.025f,light);
                p=q;
            }
        }
        for (int i=0; i<bridges.Length; i++)
        {
            var bridge=bridges[i];
            if (!bridge) continue;
            float threshold = i==0 ? .4f : .65f;
            float collapse = Mathf.Max(0,ruin-threshold)*10;
            bridge.enabled = collapse <= 0;
            var middle=(Vector2)(bridge.transform.position - transform.position);
            for (int j=0;j<8;j++)
            {
                float fall = collapse * collapse * (2+j%3);
                Vector2 p = middle + new Vector2((j-3.5f)*.55f,-fall);
                var d = Direction(collapse * (j-3.5f)) * .267f;
                Line(p-d,p+d,.26f,new Color(.17f,.08f,.22f));
                var edge = ruin > threshold-.1f ? new Color(1,.25f,.08f) : new Color(1,.78f,.4f);
                Line(p-d+Vector2.up*.09f,p+d+Vector2.up*.09f,.06f,edge);
                if (j%2==0) Glow(p,.4f,.45f,light);
            }
        }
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
            float burst = Mathf.SmoothStep(0, 1, (ruin - .65f)/.23f);
            Vector2 pivot = center + Direction(i / 5 * 5 * angle) * (drift + burst * (1 + i/5%4)*.65f);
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
