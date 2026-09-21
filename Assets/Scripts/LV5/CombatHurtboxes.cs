using UnityEngine;

// Only the authored body collider receives damage. Weapon and hazard sensors
// are deliberately excluded even when their parent is a combatant.
public static class CombatHurtboxes
{
    public static PlayerSuperclass Player(Collider2D hit)
    {
        if (hit == null || hit.isTrigger) return null;
        PlayerSuperclass player = hit.GetComponentInParent<PlayerSuperclass>();
        return player != null && hit == player.GetComponent<Collider2D>() ? player : null;
    }

    public static bool IsBody(Collider2D hit, Component combatant)
    {
        return hit != null && !hit.isTrigger && combatant != null &&
            hit == combatant.GetComponent<Collider2D>();
    }
}
