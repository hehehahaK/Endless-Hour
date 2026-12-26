using System.Collections.Generic;
using UnityEngine;

// One player swing as recorded during a loop.
public sealed class PastSwing
{
    public float Time;
    public float X;
    public float Facing;
    public bool Airborne;
    public Sprite Ready, Strike;
}

// Player swings survive scene loads so later loops can replay them.
// shortcut: memory is per app session (static); persist it if runs must survive a restart.
public static class LoopMemory
{
    private const int Capacity = 64;
    private const float StringGap = 1.4f;
    private const int MaxString = 4;
    private static readonly List<PastSwing>[] loops = { new List<PastSwing>(), new List<PastSwing>(), new List<PastSwing>() };
    private static readonly int[] cursor = new int[3];

    public static int Loop { get; private set; }

    // Entering loop N forgets loop N and later, so a fresh run never replays a stale one.
    public static void Begin(int loop)
    {
        Loop = loop >= 1 && loop <= 3 ? loop : 0;
        if (Loop == 0) return;
        for (int i = Loop - 1; i < loops.Length; i++) { loops[i].Clear(); cursor[i] = 0; }
    }

    public static PastSwing Record(Vector2 position, float facing, bool airborne, Sprite ready)
    {
        if (Loop == 0) return null;
        List<PastSwing> list = loops[Loop - 1];
        if (list.Count >= Capacity) list.RemoveAt(0);
        var swing = new PastSwing
        {
            Time = UnityEngine.Time.time, X = position.x, Facing = Mathf.Sign(facing), Airborne = airborne, Ready = ready
        };
        list.Add(swing);
        return swing;
    }

    // Splits a loop into attack strings and cycles through them, preferring combos.
    public static bool HasSwings(int loop) => loop >= 1 && loop <= loops.Length && loops[loop-1].Count > 0;

    public static List<PastSwing> Recall(int loop)
    {
        if (loop < 1 || loop > 3) return null;
        var strings = new List<List<PastSwing>>();
        List<PastSwing> current = null;
        PastSwing last = null;
        foreach (PastSwing swing in loops[loop - 1])
        {
            if (current == null || current.Count >= MaxString || swing.Time - last.Time > StringGap || swing.Time < last.Time)
                strings.Add(current = new List<PastSwing>());
            current.Add(swing);
            last = swing;
        }
        if (strings.Exists(s => s.Count > 1)) strings.RemoveAll(s => s.Count < 2);
        if (strings.Count == 0) return null;
        return strings[cursor[loop - 1]++ % strings.Count];
    }
}

// A corrupted copy of the player replaying one recorded attack string.
// Counterplay: each swing telegraphs the player's real sword box. Dodge
// through it (perfect dodge), step out of reach, or strike the copy: one hit
// staggers its tell, a second hit or any empowered strike shatters it.
// It is a Chronovar hazard, so phase changes, resets and death clear it.
public sealed class ChronovarPastSelf : MonoBehaviour
{
    private enum Stage { Arrive, Tell, Strike, Recover, Leave, Shatter }
    private const float ArriveTime = 0.45f, StrikeTime = 0.12f, LeaveTime = 0.35f, ShatterTime = 0.25f;
    private const float MinRecover = 0.18f, MaxRecover = 0.9f, ApproachGap = 0.9f, OpeningStep = 1.3f, MaxStep = 2.5f, AirHop = 1.1f;
    private static readonly Color Corrupt = new Color(0.58f, 0.2f, 0.95f);
    private static readonly Color Warn = new Color(1f, 0.3f, 0.55f);
    private static Material lineMaterial;

    private Chronovar owner;
    private List<PastSwing> swings;
    private SpriteRenderer body;
    private BoxCollider2D hurtbox;
    private LineRenderer outline;
    private Sprite fallback;
    private Vector3 scale;
    private Vector2 boxOffset, boxSize;
    private attackhitbox6 sword;
    private Stage stage;
    private int index, health = 2, damage;
    private float clock, tell, recover, mirror, swingFacing, baseY, hop, fromX, toX, minX, maxX, flash;
    private bool removed;

