using UnityEngine;

public class ChronovarPhase1 : ChronovarState
{
    public int NumberOfAttacks = 3;
    private const float AttackCooldown = 1f;
    private const float TellDuration = 0.55f;
    private const int MaxChainMoves = 2;
    private float attackTimer;
    private int lastAttack;
    private readonly ChronovarComboTracker combo = new ChronovarComboTracker();

    public override void EnterState()
    {
        attackTimer = AttackCooldown;
        lastAttack = -1;
        combo.Reset();
        chronovar.isFlying = false;
        chronovar.rb.gravityScale = 1f;
        chronovar.ReturnToLocomotion();
    }

    public override void Exit()
    {
        combo.Reset();
    }

    public override void UpdateState()
    {
        if (chronovar == null || chronovar.player == null || chronovar.isAttacking) return;

        if (combo.Awaiting) { combo.Awaiting = false; AfterAttack(); }
        chronovar.GroundMove();

        if (combo.IsPending)
        {
            if (!combo.TickTelegraph()) return;
            int next = FollowUp(Gap());
            if (next >= 0 && next == combo.Pending) StartAttack(next);
            else FinishChain();
            return;
        }
        // An echo from the previous chain keeps the boss quiet until it resolves.
        if (chronovar.ActiveHazardCount > 0) return;

        float gap = Gap();
        if (gap > chronovar.shortRange) return;
        attackTimer -= Time.deltaTime;
        if (attackTimer > 0f) return;

        int attack = ChooseAttack(gap);
        if (attack < 0) return;
        attackTimer = AttackCooldown;
        combo.Chain = 0;
        StartAttack(attack);
    }

    private float Gap()
    {
        return Mathf.Abs(chronovar.player.position.x - chronovar.transform.position.x);
    }

    private void StartAttack(int attack)
    {
        lastAttack = attack;
        combo.Pending = -1;
        combo.Chain++;
        combo.Awaiting = true;
        switch (attack)
        {
            case 0: chronovar.StartCoroutine(chronovar.Phase1TailRoutine()); break;
            case 1: chronovar.StartCoroutine(chronovar.Phase1LungeRoutine()); break;
            case 2: chronovar.StartCoroutine(chronovar.Phase1BiteRoutine()); break;
        }
    }

    // Loop 1 never chains. Loop 2 chains every second attack with a tell;
    // loop 3 chains every attack and ends the chain with an echo strike.
    private void AfterAttack()
    {
        int loop = chronovar.LoopNumber;
        bool wants = loop >= 3 || (loop == 2 && (combo.Chains + 1) % 2 == 0);
        if (wants && combo.Chain < MaxChainMoves && !chronovar.isDead)
        {
            int next = FollowUp(Gap());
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
        attackTimer = AttackCooldown;
    }

    // Pairs follow the player's spacing: bite<->sweep inside both reaches.
    // Loop 3 may also lunge after a bite or sweep when the player backs away.
    private int FollowUp(float gap)
    {
        bool tail = gap <= chronovar.TailReach;
        bool bite = NumberOfAttacks >= 3 &&
            gap >= chronovar.biteHitboxOffset.x - chronovar.biteHitboxSize.x * 0.5f &&
            gap <= chronovar.BiteReach;
        if (lastAttack == 2 && tail) return 0;
        if (lastAttack == 0 && bite) return 2;
        if (lastAttack == 1) return tail ? 0 : bite ? 2 : -1;
        if (chronovar.LoopNumber >= 3 && NumberOfAttacks >= 2 && lastAttack != 1 &&
            gap > Mathf.Max(chronovar.TailReach, chronovar.BiteReach) && gap <= chronovar.shortRange)
            return 1;
        return -1;
    }

    private int ChooseAttack(float gap)
    {
        // Reserve the lunge for closing space. At melee range vary the strike
        // without repeating the previous move when another can reach.
        bool tail = gap <= chronovar.TailReach;
        bool bite = NumberOfAttacks >= 3 &&
            gap >= chronovar.biteHitboxOffset.x - chronovar.biteHitboxSize.x * 0.5f &&
            gap <= chronovar.BiteReach;
        if (tail && bite)
            lastAttack = lastAttack == 0 ? 2 : lastAttack == 2 ? 0 : Random.value < 0.5f ? 0 : 2;
        else if (bite) lastAttack = 2;
        else if (tail) lastAttack = 0;
        else if (NumberOfAttacks >= 2) lastAttack = 1;
        else return -1;
        return lastAttack;
    }
}
