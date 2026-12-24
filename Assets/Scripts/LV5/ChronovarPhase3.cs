using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChronovarPhase3 : ChronovarState
{
    public float attackCooldown = 3f;
    [Tooltip("Loop 3 health ratio that breaks the hour (once per encounter).")]
    public float desperationThreshold = 0.15f;
    [Tooltip("Loops 2+: every Nth attack summons past selves instead. 0 disables.")]
    public int pastSelfEvery = 4;
    private const float TellDuration = 0.7f;
    private const int MaxChainMoves = 2;
    private const float TrailInterval = 0.2f;
    private float attackTimer = 0f;
    private int attackIndex;
    private int pastSummons;
    private bool lastWasTail;
    private bool hourBroken;
    private readonly ChronovarComboTracker combo = new ChronovarComboTracker();
    private readonly Vector2[] trail = new Vector2[14];
    private int trailCount, trailHead;
    private float trailTimer;

    public override void EnterState()
    {
        Debug.Log("Entered Chronovar Phase 3");
        combo.Reset();
        lastWasTail = false;
        hourBroken = false;
        trailCount = 0;
        trailTimer = 0f;
        chronovar.isFlying = false;
        chronovar.isEnraged = true;
        chronovar.anim.SetBool("isFlying", false);
        chronovar.StartCoroutine(chronovar.Phase3EntryRoutine());
        pastSummons = 0;
        attackIndex = 0;
        attackTimer = attackCooldown;
    }

    public override void Exit()
    {
        combo.Reset();
    }

    public override void UpdateState()
    {
        SampleTrail();
        if (ShouldBreakHour()) { BreakHour(); return; }
        // Wait until the current attack finishes, then fire the next on a cooldown.
        if (chronovar.isAttacking) return;

        if (combo.Awaiting) { combo.Awaiting = false; AfterAttack(); }
        chronovar.GroundMove();

        if (combo.IsPending)
        {
            if (!combo.TickTelegraph()) return;
            // Re-check range: the telegraph never commits a sweep the player has left.
            if (combo.Pending == 0 && Gap() > chronovar.TailReach) FinishChain();
            else StartAttack(combo.Pending);
            return;
        }
        // An echo, past self, or lava still resolving keeps the next move from overlapping it.
        if (chronovar.ActiveHazardCount > 0) return;

        attackTimer -= Time.deltaTime;
        if (attackTimer > 0f) return;

        combo.Chain = 0;
        if (WantsPastSelf()) SummonPastSelves();
        else if (Gap() <= chronovar.TailReach && attackIndex % 3 == 2) StartAttack(0);
        else StartAttack(1 + attackIndex % 2);
        attackIndex++;
        attackTimer = attackCooldown;
    }

    private float Gap()
    {
        return Mathf.Abs(chronovar.transform.position.x - chronovar.player.position.x);
    }

    // 0 = tail sweep, 1 = single lava, 2 = lava volley (Phase3AttackRoutine pattern + 1).
    private void StartAttack(int move)
    {
        combo.Pending = -1;
        combo.Chain++;
        combo.Awaiting = true;
        lastWasTail = move == 0;
        if (move == 0) chronovar.StartCoroutine(chronovar.Phase1TailRoutine());
        else chronovar.StartCoroutine(chronovar.Phase3AttackRoutine(move - 1));
    }

    // Loop 2 pairs lava <-> sweep every second attack behind a tell. Loop 3
    // does it every attack and finishes with an echo strike.
    private void AfterAttack()
    {
        int loop = chronovar.LoopNumber;
        bool wants = loop >= 3 || (loop == 2 && (combo.Chains + 1) % 2 == 0);
        if (wants && combo.Chain < MaxChainMoves && !chronovar.isDead)
        {
            int next = lastWasTail ? 1 : Gap() <= chronovar.TailReach ? 0 : -1;
            if (next >= 0)
            {
                combo.Telegraph(chronovar, next, TellDuration);
                if (combo.IsPending) return;
            }
        }
        FinishChain();
    }

    private void FinishChain()
    {
        combo.EndChain(chronovar, chronovar.LoopNumber >= 3);
        attackTimer = attackCooldown;
    }

    private bool WantsPastSelf()
    {
        return chronovar.LoopNumber >= 2 && pastSelfEvery > 0 && (attackIndex == 0 ? LoopMemory.HasSwings(chronovar.LoopNumber - 1) :
                attackIndex % pastSelfEvery == pastSelfEvery - 1);
    }

    // Loop 2 replays loop 1. Loop 3 alternates loops 1 and 2; Nightmare sends both, flanking.
    private void SummonPastSelves()
    {
        if (chronovar.LoopNumber >= 3 && LevelFiveRun.Nightmare)
        {
            ChronovarPastSelf.Summon(chronovar, 1, 1f);
            ChronovarPastSelf.Summon(chronovar, 2, -1f);
            return;
        }
        int source = chronovar.LoopNumber >= 3 ? 2 - pastSummons++ % 2 : 1;
        ChronovarPastSelf.Summon(chronovar, source);
    }

    private bool ShouldBreakHour()
    {
        return !hourBroken && chronovar.LoopNumber >= 3 && chronovar.currentHealth > 0 &&
            chronovar.currentHealth <= chronovar.maxHealth * desperationThreshold;
    }

    // Interrupts whatever is running so a burst cannot skip the desperation.
    private void BreakHour()
    {
        hourBroken = true;
        combo.Reset();
        chronovar.CancelAttacks();
        ChronovarHourShatter.Begin(chronovar, RecentTrail());
        attackTimer = attackCooldown;
    }

    private void SampleTrail()
    {
        trailTimer -= Time.deltaTime;
        if (trailTimer > 0f) return;
        trailTimer = TrailInterval;
        Collider2D body = chronovar.player.GetComponent<Collider2D>();
        trail[trailHead] = body != null ? (Vector2)body.bounds.center : (Vector2)chronovar.player.position;
        trailHead = (trailHead + 1) % trail.Length;
        trailCount = Mathf.Min(trailCount + 1, trail.Length);
    }

    private List<Vector2> RecentTrail()
    {
        var points = new List<Vector2>(trailCount);
        for (int i = 1; i <= trailCount; i++)
            points.Add(trail[(trailHead - i + trail.Length) % trail.Length]);
        return points;
    }
}
