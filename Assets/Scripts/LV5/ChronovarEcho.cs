using UnityEngine;

// Violet time echo. Two flavours share one ring renderer:
//  - tell:   contracts around the boss to announce a second move (no damage).
//  - strike: a ghost snapshot of the boss and a ring that contracts onto a
//            position locked at spawn; damages only if the player is still
//            inside the final ring when the clock expires.
// Both register as Chronovar hazards, so CancelAttacks, phase changes, resets
// and death destroy them. Timing uses scaled time, so pausing freezes them.
public class ChronovarEcho : MonoBehaviour
{
    public const float StrikeDelay = 1.1f;
    private const float Flash = 0.18f;
    private const float TellHold = 0.5f;
    private const int Points = 48;
    private static Material ringMaterial;
    private static readonly Color Violet = new Color(0.62f, 0.25f, 1f);

    private Chronovar owner;
    private LineRenderer ring;
    private LineRenderer boundary;
    private SpriteRenderer ghost;
    private bool strike;
    private Vector2 center;
    private float startTime, duration, startRadius, endRadius;
    private int damage;
    private float resolvedAt = -1f;
    private bool removed;
    private bool attempted, reflected;
    private UnityEngine.UI.Text cue;
    private static readonly Color Gold = new Color(1f, .8f, .28f);
    private bool GoldWindow => Time.time >= startTime + duration * .7f && !IsDue;

    public bool IsStrike => strike;
    public bool IsResolved => resolvedAt >= 0f;
    public Vector2 Center => center;
    public float Radius => endRadius;
    public float Duration => duration;
    public bool IsDue => Time.time >= startTime + duration;

    public static ChronovarEcho CreateTell(Chronovar boss, float duration)
    {
        if (boss == null) return null;
        return Build(boss, "Chronovar Tell", boss.transform.position, duration, 3.2f, 1.6f, false, 0);
    }

    // Locks the player's current body centre. Returns null when there is no
    // sprite to snapshot, so callers simply skip the echo.
    public static ChronovarEcho CreateStrike(Chronovar boss, float delay = StrikeDelay)
    {
        if (boss == null || boss.isDead || boss.player == null ||
            boss.spriteRenderer == null || boss.spriteRenderer.sprite == null) return null;
        Collider2D body = boss.player.GetComponent<Collider2D>();
        Vector2 point = body != null ? (Vector2)body.bounds.center : (Vector2)boss.player.position;
        float radius = Mathf.Max(0.5f, boss.lavaImpactRadius);
        ChronovarEcho echo = Build(boss, "Chronovar Echo", point, delay, radius * 2.4f, radius, true,
            Mathf.Max(1, boss.attackDamage));
        echo.BuildGhost(boss);
        var hud = boss.GetComponentInChildren<Canvas>();
        if (hud != null)
        {
            echo.cue = ChronovarBossHealthUI.Caption(hud.transform, "Echo counter", null, 29,
                TextAnchor.MiddleCenter, Color.white);
            var rect = echo.cue.rectTransform;
            rect.anchorMin = new Vector2(0, .12f);
            rect.anchorMax = new Vector2(1, .12f);
            echo.cue.text = "TAP SHIFT or F DODGE   /   Q ON GOLD";
        }
        return echo;
    }

    private static ChronovarEcho Build(Chronovar boss, string name, Vector2 position, float duration,
        float startRadius, float endRadius, bool strike, int damage)
    {
        GameObject go = new GameObject(name);
        go.transform.position = position;
        ChronovarEcho echo = go.AddComponent<ChronovarEcho>();
        echo.owner = boss;
        echo.strike = strike;
        echo.center = position;
        echo.duration = Mathf.Max(0.05f, duration);
        echo.startRadius = startRadius;
        echo.endRadius = endRadius;
        echo.damage = damage;
        echo.startTime = Time.time;
        echo.ring = echo.AddRing(go, 0.1f, 40);
        if (strike) echo.boundary = echo.AddRing(new GameObject("Echo Boundary"), 0.05f, 39);
        if (echo.boundary != null)
        {
            echo.boundary.transform.SetParent(go.transform, false);
            echo.DrawCircle(echo.boundary, endRadius);
        }
        echo.Refresh(0f);
        boss.RegisterHazard(go);
        return echo;
    }

