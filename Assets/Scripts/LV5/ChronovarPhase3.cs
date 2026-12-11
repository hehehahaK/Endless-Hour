using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChronovarPhase3 : ChronovarState
{
    public float attackCooldown = 3f;
    private float attackTimer = 0f;
    private int attackIndex;

    public override void EnterState()
    {
        Debug.Log("Entered Chronovar Phase 3");
        chronovar.isFlying = false;
        chronovar.isEnraged = true;
        chronovar.anim.SetBool("isFlying", false);
        chronovar.StartCoroutine(chronovar.Phase3EntryRoutine());
        attackIndex = 0;
        attackTimer = attackCooldown;
    }

    public override void UpdateState()
    {
        // Wait until the current attack finishes, then fire the next on a cooldown.
        if (chronovar.isAttacking) return;

        chronovar.GroundMove();

        attackTimer -= Time.deltaTime;
        if (attackTimer > 0f) return;

        float gap = Mathf.Abs(chronovar.transform.position.x - chronovar.player.position.x);
        if (gap <= chronovar.TailReach && attackIndex % 3 == 2)
            chronovar.StartCoroutine(chronovar.Phase1TailRoutine());
        else
            chronovar.StartCoroutine(chronovar.Phase3AttackRoutine(attackIndex % 2));
        attackIndex++;
        attackTimer = attackCooldown;
    }
}
