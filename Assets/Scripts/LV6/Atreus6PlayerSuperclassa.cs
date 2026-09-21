using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// LV6 player. Inherits all shared logic (health, damage, immunity, boosts, VFX) from
// PlayerSuperclass and only customises the LV6-specific behaviour:
//  - flips the whole transform (so the child attack hitbox flips with the player),
//  - click-to-attack with no shield,
//  - drives an "isAttacking" animator bool,
//  - persists across the phase-2 scene load.
public class Atreus6PlayerSuperclassa : PlayerSuperclass
{
    private Vector3 authoredScale;
    private bool attackWindowOpened;
    private float nextAttackTime;
    public float attackCooldown = 0.65f;
    protected virtual float RecoveryDuration { get { return 1f; } }
    protected virtual float AttackInterval { get { return 1f; } }
    protected virtual bool UseFrameDamageWindow { get { return false; } }
    public bool CanAttack { get { return isActiveAndEnabled && Time.timeScale > 0f && !isAttacking && Time.time >= nextAttackTime; } }

    public override void Start()
    {
        keepBetweenScenes = gameObject.scene.name.StartsWith("LV6");
        // The current slash clips last 0.24s on the ground and 0.28s in the air.
        // Level 5 used to inherit LV6's one-second lock, leaving the player frozen
        // long after the visible swing. Keep LV6's authored recovery for now while
        // giving Level 5 a recovery that matches its visible attack.
        attackDuration = RecoveryDuration;
        attackCooldown = AttackInterval;
        base.Start();
        authoredScale = transform.localScale;
        if (keepBetweenScenes) UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    public override void Attack()
    {
        if (CanAttack)
        {
            isAttacking = true;
            nextAttackTime = Time.time + attackCooldown;
            attackWindowOpened = false;
            anim.SetBool("isAttacking", true);
            if (!UseFrameDamageWindow) base.PlaySlashVFX();
            StartCoroutine(EnsureAttackWindow());
            StartCoroutine(ResetAttack());
        }
    }

    public override void OnAttackConnect()
    {
        if (!isAttacking || attackWindowOpened) return;
        if (UseFrameDamageWindow && !IsStrikeFrame()) return;
        attackWindowOpened = true;
        base.OnAttackConnect();
        if (UseFrameDamageWindow) base.PlaySlashVFX();
    }

    // Legacy animation events must not create a second VFX lifetime.
    public override void PlaySlashVFX()
    {
        if (!UseFrameDamageWindow) base.PlaySlashVFX();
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
        if (!UseFrameDamageWindow)
        {
            yield return new WaitForSeconds(0.25f);
            OnAttackConnect();
            yield break;
        }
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
        attackWindowOpened = false;
        if (anim != null && anim.runtimeAnimatorController != null) anim.SetBool("isAttacking", false);
        nextAttackTime = Mathf.Max(nextAttackTime, Time.time);
    }

    private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (!scene.name.StartsWith("LV6")) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    // Flip the whole transform so the child attack hitbox flips with the player.
    protected override void HandleMovement()
    {
        if (UseFrameDamageWindow && isAttacking)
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

    // Click-to-attack, and LV6 has no shield/block.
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
