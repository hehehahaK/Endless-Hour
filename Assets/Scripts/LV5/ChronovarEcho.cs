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

    private void Update()
    {
        if (owner == null || owner.isDead) { Remove(); return; }
        if (IsResolved)
        {
            // Resolved flash: fade ghost and ring, then clean up.
            float f = Mathf.Clamp01((Time.time - resolvedAt) / Flash);
            if (ghost != null) ghost.color = new Color(1f, 0.85f, 1f, 0.6f * (1f - f));
            ring.startColor = ring.endColor = new Color(1f, 0.85f, 1f, 1f - f);
            if (f >= 1f) Remove();
            return;
        }
        float t = Mathf.Clamp01((Time.time - startTime) / duration);
        if (!strike) transform.position = owner.transform.position;
        Refresh(t);
        if (t < 1f) return;
        if (strike) Resolve();
        else if (Time.time - startTime > duration + TellHold) Remove(); // safety: tracker normally removes it
    }

    private void Resolve()
    {
        resolvedAt = Time.time;
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(center, endRadius))
        {
            PlayerSuperclass target = CombatHurtboxes.Player(hit);
            if (target == null) continue;
            target.TakeDamage(damage);
            break;
        }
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