    public bool IsAlive => !removed && stage != Stage.Shatter;

    // side: +1/-1 forces which way the copy faces; 0 uses the recorded facing.
    public static ChronovarPastSelf Summon(Chronovar boss, int sourceLoop, float side = 0f)
    {
        if (boss == null || boss.isDead || boss.player == null) return null;
        var player = boss.player.GetComponent<PlayerSuperclass>();
        var playerBody = boss.player.GetComponent<Collider2D>();
        var playerSprite = boss.player.GetComponent<SpriteRenderer>();
        if (player == null || playerBody == null || playerSprite == null) return null;
        List<PastSwing> recorded = LoopMemory.Recall(sourceLoop) ?? DefaultString(LivePose(player, playerSprite));

        var go = new GameObject("Past Self (loop " + sourceLoop + ")");
        go.layer = 0; // The ledges use Ignore Raycast in this arena.
        var self = go.AddComponent<ChronovarPastSelf>();
        self.Setup(boss, player, playerBody, playerSprite, recorded, side);
        boss.RegisterHazard(go);
        return self;
    }

    // Never the dodge art Atreus5 lays over the animated frame.
    private static Sprite LivePose(PlayerSuperclass player, SpriteRenderer playerSprite) =>
        player is Atreus5 atreus ? atreus.PoseSprite : playerSprite.sprite;

    // Used when a loop was loaded directly and nothing was recorded.
    private static List<PastSwing> DefaultString(Sprite pose)
    {
        var list = new List<PastSwing>();
        for (int i = 0; i < 3; i++)
            list.Add(new PastSwing { Time = i * 0.7f, X = i, Facing = 1f, Ready = pose, Strike = pose });
        return list;
    }

    private void Setup(Chronovar boss, PlayerSuperclass player, Collider2D playerBody, SpriteRenderer playerSprite,
        List<PastSwing> recorded, float side)
    {
        owner = boss;
        swings = recorded;
        bool nightmare = LevelFiveRun.Nightmare;
        tell = nightmare ? 0.36f : 0.5f;
        damage = boss.attackDamage; // already raised in Nightmare
        fallback = LivePose(player, playerSprite);
        Transform p = player.transform;
        scale = new Vector3(Mathf.Abs(p.lossyScale.x), Mathf.Abs(p.lossyScale.y), 1f);

        sword = player.GetComponentInChildren<attackhitbox6>(true);
        SizeBox(recorded[0].Airborne);

        Bounds b = playerBody.bounds;
        RaycastHit2D ground = Physics2D.Raycast(b.center, Vector2.down, 60f, player.whatIsGround);
        baseY = ground.collider != null ? ground.point.y + (p.position.y - b.min.y) : p.position.y;
        Camera view = Camera.main;
        CameraZoom zoom = view != null ? view.GetComponent<CameraZoom>() : null;
        bool walled = zoom != null && zoom.IsLevelFiveArena;
        minX = walled ? zoom.ArenaBounds.min.x + 0.5f : float.NegativeInfinity;
        maxX = walled ? zoom.ArenaBounds.max.x - 0.5f : float.PositiveInfinity;

        // Stand just out of reach on the recorded side; the opening step closes in.
        float approach = boxOffset.x + boxSize.x * 0.5f + ApproachGap;
        float facing = side != 0f ? Mathf.Sign(side) : swings[0].Facing;
        float x = p.position.x - facing * approach;
        if (x < minX || x > maxX) { facing = -facing; x = p.position.x - facing * approach; }
        mirror = facing * swings[0].Facing;
        swingFacing = facing;
        transform.position = new Vector3(Mathf.Clamp(x, minX, maxX), baseY, p.position.z);
        transform.localScale = new Vector3(facing * scale.x, scale.y, 1f);

        body = gameObject.AddComponent<SpriteRenderer>();
        body.sortingLayerID = playerSprite.sortingLayerID;
        body.sortingOrder = playerSprite.sortingOrder - 1;
        body.sprite = Pose(swings[0].Ready, null);
        body.color = Color.clear;

        // Solid so the sword's trigger reports it; the player's own body passes through.
        hurtbox = gameObject.AddComponent<BoxCollider2D>();
        hurtbox.size = new Vector2(b.size.x / scale.x, b.size.y / scale.y);
        hurtbox.offset = new Vector2(0f, (b.center.y - p.position.y) / scale.y);
        gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        foreach (Collider2D c in player.GetComponentsInChildren<Collider2D>(true))
            if (!c.isTrigger) Physics2D.IgnoreCollision(hurtbox, c); // keep the sword trigger live

        var line = new GameObject("Past Self Telegraph");
        line.transform.SetParent(transform, false);
        outline = line.AddComponent<LineRenderer>();
        if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default"));
        outline.sharedMaterial = lineMaterial;
        outline.useWorldSpace = true;
        outline.loop = true;
        outline.positionCount = 4;
        outline.startWidth = outline.endWidth = 0.06f;
        outline.sortingLayerID = body.sortingLayerID;
        outline.sortingOrder = playerSprite.sortingOrder + 2;
        outline.enabled = false;
    }

