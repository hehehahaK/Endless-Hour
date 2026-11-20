using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChronovarPhase2 : ChronovarState
{

    public int NumberOfAttacks = 2;
    private float attackCooldown = 2.5f;
    private float attackTimer;
    private bool diveNext;

    public override void EnterState()
    {
        diveNext = false;
        chronovar.isFlying = true;
        chronovar.rb.gravityScale = 0f;
        chronovar.anim.SetBool("isFlying", true);
        Debug.Log("Entered Chronovar Phase 2");
        chronovar.anim.Play("chronovflyinh", 0, 0f);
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

        attackTimer -= Time.deltaTime;
        if (attackTimer > 0) return;

        int attack = diveNext && NumberOfAttacks >= 2 ? 1 : 0;
        diveNext = attack == 0;

        switch (attack)
        {
            case 0:
                chronovar.StartCoroutine(chronovar.FireBreathRoutine());

                break;
            case 1:
                chronovar.StartCoroutine(chronovar.DiveBombRoutine());
                break;
        }

        attackTimer = attackCooldown; // Reset  starting attack
    }


    public override void Exit()
    {
        // The incoming phase owns landing; never start work in the outgoing state.
    }

}
