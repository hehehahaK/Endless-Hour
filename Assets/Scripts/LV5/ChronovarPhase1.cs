using UnityEngine;

public class ChronovarPhase1 : ChronovarState
{
    public int NumberOfAttacks = 3;
    private const float AttackCooldown = 1f;
    private float attackTimer;
    private int lastAttack;

    public override void EnterState()
    {
        attackTimer = AttackCooldown;
        lastAttack = -1;
        chronovar.isFlying = false;
        chronovar.rb.gravityScale = 1f;
        chronovar.ReturnToLocomotion();
    }

    public override void UpdateState()
    {
        if (chronovar == null || chronovar.player == null || chronovar.isAttacking) return;

        chronovar.GroundMove();
        float gap = Mathf.Abs(chronovar.player.position.x - chronovar.transform.position.x);
        if (gap > chronovar.shortRange) return;
        attackTimer -= Time.deltaTime;
        if (attackTimer > 0f) return;

        int attack = ChooseAttack(gap);
        if (attack < 0) return;
        attackTimer = AttackCooldown;
        switch (attack)
        {
            case 0: chronovar.StartCoroutine(chronovar.Phase1TailRoutine()); break;
            case 1: chronovar.StartCoroutine(chronovar.Phase1LungeRoutine()); break;
            case 2: chronovar.StartCoroutine(chronovar.Phase1BiteRoutine()); break;
        }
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