    // Reach is the player's own sword box for that kind of swing.
    private void SizeBox(bool airborne)
    {
        if (sword == null)
        {
            boxOffset = new Vector2(1.4f, 0.2f);
            boxSize = new Vector2(2.2f, 1.8f);
            return;
        }
        sword.Reach(airborne, out Vector2 center, out Vector2 size);
        boxOffset = Vector2.Scale(center, scale);
        boxSize = Vector2.Scale(size, scale) * 1.1f;
    }

    private Sprite Pose(Sprite preferred, Sprite backup) => preferred != null ? preferred : backup != null ? backup : fallback;

    private void Update()
    {
        if (owner == null || owner.isDead || owner.player == null) { Remove(); return; }
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        clock += dt;
        flash = Mathf.Max(0f, flash - dt);
        switch (stage)
        {
            case Stage.Arrive:
                Tint(Mathf.Clamp01(clock / ArriveTime), 0f);
                if (clock >= ArriveTime) BeginSwing(0);
                break;
            case Stage.Tell:
                float t = Mathf.Clamp01(clock / tell);
                Place(Mathf.Lerp(fromX, toX, Mathf.SmoothStep(0f, 1f, t)),
                    swings[index].Airborne ? AirHop * Mathf.Sin(t * Mathf.PI * 0.5f) : 0f);
                // Final 30%: the box blinks white — swing is imminent.
                bool imminent = t > 0.7f && Mathf.Repeat(clock * 16f, 1f) < 0.5f;
                Tint(1f, t);
                DrawBox(imminent ? Color.white : new Color(Warn.r, Warn.g, Warn.b, 0.25f + 0.6f * t), 0.04f + 0.04f * t);
                if (clock >= tell) Strike();
                break;
            case Stage.Strike:
                Tint(1f, 1f);
                DrawBox(Color.white, 0.1f);
                if (clock < StrikeTime) break;
                clock = 0f;
                stage = index + 1 < swings.Count ? Stage.Recover : Stage.Leave;
                break;
            case Stage.Recover:
                Place(transform.position.x, Mathf.MoveTowards(hop, 0f, dt * AirHop / Mathf.Max(0.05f, recover)));
                Tint(1f, 0f);
                DrawBox(new Color(Warn.r, Warn.g, Warn.b, 0.3f * (1f - clock / recover)), 0.04f);
                if (clock >= recover) BeginSwing(index + 1);
                break;
            case Stage.Leave:
                outline.enabled = false;
                Place(transform.position.x, Mathf.MoveTowards(hop, 0f, dt * AirHop / LeaveTime));
                Tint(1f - clock / LeaveTime, 0f);
                if (clock >= LeaveTime) Remove();
                break;
            case Stage.Shatter:
                float f = Mathf.Clamp01(clock / ShatterTime);
                transform.localScale = new Vector3(swingFacing * scale.x, scale.y, 1f) * (1f + 0.35f * f);
                body.color = new Color(1f, 0.85f, 1f, 1f - f);
                if (f >= 1f) Remove();
                break;
        }
    }

