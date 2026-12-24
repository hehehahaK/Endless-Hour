using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HannibalScript : NewEnemyController
{
    public override void MeleeAttack()
    {
        isAttacking = true;
        if (anim != null) anim.SetTrigger("Attack");
        StartCoroutine(ResetAttack());
    }

    IEnumerator ResetAttack()
    {
        yield return new WaitForSeconds(0.5f); 
        isAttacking = false;
    }

    public override void OnCollisionStay2D(Collision2D collision)
    {
        base.OnCollisionStay2D(collision);
        if (collision.gameObject.CompareTag("Player") && isAttacking)
        {
            if (playerController != null)
            {
                playerController.TakeDamage(attackDamage);
            }
            isAttacking = false;
        }
    }
    public override void MoveTowardsPlayer(float distance)
    {
        base.MoveTowardsPlayer(distance);
        anim.SetTrigger("Run");

    }
}