    private LineRenderer AddRing(GameObject target, float width, int order)
    {
        LineRenderer line = target.AddComponent<LineRenderer>();
        if (ringMaterial == null) ringMaterial = new Material(Shader.Find("Sprites/Default"));
        line.sharedMaterial = ringMaterial;
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = Points;
        line.startWidth = line.endWidth = width;
        line.sortingOrder = order;
        if (owner != null && owner.spriteRenderer != null)
        {
            line.sortingLayerID = owner.spriteRenderer.sortingLayerID;
            line.sortingOrder = owner.spriteRenderer.sortingOrder + (order > 39 ? 3 : 2);
        }
        return line;
    }

    private void BuildGhost(Chronovar boss)
    {
        SpriteRenderer source = boss.spriteRenderer;
        GameObject go = new GameObject("Echo Ghost");
        go.transform.SetParent(transform, false);
        Vector3 offset = source.transform.position - boss.transform.position;
        go.transform.position = new Vector3(center.x, boss.transform.position.y, boss.transform.position.z) + offset;
        go.transform.localScale = source.transform.lossyScale;
        ghost = go.AddComponent<SpriteRenderer>();
        ghost.sprite = source.sprite;
        ghost.color = new Color(Violet.r, Violet.g, Violet.b, 0.12f);
        ghost.flipX = source.flipX;
        ghost.sortingLayerID = source.sortingLayerID;
        ghost.sortingOrder = source.sortingOrder - 1;
    }

    private void DrawCircle(LineRenderer line, float radius)
    {
        for (int i = 0; i < Points; i++)
        {
            float a = i * Mathf.PI * 2f / Points;
            line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
        }
    }

    private void Refresh(float t)
    {
        float eased = Mathf.SmoothStep(0f, 1f, t);
        DrawCircle(ring, Mathf.Lerp(startRadius, endRadius, eased));
        Color c = Color.Lerp(new Color(Violet.r, Violet.g, Violet.b, 0.35f), new Color(1f, 0.85f, 1f, 1f), t);
        ring.startColor = ring.endColor = c;
        if (boundary != null)
            boundary.startColor = boundary.endColor = new Color(Violet.r, Violet.g, Violet.b, 0.25f + 0.4f * t);
        if (ghost != null)
            ghost.color = new Color(Violet.r, Violet.g, Violet.b, Mathf.Lerp(0.12f, 0.6f, t));
    }

    private void TryReflect()
    {
        if (!strike || attempted || IsResolved || IsDue || Time.timeScale == 0 || owner.player == null) return;
        var body = owner.player.GetComponent<Collider2D>();
        // Out of reach costs nothing; an early press from inside the ring still commits.
        if (body == null || !body.enabled ||
            (body.ClosestPoint(center) - center).sqrMagnitude > endRadius * endRadius) return;
        attempted = true;
        if (!GoldWindow)
        {
            if (cue != null) cue.text = "COUNTER SPENT   /   TAP SHIFT or F DODGE";
            return;
        }
        reflected = true;
        resolvedAt = Time.time;
        if (cue != null) { cue.text = "REFLECTED"; cue.color = Gold; }
        if (boundary != null) boundary.enabled = false;
        LevelFiveRun.Counter();
        ChronovarSound sound = owner.GetComponent<ChronovarSound>();
        if (sound != null) sound.PlayCounterBreak();
        ChronovarEffects fx = owner.GetComponent<ChronovarEffects>();
        if (fx != null) fx.PlayCounterBurst(center);
        owner.TakeDamage(damage);
    }

