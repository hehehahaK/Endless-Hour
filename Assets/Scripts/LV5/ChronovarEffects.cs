using System.Collections.Generic;
using UnityEngine;

// Draw after the visual pivot and jaw have followed the current animation frame.
[DefaultExecutionOrder(120)]
public sealed class ChronovarEffects : MonoBehaviour
{
    private Chronovar boss;
    private SpriteRenderer dragon;
    private Collider2D body;
    private Mesh mesh;
    private Material ink, skin;
    private readonly List<Vector3> points = new List<Vector3>(768);
    private readonly List<Color32> colors = new List<Color32>(768);
    private readonly List<int> indices = new List<int>(1536);
    private readonly System.Random random = new System.Random(2041);
    private int hp, lastPose, footfall, cursor;
    private float shock, flare, nextAsh, deathTime, cooling, counterFlash;
    private Vector2 counterPoint;
    private const float CounterFlashDuration = 0.18f;
    private bool enraged, attacked;
    private Vector2 impact;
    private static readonly Color Gold = new Color(1f, .81f, .37f);
    private static readonly Color GoldWhite = new Color(1f, .96f, .82f);
    private static readonly Color Fire = new Color(1f, .28f, .05f);
    private static readonly Color Violet = new Color(.81f, .43f, 1f);

    private struct Spark
    {
        public Vector2 point, velocity;
        public Color tint;
        public float life, left, size, gravity;
    }
    private readonly Spark[] sparks = new Spark[72];

    private struct Shard
    {
        public Vector2 point, velocity;
        public Color tint;
        public float life, left, length, width, angle, spin;
    }
    private readonly Shard[] shards = new Shard[12];
    private int shardCursor;

