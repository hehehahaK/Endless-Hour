using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MonsterScript : NewEnemyController
{


    public override void MeleeAttack()
    {
        isAttacking = true;
        anim.SetTrigger("Attack");
    }
    public override void OnCollisionStay2D(Collision2D collision)
    {
        base.OnCollisionStay2D(collision);
        if (collision.gameObject.CompareTag("Player") && isAttacking)
        {
            playerController.TakeDamage(attackDamage);
        }
        isAttacking = false;
    }
    public override void MoveTowardsPlayer(float distance)
    {
        base.MoveTowardsPlayer(distance);
        anim.SetTrigger("Run");

    }
}
