using System.Collections.Generic;
using UnityEngine;

public class SwordHitbox : MonoBehaviour
{
    public PlayerSuperclass player;

    private readonly HashSet<HannibalScript> hitThisSwing = new HashSet<HannibalScript>();
    private int lastAttackSequence = -1;
    private bool wasAttacking = false;

    private void Update()
    {
        if (player != null && !player.isAttacking && wasAttacking)
        {
            wasAttacking = false;
            hitThisSwing.Clear();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryHit(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryHit(other);
    }

    private void TryHit(Collider2D other)
    {
        if (player == null || other == null) return;

        if (!player.isAttacking)
        {
            wasAttacking = false;
            return;
        }

        int seq = player.AttackSequence;
        if (!wasAttacking || seq != lastAttackSequence)
        {
            hitThisSwing.Clear();
            lastAttackSequence = seq;
            wasAttacking = true;
        }

        HannibalScript hannibal = other.GetComponent<HannibalScript>();
        if (hannibal == null)
            hannibal = other.GetComponentInParent<HannibalScript>();

        if (hannibal != null && hitThisSwing.Add(hannibal))
        {
            hannibal.TakeDamage(player.AttackDamage);
        }
    }
}
