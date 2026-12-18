using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChronovarPhase3 : ChronovarState
{
    public float attackCooldown = 3f;
    private const float TellDuration = 0.7f;
    private const int MaxChainMoves = 2;
    private float attackTimer = 0f;
    private int attackIndex;
    private bool lastWasTail;
    private readonly ChronovarComboTracker combo = new ChronovarComboTracker();

    public override void EnterState()
    {
        Debug.Log("Entered Chronovar Phase 3");
        combo.Reset();
        lastWasTail = false;
        chronovar.isFlying = false;
        chronovar.isEnraged = true;
        chronovar.anim.SetBool("isFlying", false);
        chronovar.StartCoroutine(chronovar.Phase3EntryRoutine());
        attackIndex = 0;
        attackTimer = attackCooldown;
    }

    public override void Exit()
    {
        combo.Reset();
    }

    public override void UpdateState()
    {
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
        // An echo (or lava still resolving) keeps the next move from overlapping it.
        if (chronovar.ActiveHazardCount > 0) return;

        attackTimer -= Time.deltaTime;
        if (attackTimer > 0f) return;

        combo.Chain = 0;
        if (Gap() <= chronovar.TailReach && attackIndex % 3 == 2) StartAttack(0);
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
}
