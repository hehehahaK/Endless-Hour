// Level 5 uses its own sword controller with the shared transform-facing controls.
// The inherited Start only enables player persistence in LV6 scenes.
public class Atreus5 : Atreus6PlayerSuperclassa
{
    private CameraZoom arena;
    public float level5Recovery = 0.35f;
    public float level5AttackInterval = 0.65f;
    public float level5JumpVelocity = 8f;
    public float damageHitStopDuration = 0.10f;
    public float damageShakeAmount = 0.16f;
    protected override float RecoveryDuration { get { return level5Recovery; } }
    protected override float AttackInterval { get { return level5AttackInterval; } }
    protected override bool UseFrameDamageWindow { get { return true; } }

    public override void TakeDamage(int damage)
    {
        float healthBefore = health;
        base.TakeDamage(damage);
        // Ignored hits leave health unchanged. A lethal hit already respawned
        // the player, so it must not freeze a newly reset encounter.
        if (health < healthBefore)
            HitStop6.Execute(damageHitStopDuration, damageShakeAmount);
    }

    public override void CancelCombat()
    {
        base.CancelCombat();
        HitStop6.CancelFor(gameObject);
    }

    public override void Start()
    {
        jumpHeight = level5JumpVelocity;
        base.Start();
        var camera = UnityEngine.Camera.main;
        if (camera != null) arena = camera.GetComponent<CameraZoom>();
    }

    public override void Update()
    {
        if (UnityEngine.Time.timeScale == 0f) return;
        if (arena != null && arena.IsLevelFiveArena && transform.position.y < arena.ArenaBounds.min.y)
        {
            // Recover even if a knockback or teleport crossed the floor during immunity.
            isImmune = false;
            TakeDamage(UnityEngine.Mathf.CeilToInt(maxHealth));
            return;
        }
        base.Update();
    }
}
