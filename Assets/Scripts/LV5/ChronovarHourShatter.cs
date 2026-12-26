using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Loop 3 desperation, once per encounter. Chronovar steps outside time (sword
// strikes glance off) and:
//  1. detonates the player's own recent path in reverse (keep moving forward),
//  2. sweeps a low clock-hand beam (jump or dodge), then a high one (stay grounded or dodge),
//  3. releases the hour: becomes vulnerable and fires a final echo strike (dodge or Q-reflect).
// Registered as a Chronovar hazard, so CancelAttacks (reset, death) removes it.
public sealed class ChronovarHourShatter : MonoBehaviour
{
    private const float RiftRadius = 1.15f, RiftSpacing = 1.2f, Windup = 0.45f, BeamGap = 0.4f, BeamFlash = 0.22f;
    private static readonly Color Violet = new Color(0.66f, 0.3f, 1f);
    private static readonly Color Tint = new Color(0.78f, 0.6f, 1f, 0.72f);
    private static Material lineMaterial;
    private static ChronovarHourShatter active;

    private sealed class Rift { public Vector2 Point; public float Spawn; public ChronovarLavaWarning Marker; public bool Spawned, Done; }

    private Chronovar owner;
    private readonly List<Rift> rifts = new List<Rift>();
    private LineRenderer beam;
    private Text caption;
    private float clock, lead, tell, floorY, height, left, right, beamStart, fired = -1f;
    private int beamIndex, damage, beamDamage;
    private bool unbound = true, removed;

    public static bool Shields(Chronovar boss) => active != null && active.owner == boss && active.unbound;

    // trail: player body centres, newest first.
    public static ChronovarHourShatter Begin(Chronovar boss, IList<Vector2> trail)
    {
        if (boss == null || boss.isDead || boss.player == null) return null;
        var shatter = new GameObject("Hour Shatter").AddComponent<ChronovarHourShatter>();
        shatter.Setup(boss, trail);
        boss.RegisterHazard(shatter.gameObject);
        return shatter;
    }

    private void Setup(Chronovar boss, IList<Vector2> trail)
    {
        owner = boss;
        active = this;
        bool nightmare = LevelFiveRun.Nightmare;
        lead = nightmare ? 0.7f : 0.9f;
        tell = nightmare ? 0.7f : 0.95f;
        float spacing = nightmare ? 0.12f : 0.17f;
        int maxRifts = nightmare ? 9 : 7;
        damage = boss.attackDamage;
        beamDamage = boss.lavaDamage;

        var body = boss.player.GetComponent<Collider2D>();
        var player = boss.player.GetComponent<PlayerSuperclass>();
        Vector2 center = body != null ? (Vector2)body.bounds.center : (Vector2)boss.player.position;
        height = body != null ? body.bounds.size.y : 2f;
        RaycastHit2D floor = player != null ? Physics2D.Raycast(center, Vector2.down, 60f, boss.groundLayer) : default;
        floorY = floor.collider != null ? floor.point.y : body != null ? body.bounds.min.y : center.y;
        Camera view = Camera.main;
        CameraZoom zoom = view != null ? view.GetComponent<CameraZoom>() : null;
        bool walled = zoom != null && zoom.IsLevelFiveArena;
        left = walled ? zoom.ArenaBounds.min.x - 1f : center.x - 40f;
        right = walled ? zoom.ArenaBounds.max.x + 1f : center.x + 40f;

        if (trail != null)
            foreach (Vector2 point in trail)
            {
                if (rifts.Count >= maxRifts) break;
                if (rifts.Exists(r => (r.Point - point).sqrMagnitude < RiftSpacing * RiftSpacing)) continue;
                rifts.Add(new Rift { Point = point, Spawn = Windup + rifts.Count * spacing });
            }
        if (rifts.Count == 0) rifts.Add(new Rift { Point = center, Spawn = Windup });
        beamStart = rifts[rifts.Count - 1].Spawn + lead + BeamGap;

        beam = gameObject.AddComponent<LineRenderer>();
        if (lineMaterial == null) lineMaterial = new Material(Shader.Find("Sprites/Default"));
        beam.sharedMaterial = lineMaterial;
        beam.useWorldSpace = true;
        beam.positionCount = 2;
        beam.enabled = false;
        if (boss.spriteRenderer != null)
        {
            beam.sortingLayerID = boss.spriteRenderer.sortingLayerID;
            beam.sortingOrder = boss.spriteRenderer.sortingOrder + 3;
        }

        var hud = boss.GetComponentInChildren<Canvas>();
        if (hud != null)
        {
            caption = ChronovarBossHealthUI.Caption(hud.transform, "Hour Shatter", boss.hudFont, 34,
                TextAnchor.MiddleCenter, new Color(0.86f, 0.72f, 1f));
            // On the dark masonry, level with the echo prompt; any higher sits on the floor edge.
            caption.rectTransform.anchorMin = new Vector2(0f, 0.12f);
            caption.rectTransform.anchorMax = new Vector2(1f, 0.12f);
            caption.text = "THE HOUR BREAKS  /  CHRONOVAR IS IMMUNE";
        }

        boss.isAttacking = true;
        if (boss.rb != null) boss.rb.velocity = new Vector2(0f, boss.rb.velocity.y);
        boss.FacePlayer();
        if (boss.anim != null && boss.anim.isActiveAndEnabled)
        {
            boss.anim.speed = 1f;
            boss.anim.Play("chronovarRoar", 0, 0f);
        }
    }

    private void Update()
    {
        if (owner == null || owner.isDead) { Remove(); return; }
        if (Time.deltaTime <= 0f) return;
        clock += Time.deltaTime;
        if (owner.spriteRenderer != null) owner.spriteRenderer.color = Tint;
        TickRifts();
        if (clock >= beamStart) TickBeam();
    }

    private void TickRifts()
    {
        foreach (Rift rift in rifts)
        {
            if (rift.Done) continue;
            if (!rift.Spawned && clock >= rift.Spawn)
            {
                rift.Spawned = true;
                rift.Marker = ChronovarLavaWarning.Create(owner, rift.Point, RiftRadius, lead);
            }
            if (clock < rift.Spawn + lead) continue;
            rift.Done = true;
            if (rift.Marker != null) rift.Marker.Remove();
            Hit(Physics2D.OverlapCircleAll(rift.Point, RiftRadius), damage);
        }
    }

    // Low band clears with a jump; high band only catches a jumping player.
    private void Band(out float bottom, out float top)
    {
        if (beamIndex == 0) { bottom = floorY - 0.3f; top = floorY + height * 0.55f; }
        else { bottom = floorY + height + 0.3f; top = bottom + height * 0.6f; }
    }

    private void TickBeam()
    {
        float t = clock - beamStart;
        Band(out float bottom, out float top);
        float mid = (bottom + top) * 0.5f;
        beam.enabled = true;
        beam.SetPosition(0, new Vector3(left, mid));
        beam.SetPosition(1, new Vector3(right, mid));
        if (fired < 0f)
        {
            if (caption != null) caption.text = (beamIndex == 0 ? "LEAP" : "STAY GROUNDED") + "  /  CHRONOVAR IS IMMUNE";
            float p = Mathf.Clamp01(t / tell);
            beam.startWidth = beam.endWidth = 0.05f + 0.05f * Mathf.Repeat(t * 6f, 1f);
            beam.startColor = beam.endColor = new Color(Violet.r, Violet.g, Violet.b, 0.3f + 0.6f * p);
            if (t < tell) return;
            fired = t;
            Hit(Physics2D.OverlapBoxAll(new Vector2((left + right) * 0.5f, mid), new Vector2(right - left, top - bottom), 0f), beamDamage);
        }
        float f = Mathf.Clamp01((t - fired) / BeamFlash);
        beam.startWidth = beam.endWidth = top - bottom;
        beam.startColor = beam.endColor = Color.Lerp(new Color(1f, 0.95f, 1f, 0.95f), new Color(Violet.r, Violet.g, Violet.b, 0f), f);
        if (t - fired < BeamFlash + 0.25f) return;
        beamStart = clock;
        fired = -1f;
        if (++beamIndex >= 2) Release();
    }

    private void Release()
    {
        RestoreBoss();
        ChronovarEcho.CreateStrike(owner);
        owner.isAttacking = false;
        owner.ReturnToLocomotion();
        Remove();
    }

    private static void Hit(Collider2D[] hits, int amount)
    {
        foreach (Collider2D hit in hits)
        {
            PlayerSuperclass target = CombatHurtboxes.Player(hit);
            if (target == null) continue;
            LevelFiveRun.Hit(target, amount, "Even the hands of the clock can cut.");
            return;
        }
    }

    private void RestoreBoss()
    {
        if (!unbound) return;
        unbound = false;
        if (active == this) active = null;
        if (owner != null && owner.spriteRenderer != null) owner.spriteRenderer.color = Color.white;
    }

    public void Remove()
    {
        if (removed) return;
        removed = true;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void OnDisable() => RestoreBoss();

    private void OnDestroy()
    {
        removed = true;
        RestoreBoss();
        if (caption != null) Destroy(caption.gameObject);
        if (owner != null) owner.UnregisterHazard(gameObject);
    }
}
