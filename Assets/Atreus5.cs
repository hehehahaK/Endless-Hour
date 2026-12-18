using System.Collections;
using UnityEngine;

public class Atreus5 : PlayerSuperclass
{
    private CameraZoom arena;
    public float level5Recovery = 0.35f;
    public float level5AttackInterval = 0.65f;
    public float level5JumpVelocity = 8f;
    public float damageHitStopDuration = 0.10f;
    public float damageShakeAmount = 0.16f;
    private Vector3 authoredScale;
    private bool attackWindowOpened;
    private float nextAttackTime;
    public bool CanAttack { get { return isActiveAndEnabled && Time.timeScale > 0f && !isAttacking && Time.time >= nextAttackTime; } }

    public override void Start()
    {
        keepBetweenScenes = false;
        jumpHeight = level5JumpVelocity;
        attackDuration = level5Recovery;
        base.Start();
        authoredScale = transform.localScale;
        if (sr != null) baseColor = sr.color;
        var camera = Camera.main;
        if (camera != null) arena = camera.GetComponent<CameraZoom>();
    }

    public override void TakeDamage(int damage)
    {
        float healthBefore = health;
        base.TakeDamage(damage);
        // Ignored hits leave health unchanged. A lethal hit already respawned
        // the player, so it must not freeze a newly reset encounter.
        if (health < healthBefore)
            HitStop6.Execute(damageHitStopDuration, damageShakeAmount);
    }

    // The base flicker toggles sr.enabled, which hides the player (and their feet
    // and targeted hazards) every other interval. Pulse a warm translucent tint
    // instead; the sprite stays rendered for the whole immunity window.
    private static readonly Color damageTint = new Color(1f, 0.62f, 0.45f, 0.65f);
    private Color baseColor = Color.white;
    private bool tintOn;

    public override void SpriteFlicker()
    {
        if (sr == null) return;
        sr.enabled = true;
        if (flickerTime < flickerDuration)
        {
            flickerTime += Time.deltaTime;
            return;
        }
        flickerTime = 0f;
        tintOn = !tintOn;
        sr.color = tintOn ? damageTint : baseColor;
    }

    private void RestoreVisual()
    {
        tintOn = false;
        flickerTime = 0f;
        if (sr == null) return;
        sr.enabled = true;
        sr.color = baseColor;
    }

    protected override void HandleImmunity()
    {
        bool wasImmune = isImmune;
        base.HandleImmunity();
        if (wasImmune && !isImmune) RestoreVisual();
    }

    public override void Update()
    {
        if (Time.timeScale == 0f) return;
        if (arena != null && arena.IsLevelFiveArena && transform.position.y < arena.ArenaBounds.min.y)
        {
            // Recover even if a knockback or teleport crossed the floor during immunity.
            isImmune = false;
            TakeDamage(Mathf.CeilToInt(maxHealth));
            return;
        }
        base.Update();
    }

    public override void Attack()
    {
        if (CanAttack)
        {
            isAttacking = true;
            nextAttackTime = Time.time + level5AttackInterval;
            attackWindowOpened = false;
            anim.SetBool("isAttacking", true);
            StartCoroutine(EnsureAttackWindow());
            StartCoroutine(ResetAttack());
        }
    }

    public override void OnAttackConnect()
    {
        if (!isAttacking || attackWindowOpened) return;
        if (!IsStrikeFrame()) return;
        attackWindowOpened = true;
        base.OnAttackConnect();
        base.PlaySlashVFX();
    }

    // Legacy animation events must not create a second VFX lifetime.
    public override void PlaySlashVFX()
    {
    }

    private bool IsStrikeFrame()
    {
        if (anim == null) return false;
        AnimatorClipInfo[] clips = anim.GetCurrentAnimatorClipInfo(0);
        if (clips.Length == 0) return false;
        string clip = clips[0].clip.name;
        if (clip != "AtreusAttacks16" && clip != "Atreusairattack6") return false;
        float time = anim.GetCurrentAnimatorStateInfo(0).normalizedTime;
        return time >= 0.5f && time < 0.9f;
    }

    private IEnumerator EnsureAttackWindow()
    {
        while (isAttacking)
        {
            if (IsStrikeFrame()) OnAttackConnect();
            else if (attackWindowOpened)
            {
                if (attackHitbox != null) attackHitbox.DisableDamage();
                if (slashVFX != null) slashVFX.SetActive(false);
            }
            yield return null;
        }
    }

    public override void CancelCombat()
    {
        base.CancelCombat();
        HitStop6.CancelFor(gameObject);
        RestoreVisual();
        attackWindowOpened = false;
        if (anim != null && anim.runtimeAnimatorController != null) anim.SetBool("isAttacking", false);
        nextAttackTime = Mathf.Max(nextAttackTime, Time.time);
    }

    // Flip the whole transform so the child attack hitbox flips with the player.
    protected override void HandleMovement()
    {
        if (isAttacking)
        {
            rb.velocity = new Vector2(0f, rb.velocity.y);
            return;
        }
        if (Input.GetKey(RunKey))
            currentSpeed = moveSpeed * 2f;
        else
            currentSpeed = moveSpeed;

        if (Input.GetKeyDown(Spacebar) && grounded)
            Jump();

        if (!Input.GetKey(L) && !Input.GetKey(R))
            rb.velocity = new Vector2(0, rb.velocity.y);

        if (Input.GetKey(L))
        {
            rb.velocity = new Vector2(-currentSpeed, rb.velocity.y);
            SetFacing(-1f);
        }

        if (Input.GetKey(R))
        {
            rb.velocity = new Vector2(currentSpeed, rb.velocity.y);
            SetFacing(1f);
        }
    }

    protected void SetFacing(float direction)
    {
        float width = Mathf.Abs(authoredScale.x);
        transform.localScale = new Vector3(direction < 0f ? -width : width, authoredScale.y, authoredScale.z);
    }

    protected override void HandleAttackInput()
    {
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;
        if (InventoryController.Instance != null && InventoryController.Instance.inventoryUI != null &&
            InventoryController.Instance.inventoryUI.activeInHierarchy) return;
        if (Input.GetMouseButtonDown(0) && CanAttack)
            Attack();
    }

    protected override void UpdateAnimator()
    {
        base.UpdateAnimator();
        anim.SetBool("isAttacking", isAttacking);
    }
}