    private void BeginSwing(int i)
    {
        index = i;
        stage = Stage.Tell;
        clock = 0f;
        PastSwing swing = swings[i];
        SizeBox(swing.Airborne);
        swingFacing = swing.Facing * mirror;
        transform.localScale = new Vector3(swingFacing * scale.x, scale.y, 1f);
        // Replays the player's footwork between swings, along that swing's facing.
        float advance = i == 0 ? OpeningStep : Mathf.Clamp((swing.X - swings[i - 1].X) * swing.Facing, -1f, MaxStep);
        fromX = transform.position.x;
        toX = Mathf.Clamp(fromX + swingFacing * advance, minX, maxX);
        body.sprite = Pose(swing.Ready, null);
        recover = i + 1 < swings.Count
            ? Mathf.Clamp(swings[i + 1].Time - swing.Time - tell - StrikeTime, MinRecover, MaxRecover) : 0f;
    }

    private void Strike()
    {
        stage = Stage.Strike;
        clock = 0f;
        body.sprite = Pose(swings[index].Strike, swings[index].Ready);
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(BoxCenter(), boxSize, 0f))
        {
            PlayerSuperclass target = CombatHurtboxes.Player(hit);
            if (target == null) continue;
            LevelFiveRun.Hit(target, damage, "You never learned to parry yourself.");
            break;
        }
    }

    // Called by the player's sword. Returns true when the hit registered.
    public bool TakeHit(bool empowered)
    {
        if (removed || stage == Stage.Leave || stage == Stage.Shatter) return false;
        health = empowered ? 0 : health - 1;
        flash = 0.1f;
        if (health > 0)
        {
            if (stage == Stage.Tell) clock = Mathf.Max(0f, clock - tell * 0.4f);
            return true;
        }
        stage = Stage.Shatter;
        clock = 0f;
        hurtbox.enabled = false;
        outline.enabled = false;
        return true;
    }

    private Vector2 BoxCenter() =>
        (Vector2)transform.position + new Vector2(swingFacing * boxOffset.x, boxOffset.y);

    private void Place(float x, float height)
    {
        hop = height;
        transform.position = new Vector3(Mathf.Clamp(x, minX, maxX), baseY + height, transform.position.z);
    }

    private void Tint(float alpha, float heat)
    {
        Color c = flash > 0f ? Color.white : Color.Lerp(Corrupt, Warn, heat * heat);
        c.a = 0.8f * Mathf.Clamp01(alpha);
        body.color = c;
    }

    private void DrawBox(Color color, float width)
    {
        Vector2 c = BoxCenter(), e = boxSize * 0.5f;
        outline.enabled = true;
        outline.startWidth = outline.endWidth = width;
        outline.startColor = outline.endColor = color;
        outline.SetPosition(0, new Vector3(c.x - e.x, c.y - e.y));
        outline.SetPosition(1, new Vector3(c.x - e.x, c.y + e.y));
        outline.SetPosition(2, new Vector3(c.x + e.x, c.y + e.y));
        outline.SetPosition(3, new Vector3(c.x + e.x, c.y - e.y));
    }

    public void Remove()
    {
        if (removed) return;
        removed = true;
        gameObject.SetActive(false);
        if (owner != null) owner.UnregisterHazard(gameObject);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        removed = true;
        if (owner != null) owner.UnregisterHazard(gameObject);
    }
}
