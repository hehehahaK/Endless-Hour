using System.Collections.Generic;
using UnityEngine;

public class attackhitbox6 : MonoBehaviour
{
    public float hitStopDuration = 0.08f;
    public float cameraShakeAmount = 0.06f;
    public float empoweredHitStop = 0.16f;
    public float empoweredShake = 0.22f;
    public float deflectHitStop = 0.04f;

    // Blade tip in the painted LV5 strike frames, in player-local units ahead of the root.
    // shortcut: one value per swing kind, measured at the mid active frame (textures are
    // full-rect and unreadable); re-measure if the attack art changes.
    public float groundReach = 2.046f;
    public float airReach = 1.737f;

    private PlayerSuperclass player;
    private Atreus5 atreus;
    private BoxCollider2D blade;
    private Vector2 authoredOffset, authoredSize;
    private bool canDamage = false;
    // Each target is struck at most once per swing, without one using up the swing for another.
    private bool bossStruck;
    private readonly HashSet<ChronovarPastSelf> struck = new HashSet<ChronovarPastSelf>();

    void Awake()
    {
        player = GetComponentInParent<PlayerSuperclass>();
        atreus = player as Atreus5;
        blade = GetComponent<BoxCollider2D>();
        if (blade == null) return;
        authoredOffset = blade.offset;
        authoredSize = blade.size;
        Shape(false);
    }

    // The sword box in player-local space (facing right). The authored rear edge and height stay.
    public void Reach(bool airborne, out Vector2 center, out Vector2 size)
    {
        float rear = transform.localPosition.x + authoredOffset.x - authoredSize.x * 0.5f;
        float front = airborne ? airReach : groundReach;
        center = new Vector2((rear + front) * 0.5f, transform.localPosition.y + authoredOffset.y);
        size = new Vector2(front - rear, authoredSize.y);
    }

    private void Shape(bool airborne)
    {
        if (atreus == null || blade == null) return;
        Reach(airborne, out Vector2 center, out Vector2 size);
        blade.offset = center - (Vector2)transform.localPosition;
        blade.size = size;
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
        if (!canDamage || player == null || collision == null) return;
        bool empowered = atreus != null && atreus.StrikeEmpowered;

        ChronovarPastSelf pastSelf = collision.isTrigger ? null : collision.GetComponent<ChronovarPastSelf>();
        if (pastSelf != null)
        {
            if (struck.Contains(pastSelf) || !pastSelf.TakeHit(empowered)) return;
            struck.Add(pastSelf);
            Stop(empowered);
            return;
        }

        Chronovar chronovar = collision.GetComponentInParent<Chronovar>();
        if (!bossStruck && chronovar != null && !chronovar.isDead && CombatHurtboxes.IsBody(collision, chronovar))
        {
            bossStruck = true;
            // Outside time during the loop 3 desperation: the blade glances off.
            if (ChronovarHourShatter.Shields(chronovar))
            {
                HitStop6.Execute(deflectHitStop, cameraShakeAmount * 0.5f);
                return;
            }
            int healthBefore = chronovar.currentHealth;
            chronovar.TakeDamage(atreus != null ? atreus.StrikeDamage : player.AttackDamage);
            if (chronovar.currentHealth < healthBefore) Stop(empowered);
        }
    }

    private void Stop(bool empowered)
    {
        if (empowered) HitStop6.Execute(empoweredHitStop, empoweredShake);
        else HitStop6.Execute(hitStopDuration, cameraShakeAmount);
    }

    public void EnableDamage()
    {
        // Atreus locks the Animator's Grounded for the whole swing, matching the clip on screen.
        Animator anim = player != null && player.isAttacking ? player.anim : null;
        Shape(anim != null && anim.runtimeAnimatorController != null && !anim.GetBool("Grounded"));
        bossStruck = false;
        struck.Clear();
        canDamage = true;
    }

    public void DisableDamage()
    {
        canDamage = false;
    }
}