    public bool HasActiveCounterFlash => counterFlash > 0f;
    public int ActiveShardCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < shards.Length; i++) if (shards[i].left > 0f) count++;
            return count;
        }
    }

    private void Awake()
    {
        boss = GetComponent<Chronovar>();
        dragon = boss.spriteRenderer;
        body = GetComponent<Collider2D>();
        if (!dragon || !body || !boss.anim) { enabled = false; return; }
        hp = boss.currentHealth;
        if (dragon.sharedMaterial && dragon.sharedMaterial.HasProperty("_Fracture"))
            skin = dragon.sharedMaterial;
        var layer = new GameObject("Chronovar embers", typeof(MeshFilter), typeof(MeshRenderer));
        layer.transform.SetParent(transform, false);
        mesh = new Mesh { name = "Chronovar combat marks" };
        mesh.MarkDynamic();
        layer.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = layer.GetComponent<MeshRenderer>();
        ink = new Material(Shader.Find("Sprites/Default"));
        renderer.sharedMaterial = ink;
        renderer.sortingLayerID = dragon.sortingLayerID;
        renderer.sortingOrder = dragon.sortingOrder + 2;
    }

    private void OnDisable() => ClearMarks();

    private void ClearMarks()
    {
        if (mesh) mesh.Clear();
        if (skin) skin.SetFloat("_Fracture", 0);
        System.Array.Clear(sparks, 0, sparks.Length);
        System.Array.Clear(shards, 0, shards.Length);
        shock = flare = deathTime = nextAsh = cooling = counterFlash = 0;
        enraged = attacked = false;
    }

    private void OnDestroy()
    {
        if (mesh) Destroy(mesh);
        if (ink) Destroy(ink);
    }

    private static Color Fade(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

    private void Vertex(Vector2 world, Color tint)
    {
        points.Add(transform.InverseTransformPoint(world));
        colors.Add(tint);
    }

    private void Triangle(int a, int b, int c)
    {
        indices.Add(a); indices.Add(b); indices.Add(c);
    }

    private void Stroke(Vector2 a, Vector2 b, float width, Color tint)
    {
        Vector2 n = Vector2.Perpendicular(b - a).normalized * (width * .5f);
        int i = points.Count;
        Vertex(a + n, tint); Vertex(a - n, tint); Vertex(b - n, tint); Vertex(b + n, tint);
        Triangle(i, i+1, i+2); Triangle(i, i+2, i+3);
    }

    private static Vector2 Radial(float radians) => new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));

    private void Halo(Vector2 p, float x, float y, Color tint)
    {
        int i = points.Count;
        Vertex(p, tint);
        for (int j = 0; j <= 20; j++)
        {
            Vertex(p + Radial(j * Mathf.PI / 10) * new Vector2(x, y), Fade(tint, 0));
            if (j > 0) Triangle(i, i+j, i+j+1);
        }
    }

    private float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());

    private void Burst(Vector2 p, int count, float speed, Color tint, float gravity, float size)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 velocity = Radial(Range(.12f, 3.02f)) * Range(speed * .25f, speed);
            float life = Range(.24f, .53f);
            sparks[cursor] = new Spark { point = p, velocity = velocity, tint = tint,
                life = life, left = life, gravity = gravity, size = size };
            cursor = (cursor + 1) % sparks.Length;
        }
    }

    // Localized gold-white crystal flash and flying shards at the reflection point.
    public void PlayCounterBurst(Vector2 worldPoint)
    {
        counterPoint = worldPoint;
        counterFlash = CounterFlashDuration;
        for (int i = 0; i < shards.Length; i++)
        {
            float baseAngle = i * (Mathf.PI * 2f / shards.Length) + Range(-0.18f, 0.18f);
            float speed = Range(4.2f, 9.5f);
            float life = Range(0.24f, 0.42f);
            shards[shardCursor] = new Shard
            {
                point = worldPoint + Radial(baseAngle) * Range(0.08f, 0.28f),
                velocity = Radial(baseAngle) * speed,
                tint = (i & 1) == 0 ? GoldWhite : Gold,
                life = life,
                left = life,
                length = Range(0.18f, 0.34f),
                width = Range(0.06f, 0.12f),
                angle = baseAngle,
                spin = Range(-11f, 11f)
            };
            shardCursor = (shardCursor + 1) % shards.Length;
        }
    }

    private void CounterVisuals(float dt)
    {
        if (counterFlash > 0f)
        {
            float t = 1f - counterFlash / CounterFlashDuration;
            float fade = 1f - t;
            float radius = Mathf.Lerp(0.45f, 1.85f, t);
            Halo(counterPoint, radius, radius, Fade(GoldWhite, 0.9f * fade * fade));
            Halo(counterPoint, radius * 1.35f, radius * 1.35f, Fade(Gold, 0.45f * fade));
            // 4-point diamond star glint so the impact reads distinctly from the warning ring.
            float ray = Mathf.Lerp(0.5f, 2.0f, t);
            float rayW = 0.14f * fade;
            for (int i = 0; i < 4; i++)
            {
                float a = i * (Mathf.PI * 0.5f) + Mathf.PI * 0.25f;
                Vector2 dir = Radial(a);
                Vector2 perp = new Vector2(-dir.y, dir.x);
                Color core = Fade(GoldWhite, 0.95f * fade);
                Color tip = Fade(Gold, 0f);
                int v = points.Count;
                Vertex(counterPoint + perp * rayW, core);
                Vertex(counterPoint - perp * rayW, core);
                Vertex(counterPoint + dir * ray, tip);
                Triangle(v, v + 1, v + 2);
            }
            counterFlash = Mathf.Max(0f, counterFlash - dt);
        }

        for (int i = 0; i < shards.Length; i++)
        {
            ref Shard shard = ref shards[i];
            if (shard.left <= 0f) continue;
            float alpha = shard.left / shard.life;
            Vector2 dir = Radial(shard.angle);
            Vector2 perp = new Vector2(-dir.y, dir.x);
            float l = shard.length * (0.55f + 0.45f * alpha);
            float w = shard.width * (0.55f + 0.45f * alpha);
            Color tint = Fade(shard.tint, alpha);
            int v = points.Count;
            Vertex(shard.point + dir * l, tint);
            Vertex(shard.point + perp * w, tint);
            Vertex(shard.point - dir * l * 0.7f, Fade(shard.tint, alpha * 0.65f));
            Vertex(shard.point - perp * w, tint);
            Triangle(v, v + 1, v + 2);
            Triangle(v, v + 2, v + 3);
            shard.left -= dt;
            shard.point += shard.velocity * dt;
            shard.velocity.y -= 12f * dt;
            shard.angle += shard.spin * dt;
        }
    }

    private void Particles(float dt)
    {
        for (int i = 0; i < sparks.Length; i++)
        {
            ref Spark spark = ref sparks[i];
            if (spark.left <= 0) continue;
            float alpha = spark.left / spark.life;
            Color tint = Fade(spark.tint, spark.tint.a * alpha);
            if (spark.gravity == 0)
                Halo(spark.point, spark.size*(2-alpha), spark.size, tint);
            else
                Stroke(spark.point, spark.point - spark.velocity * .046f, spark.size*alpha, tint);
            spark.left -= dt;
            spark.point += spark.velocity * dt;
            spark.velocity.y -= spark.gravity * dt;
        }
    }

    // Frame the attack envelope with ember brackets. The two gold tips meet at contact.
    private void Warn(AnimatorStateInfo pose, float side)
    {
        bool sweep = pose.IsName("chronoSweep");
        bool bite = pose.IsName("chronobite");
        bool lunge = pose.IsName("chronovarlunge");
        if (!sweep && !bite && !lunge) return;
        float contact = sweep ? .55f : bite ? .48f : boss.lungeStartTime;
        if (pose.normalizedTime >= contact || contact <= 0) return;
        float progress = Mathf.Clamp01(pose.normalizedTime / contact);
        Vector2 offset = sweep ? boss.tailHitboxOffset : bite ? boss.biteHitboxOffset : boss.lungeHitboxOffset;
        Vector2 size = sweep ? boss.tailHitboxSize : bite ? boss.biteHitboxSize : boss.lungeHitboxSize;
        if (lunge)
        {
            float travel = boss.LungeTravel(side, pose.length * (boss.lungeEndTime - contact));
            size.x += travel;
            offset.x += travel * .5f;
        }
        offset.x *= side;
        Vector2 center = (Vector2)transform.position + offset;
        Vector2 bottom = center - Vector2.up * size.y * .5f;
        Vector2 reach = Vector2.right * size.x * .5f;
        Color mark = Fade(Fire, .52f + .42f * progress);
        Stroke(bottom - reach, bottom + reach, .09f, mark);
        Halo(bottom, size.x * .5f, .34f, Fade(Fire, .48f));
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 edge = bottom + reach * sign;
            Vector2 inward = Vector2.left * sign * .25f;
            Stroke(edge, edge + Vector2.up * .46f, .06f, mark);
            Vector2 top = edge + Vector2.up * size.y;
            Stroke(top, top + inward - Vector2.up * .27f, .055f, mark);
            Vector2 tip = Vector2.Lerp(edge, bottom, progress);
            Stroke(edge, tip, .053f, Gold);
            Stroke(tip, tip - inward + Vector2.up * .19f, .065f, Gold);
        }
    }

    private void Charge(float progress)
    {
        boss.fireBreath.AlignMouth();
        Vector2 mouth = boss.fireBreath.transform.position;
        Halo(mouth, .85f, .85f, Fade(Fire, .5f + .45f * progress));
        Halo(mouth, .16f + .3f*progress, .16f + .3f*progress, Gold);
        for (int i = 0; i < 7; i++)
        {
            Vector2 ray = Radial(i * Mathf.PI * 2 / 7 + progress);
            Vector2 end = mouth + ray * (1.15f - progress);
            Stroke(end, end + ray * .23f, .045f, Gold);
        }
    }

    private void Animate(AnimatorStateInfo pose, Vector2 floor, float height)
    {
        bool changed = lastPose != pose.shortNameHash;
        lastPose = pose.shortNameHash;
        if (boss.isAttacking)
        {
            Warn(pose, dragon.flipX ? 1 : -1);
            if (boss.fireBreath && pose.IsName("chronovarFlyAttack") && pose.normalizedTime < .18f)
                Charge(pose.normalizedTime / .18f);
        }
        if (changed && pose.IsName("chronoBOMB"))
        {
            shock = .42f;
            impact = floor;
            Burst(floor, 23, 8, Fire, 16, .085f);
        }
        bool walking = pose.IsName("ChronovarWalk");
        bool beating = pose.IsName("chronovflyinh") || pose.IsName("chronovarFlyAttack");
        int beat = Mathf.FloorToInt(pose.normalizedTime * (walking ? 2 : 1) + .5f);
        if (!changed && beat != footfall && (walking || beating) && height < 10)
        {
            float stride = walking ? 1.35f : 2.65f;
            for (int side = -1; side <= 1; side += 2)
            {
                if (walking && side != ((beat & 1) == 1 ? -1 : 1)) continue;
                Burst(floor + Vector2.right * stride * side, 5, 1.5f, Fade(Gold, .34f), 0, .34f);
            }
        }
        footfall = beat;
    }

    private void Skin(float recovery)
    {
        if (!skin || !dragon.sprite) return;
        var sprite = dragon.sprite;
        Rect rect = sprite.rect;
        Vector2 pivot = rect.position + sprite.pivot;
        float w = sprite.texture.width, h = sprite.texture.height;
        skin.SetVector("_Frame", new Vector4(pivot.x/w, pivot.y/h, w/sprite.pixelsPerUnit, h/sprite.pixelsPerUnit));
        float heat = (boss.LoopNumber - 1) * .27f + (enraged ? .22f : 0) + flare;
        skin.SetFloat("_Fracture", Mathf.Clamp01(heat) * (1 - .8f * recovery));
        skin.SetColor("_FissureTint", Color.Lerp(boss.LoopNumber == 3 ? Violet : Fire, Gold, flare));
    }

    private void LateUpdate()
    {
        if (!boss || !dragon || !body || !boss.anim) { mesh.Clear(); return; }
        points.Clear(); colors.Clear(); indices.Clear();
        float dt = boss.isDead ? Time.unscaledDeltaTime : Time.deltaTime;
        Vector2 center = transform.position;
        if (hp < boss.currentHealth || (deathTime > 0 && !boss.isDead)) ClearMarks();
        if (hp > boss.currentHealth && boss.player)
        {
            Vector2 player = boss.player.position;
            Vector2 hit = center + Vector2.right * Mathf.Clamp(player.x - center.x, -3.2f, 3.2f);
            Burst(hit, 13, 7f, Gold, 11, .085f);
        }
        hp = boss.currentHealth;
        if (boss.isDead)
        {
            deathTime += dt;
            if (deathTime >= nextAsh && deathTime < boss.deathDuration * .88f)
            {
                nextAsh = deathTime + .045f;
                Burst(center + new Vector2(Range(-2,2), Range(-1,1)), 4, 4f, Gold, -4, .07f);
            }
        }
        else
        {
            var pose = boss.anim.GetCurrentAnimatorStateInfo(0);
            if (!enraged && boss.isEnraged)
            {
                flare = 1;
                Burst(center, 32, 9, Violet, 9, .095f);
            }
            enraged = boss.isEnraged;
            // Shed steam and dim the fissures during the real post-strike opening.
            if (attacked && !boss.isAttacking && !boss.isLanding && flare <= 0)
            {
                cooling = .44f;
                Burst(center + Vector2.up, 6, 2.3f, Fade(new Color(.84f,.77f,.98f), .4f), 0, .38f);
            }
            attacked = boss.isAttacking;
            if (attacked) cooling = 0;
            Skin(cooling / .44f);
            cooling = Mathf.Max(0, cooling - dt);
            flare = Mathf.Max(0, flare - dt * 1.5f);
            var ground = Physics2D.Raycast(center, Vector2.down, 35f, boss.groundLayer);
            if (ground.collider)
            {
                float height = Mathf.Max(0, body.bounds.min.y - ground.point.y);
                Halo(ground.point, 4.3f + height*.14f, .43f, Fade(Color.black, .48f / (1 + height*.2f)));
                Animate(pose, ground.point, height);
            }
            if (shock > 0)
            {
                float t = 1 - shock / .42f;
                float radius = boss.impactRadius * Mathf.Sqrt(t);
                for (int side = -1; side <= 1; side += 2)
                    Halo(impact + Vector2.right * radius * side, 1.45f, .38f, Fade(Gold, 1-t));
                shock -= dt;
            }
        }
        CounterVisuals(dt);
        Particles(dt);
        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
    }
}
