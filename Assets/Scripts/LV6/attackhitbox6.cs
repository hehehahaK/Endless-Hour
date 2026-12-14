using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class attackhitbox6 : MonoBehaviour
{
    public float hitStopDuration = 0.08f;
    public float cameraShakeAmount = 0.06f;

    private PlayerSuperclass player; // base type: works for any player (Atreus5 / Atreus6 / ...)
    private bool canDamage = false;

    void Start()
    {
        player = GetComponentInParent<PlayerSuperclass>();
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        DealDamage(collision);
    }

    void OnTriggerStay2D(Collider2D collision)
    {
        DealDamage(collision);
    }

    private void DealDamage(Collider2D collision)
    {
        if (!canDamage || player == null) return;

        // Coren (LV6 boss)
        CorenBoss coren = collision.GetComponentInParent<CorenBoss>();
        if (coren != null && CombatHurtboxes.IsBody(collision, coren))
        {
            coren.TakeDamage(player.AttackDamage);
            HitStop6.Execute(hitStopDuration, cameraShakeAmount);
            canDamage = false;
            return;
        }

        Chronovar chronovar = collision.GetComponentInParent<Chronovar>();
        if (chronovar != null && !chronovar.isDead && CombatHurtboxes.IsBody(collision, chronovar))
        {
            int healthBefore = chronovar.currentHealth;
            chronovar.TakeDamage(player.AttackDamage);
            if (chronovar.currentHealth < healthBefore)
                HitStop6.Execute(hitStopDuration, cameraShakeAmount);
            canDamage = false;
        }
    }

    public void EnableDamage()
    {
        canDamage = true;
    }

    public void DisableDamage()
    {
        canDamage = false;
    }
}
