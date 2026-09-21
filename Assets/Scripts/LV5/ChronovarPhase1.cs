using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChronovarPhase1 : ChronovarState
{
    public int NumberOfAttacks = 3;
    private float attackCooldown = 1f;
    private float attackTimer = 0f;

    public override void EnterState()
    {
        Debug.Log("Entered Chronovar Phase 1");
        // Let the entrance and idle read before the first attack starts.
        attackTimer = attackCooldown;
        chronovar.isFlying = false;
        chronovar.rb.gravityScale = 1f;
        chronovar.ReturnToLocomotion();
    }

    public override void UpdateState()
    {
        if (chronovar == null || chronovar.player == null) return;

        float dist = Vector2.Distance(chronovar.transform.position, chronovar.player.position);

        // Only move if NOT attacking AND beyond stopping distance
        if (chronovar.isAttacking) return;
        if (dist > chronovar.stoppingDistance)
        {
            chronovar.GroundMove();
        }
        else
        {
            chronovar.rb.velocity = new Vector2(0f, chronovar.rb.velocity.y);
        }

        HandleAttackLogic(); // << ADD THIS
    }

    void HandleAttackLogic()
    {
        if (chronovar.isAttacking) return;
        if (Vector2.Distance(chronovar.transform.position, chronovar.player.position) > chronovar.shortRange) return;

        attackTimer -= Time.deltaTime;
        if (attackTimer > 0) return;

        int AttackDecision = Random.Range(0, Mathf.Clamp(NumberOfAttacks, 1, 3));

        switch (AttackDecision)
        {
            case 0:
                chronovar.StartCoroutine(chronovar.Phase1TailRoutine());
                break;
            case 1:
                chronovar.StartCoroutine(chronovar.Phase1LungeRoutine());
                break;
            case 2:
                chronovar.StartCoroutine(chronovar.Phase1BiteRoutine());
                break;
        }

        attackTimer = attackCooldown;
    }


}