    private void Update()
    {
        if (owner == null || owner.isDead) { Remove(); return; }
        if (IsResolved)
        {
            // Resolved flash: fade ghost and ring, then clean up.
            float f = Mathf.Clamp01((Time.time - resolvedAt) / (reflected ? .42f : Flash));
            if (reflected)
            {
                DrawCircle(ring, endRadius * (1 + 1.6f * f));
                ring.startColor = ring.endColor = new Color(1, .8f, .28f, 1 - f);
                if (ghost != null)
                {
                    ghost.color = ring.startColor;
                    if (owner.spriteRenderer != null) ghost.transform.position = Vector3.Lerp(ghost.transform.position, owner.spriteRenderer.transform.position, f);
                }
                if (f >= 1) Remove();
                return;
            }
            if (ghost != null) ghost.color = new Color(1f, 0.85f, 1f, 0.6f * (1f - f));
            ring.startColor = ring.endColor = new Color(1f, 0.85f, 1f, 1f - f);
            if (f >= 1f) Remove();
            return;
        }
        float t = Mathf.Clamp01((Time.time - startTime) / duration);
        if (!strike) transform.position = owner.transform.position;
        Refresh(t);
        if (strike && !attempted && GoldWindow)
        {
            ring.startColor = ring.endColor = Gold;
            boundary.startColor = boundary.endColor = Gold;
            if (cue != null) { cue.text = "[ Q ]   REFLECT"; cue.color = Gold; }
        }
        if (strike && Input.GetKeyDown(KeyCode.Q)) TryReflect();
        if (t < 1f) return;
        if (strike) Resolve();
        else if (Time.time - startTime > duration + TellHold) Remove(); // safety: tracker normally removes it
    }

    private void Resolve()
    {
        resolvedAt = Time.time;
        if (cue != null) cue.enabled = false;
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(center, endRadius))
        {
            PlayerSuperclass target = CombatHurtboxes.Player(hit);
            if (target == null) continue;
            LevelFiveRun.Hit(target, damage, "Your past caught up with you.");
            break;
        }
    }

    public void Remove()
    {
        if (removed) return;
        removed = true;
        if (cue != null) cue.enabled = false;
        gameObject.SetActive(false);
        if (owner != null) owner.UnregisterHazard(gameObject);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (cue != null) Destroy(cue.gameObject);
        removed = true;
        if (owner != null) owner.UnregisterHazard(gameObject);
    }
}

// Shared bookkeeping for the three phase states: one telegraphed follow-up
// move per chain slot, then (loop 3) an echo strike. Reset() on state entry or
// exit clears everything, and a telegraph destroyed by CancelAttacks cancels
// the pending move instead of firing it.
public sealed class ChronovarComboTracker
{
    public int Chain;          // moves started in the current chain
    public int Chains;         // chains finished since the state was entered
    public bool Awaiting;     // a move was started; evaluate when it ends
    public int Pending = -1;  // follow-up move id waiting on its telegraph
    private ChronovarEcho tell;

    public bool IsPending => Pending >= 0;

    public void Reset()
    {
        ClearTell();
        Pending = -1;
        Chain = 0;
        Chains = 0;
        Awaiting = false;
    }

    public void Telegraph(Chronovar boss, int next, float duration)
    {
        tell = ChronovarEcho.CreateTell(boss, duration);
        if (tell == null) { Pending = -1; return; }
        Pending = next;
    }

    // True once the telegraph has fully elapsed and the tell is removed.
    public bool TickTelegraph()
    {
        if (Pending < 0) return false;
        if (tell == null || !tell.isActiveAndEnabled) { Pending = -1; Chain = 0; return false; }
        // Use the visible ring's clock. The creation frame has already elapsed.
        if (!tell.IsDue) return false;
        ClearTell();
        return true;
    }

    public void EndChain(Chronovar boss, bool spawnEcho)
    {
        Pending = -1;
        if (spawnEcho && Chain > 0) ChronovarEcho.CreateStrike(boss);
        Chain = 0;
        Chains++;
    }

    private void ClearTell()
    {
        if (tell != null) tell.Remove();
        tell = null;
    }
}
