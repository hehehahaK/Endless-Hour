using UnityEngine;

public class ChronovarPhase2 : ChronovarState
{

    public int NumberOfAttacks = 2;
    private float attackCooldown = 2.5f;
    private const float TellDuration = 0.7f;
    private float attackTimer;
    private bool diveNext;
    private readonly ChronovarComboTracker combo = new ChronovarComboTracker();

    public override void EnterState()
    {
        diveNext = false;
        combo.Reset();
        chronovar.isFlying = true;
        chronovar.rb.gravityScale = 0f;
        chronovar.ReturnToLocomotion();
        attackTimer = attackCooldown;
    }

    public override void UpdateState()
    {
        if (!chronovar.isAttacking && !chronovar.isLanding)
        {
            chronovar.AirMove();
        }

        HandleAttackLogic();
    }


    void HandleAttackLogic()
    {
        if (chronovar.isAttacking) return;

        // Loop 1 keeps the plain breath/dive alternation. Loops 2 and 3 pair
        // breath -> dive behind a violet tell; loop 3 then adds an echo strike.
        if (combo.Awaiting) { combo.Awaiting = false; AfterAttack(); }
        if (combo.IsPending)
        {
            if (!combo.TickTelegraph()) return;
            if (combo.Pending == 1 && !chronovar.isDead) StartAttack(1);
            else FinishChain();
            return;
        }
        if (chronovar.ActiveHazardCount > 0) return;

        attackTimer -= Time.deltaTime;
        if (attackTimer > 0) return;

        int attack = diveNext && NumberOfAttacks >= 2 ? 1 : 0;
        diveNext = attack == 0;
        combo.Chain = 0;
        StartAttack(attack);
        attackTimer = attackCooldown; // Reset  starting attack
    }

    private void StartAttack(int attack)
    {
        combo.Pending = -1;
        combo.Chain++;
        combo.Awaiting = true;
        switch (attack)
        {
            case 0:
                chronovar.StartCoroutine(chronovar.FireBreathRoutine());

                break;
            case 1:
                chronovar.StartCoroutine(chronovar.DiveBombRoutine());
                break;
        }
        lastAttack = attack;
    }

    private int lastAttack;

    private void AfterAttack()
    {
        int loop = chronovar.LoopNumber;
        if (loop >= 2 && lastAttack == 0 && NumberOfAttacks >= 2 && combo.Chain < 2 && !chronovar.isDead)
        {
            diveNext = false; // the dive is consumed by this chain
            combo.Telegraph(chronovar, 1, TellDuration);
            if (combo.IsPending) return;
        }
        FinishChain();
    }

    private void FinishChain()
    {
        combo.EndChain(chronovar, chronovar.LoopNumber >= 3);
        attackTimer = attackCooldown;
    }

    public override void Exit()
    {
        // The incoming phase owns landing; never start work in the outgoing state.
        combo.Reset();
    }

}
