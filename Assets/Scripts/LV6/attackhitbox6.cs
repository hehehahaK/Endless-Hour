using UnityEngine;

public class attackhitbox6 : MonoBehaviour
{
    public float hitStopDuration = 0.08f;
    public float cameraShakeAmount = 0.06f;

    private PlayerSuperclass player;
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
