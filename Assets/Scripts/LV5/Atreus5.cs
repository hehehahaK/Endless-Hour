using System.Collections;
using UnityEngine;

public class Atreus5 : PlayerSuperclass
{
    private CameraZoom arena;
    private CharacterVisuals visuals;
    private bool PoseGrounded => grounded && !(Time.time - jumpedAt < TakeoffLockout && rb.velocity.y > .01f);
    public float level5Recovery = 0.35f;
    public float level5AttackInterval = 0.65f;
    [Tooltip("Real seconds an early attack press waits for the interval to end. Hit stop does not count.")]
    public float attackBufferTime = 0.15f;
    public float level5JumpVelocity = 8f;
    public float damageHitStopDuration = 0.10f;
    public float damageShakeAmount = 0.16f;

    [Header("Movement (units/s^2)")]
    public float groundAcceleration = 90f;
    public float groundBraking = 110f;
    public float turnAcceleration = 180f;
    public float airAcceleration = 55f;
    [Tooltip("Drag without input, or above run speed, while airborne. Low keeps momentum.")]
    public float airBraking = 12f;

    [Header("Jump")]
    public float coyoteTime = 0.1f;
    public float jumpBufferTime = 0.12f;
    [Tooltip("Upward speed kept when the jump key is released early.")]
    public float jumpCutMultiplier = 0.5f;

    [Header("Perfect dodge")]
    public KeyCode DodgeKey = KeyCode.F;
    public float dodgeSpeed = 13f;
    public float dodgeDuration = 0.2f;
    public float dodgeInvulnerability = 0.24f;
    public float dodgeCooldown = 0.45f;
    public float perfectSlowScale = 0.3f;
    [Tooltip("Real seconds; paused time (hit stop, inventory) does not count.")]
    public float perfectSlowDuration = 0.6f;
    public float empoweredMultiplier = 2.5f;

    [Header("Shift: tap to dodge, hold to sprint")]
    [Tooltip("Real seconds of unpaused time. Releasing Shift sooner dodges; holding longer sprints.")]
    public float shiftTapWindow = 0.18f;

    // Gameplay dimensions in world units, independent of the cloak and sword.
    private const float BodyWidth = 2.546f;
    private const float BodyHeight = 3.85f;
    // Stops the still-overlapping ground check from re-arming a jump right after takeoff.
    private const float TakeoffLockout = 0.1f;

    // Swing clip seconds (not normalized time) during which the blade is live.
    private const float GroundStrikeStart = 0.126f, GroundStrikeEnd = 0.216f;
    private const float AirStrikeStart = 0.14f, AirStrikeEnd = 0.242f;

    private Vector3 authoredScale;
    private bool attackWindowOpened, swingGrounded;
    private float nextAttackTime, strikeFixedTime;
    private float attackBuffer; // real seconds left on the one pending press, 0 when there is none
    private Coroutine swingReset, swingWindow;
    private PastSwing recordedSwing;
    private float lastGroundedAt = float.NegativeInfinity, jumpPressedAt = float.NegativeInfinity, jumpedAt = float.NegativeInfinity;
    private bool jumpCuttable;
    private float dodgeEnd = -1f, invulnerableUntil = -1f, nextDodgeTime, dodgeDirection = 1f;
    private bool dodgeRewarded, empowered, swingEmpowered;
    private float slowRemaining, scaleBeforeSlow = 1f, fixedBeforeSlow;

    // Optional art: without it the dodge keeps the live animation and the default sprite material.
    private static Material rimMaterial;
    private Sprite dodgeArt, liveSprite;
    private bool shiftWasHeld, shiftDodgeArmed, shiftLocked, sprinting, shiftPreservedThroughHitStop;
    private float shiftHeldFor;
    private int shiftFrame = -1, hitStopFrame = -1;

    public bool IsSprinting => sprinting;

    public bool CanAttack { get { return isActiveAndEnabled && Time.timeScale > 0f && !isAttacking && Time.time >= nextAttackTime; } }
    public bool IsDodging => Time.time < dodgeEnd;
    public bool IsDodgeInvulnerable => Time.time < invulnerableUntil;
    public bool Empowered => empowered;
    // True for the whole swing that consumed the empowerment.
    public bool StrikeEmpowered => isAttacking && swingEmpowered;
    public int StrikeDamage => StrikeEmpowered ? Mathf.CeilToInt(AttackDamage * empoweredMultiplier) : AttackDamage;
    // The animator's frame even while the dodge art covers it; echoes record and replay this.
    public Sprite PoseSprite => sr == null ? null : IsDodgeArt(sr.sprite) ? liveSprite : sr.sprite;


    public override void Start()
    {
        keepBetweenScenes = false;
        jumpHeight = level5JumpVelocity;
        attackDuration = level5Recovery;
        base.Start();
        visuals = GetComponent<CharacterVisuals>();
        authoredScale = transform.localScale;
        ConfigureBodyCollider();
        if (sr != null)
        {
            restingTint = baseColor = sr.color;
            liveSprite = sr.sprite;
            dodgeArt = Resources.Load<Sprite>("Level5Art/Atreus-dodge");
            if (rimMaterial == null)
            {
                Shader rim = Resources.Load<Shader>("Level5Shaders/AtreusRim");
                if (rim != null && rim.isSupported) rimMaterial = new Material(rim) { name = "Atreus Rim (LV5)" };
            }
            // Per-renderer deformation stays on the player. Echoes and trails keep their own materials.
            if (rimMaterial != null) sr.sharedMaterial = rimMaterial;
        }
        var camera = Camera.main;
        if (camera != null) arena = camera.GetComponent<CameraZoom>();
        Chronovar boss = FindObjectOfType<Chronovar>();
        LoopMemory.Begin(boss != null && boss.gameObject.scene == gameObject.scene ? boss.LoopNumber : 0);
    }

    public override void TakeDamage(int damage)
    {
        // Dodge i-frames swallow the hit. The first hit per dodge that would
        // have landed (not already covered by damage immunity) is a perfect dodge.
        if (damage > 0 && IsDodgeInvulnerable)
        {
            if (!isImmune) RewardDodge();
            return;
        }
        float healthBefore = health;
        base.TakeDamage(damage);
        // Ignored hits leave health unchanged. A lethal hit already respawned
        // the player, so it must not freeze a newly reset encounter.
        if (health < healthBefore)
        {
            if (visuals && health > 0f) visuals.Hit();
            HitStop6.Execute(damageHitStopDuration, damageShakeAmount);
        }
    }

    private void RewardDodge()
    {
        if (dodgeRewarded) return;
        dodgeRewarded = true;
        empowered = true;
        LevelFiveRun.Counter();
        BeginSlow();
    }

    // The base flicker toggles sr.enabled, which hides the player (and their feet
    // and targeted hazards) every other interval. Pulse a warm translucent tint
    // instead; the sprite stays rendered for the whole immunity window.
    private static readonly Color damageTint = new Color(1f, 0.78f, 0.72f, 0.93f);
    private static readonly Color empowerTint = new Color(1f, 0.86f, 0.42f, 1f);
    private static readonly Color dodgeTint = new Color(0.6f, 0.92f, 1f, 0.55f);
    private Color baseColor = Color.white;
    private bool tintOn;
    private Color restingTint;

    private Color CurrentTint
    {
        get
        {
            if (IsDodgeInvulnerable) return dodgeTint;
            if (empowered || StrikeEmpowered) return empowerTint;
            return baseColor;
        }
    }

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
        sr.color = tintOn ? damageTint : restingTint;
    }

    private void RestoreVisual()
    {
        tintOn = false;
        flickerTime = 0f;
        restingTint = CurrentTint;
        if (sr == null) return;
        sr.enabled = true;
        sr.color = restingTint;
    }

    // Recolours only on dodge/empower transitions so other effects keep the sprite otherwise.
    private void UpdateTint()
    {
        Color tint = CurrentTint;
        if (tint == restingTint) return;
        restingTint = tint;
        if (!isImmune && sr != null) sr.color = restingTint;
    }

    protected override void HandleImmunity()
    {
        bool wasImmune = isImmune;
        base.HandleImmunity();
        if (wasImmune && !isImmune) RestoreVisual();
    }

    public override void Update()
    {
        if (Time.timeScale <= 0f)
        {
            // A jump or attack pressed during a hit stop still counts once time resumes.
            if (!IsHitStopPause()) jumpPressedAt = float.NegativeInfinity;
            else if (Input.GetKeyDown(Spacebar)) jumpPressedAt = Time.time;
            PauseAttack(AttackPressed());
            PauseShift();
            return;
        }
        TickSlow();
        if (arena != null && arena.IsLevelFiveArena && transform.position.y < arena.ArenaBounds.min.y)
        {
            // Recover even if a knockback, teleport or dodge crossed the floor during immunity.
            isImmune = false;
            invulnerableUntil = dodgeEnd = -1f;
            TakeDamage(Mathf.CeilToInt(maxHealth));
            return;
        }
        base.Update();
        UpdateTint();
    }

    // ---- Attack ----

    public override void Attack()
    {
        if (!CanAttack) return;
        isAttacking = true;
        attackBuffer = 0f;
        swingEmpowered = empowered;
        empowered = false;
        nextAttackTime = Time.time + level5AttackInterval;
        attackWindowOpened = false;
        swingGrounded = PoseGrounded;
        if (anim != null && anim.runtimeAnimatorController != null)
        {
            anim.SetBool("Grounded", swingGrounded);
            anim.SetBool("isAttacking", true);
        }
        recordedSwing = LoopMemory.Record(transform.position, transform.localScale.x, !swingGrounded, PoseSprite);
        swingWindow = StartCoroutine(EnsureAttackWindow());
        swingReset = StartCoroutine(ResetAttack());
    }

    // Also the target of the clips' animation events.
    public override void OnAttackConnect()
    {
        if (isAttacking && !attackWindowOpened && IsStrikeFrame()) OpenStrike();
    }

    private void OpenStrike()
    {
        attackWindowOpened = true;
        strikeFixedTime = Time.fixedTime;
        base.OnAttackConnect();
        base.PlaySlashVFX();
        // The strike pose is what later loops' past selves swing with.
        if (recordedSwing != null && sr != null) recordedSwing.Strike = PoseSprite;
        recordedSwing = null;
    }

    // Legacy animation events must not create a second VFX lifetime.
    public override void PlaySlashVFX()
    {
    }

    public override IEnumerator ResetAttack()
    {
        yield return base.ResetAttack();
        swingReset = null;
        if (anim != null && anim.runtimeAnimatorController != null)
        {
            anim.SetBool("isAttacking", false);
            anim.SetBool("Grounded", grounded);
        }
    }

    private bool TryGetSwingTime(out float time, out float start, out float end)
    {
        time = start = end = 0f;
        if (anim == null) return false;
        AnimatorClipInfo[] clips = anim.GetCurrentAnimatorClipInfo(0);
        if (clips.Length == 0 || clips[0].clip == null) return false;
        AnimationClip clip = clips[0].clip;
        if (clip.name == "AtreusAttacks16")
        {
            start = GroundStrikeStart;
            end = GroundStrikeEnd;
        }
        else if (clip.name == "Atreusairattack6")
        {
            start = AirStrikeStart;
            end = AirStrikeEnd;
        }
        else return false;
        time = anim.GetCurrentAnimatorStateInfo(0).normalizedTime * clip.length;
        return true;
    }

    private bool IsStrikeFrame() =>
        TryGetSwingTime(out float time, out float start, out float end) && time >= start && time < end;

    private IEnumerator EnsureAttackWindow()
    {
        // Unset until the windup is seen, so a leftover attack state cannot count as a hit.
        float previous = float.MaxValue;
        while (isAttacking)
        {
            bool swinging = TryGetSwingTime(out float time, out float start, out float end);
            bool live = swinging && time >= start && time < end;
            if (!attackWindowOpened)
            {
                // A long frame may step over the whole window; the swing must still hit.
                if (live || (swinging && previous < start && time >= end)) OpenStrike();
            }
            // Stay live for at least one physics step so the trigger can be reported.
            else if (!live && Time.fixedTime > strikeFixedTime) CloseStrike();
            if (swinging) previous = time;
            yield return null;
        }
    }

    private void CloseStrike()
    {
        if (attackHitbox != null) attackHitbox.DisableDamage();
        if (slashVFX != null) slashVFX.SetActive(false);
    }

    // Dodge cancels a swing at any point; the attack interval still applies.
    private void CancelSwing()
    {
        if (swingReset != null) StopCoroutine(swingReset);
        if (swingWindow != null) StopCoroutine(swingWindow);
        swingReset = swingWindow = null;
        recordedSwing = null;
        isAttacking = false;
        swingEmpowered = false;
        attackWindowOpened = false;
        CloseStrike();
        if (anim != null && anim.runtimeAnimatorController != null)
        {
            anim.SetBool("isAttacking", false);
            anim.SetBool("Grounded", grounded);
        }
    }

    public override void CancelCombat()
    {
        base.CancelCombat();
        HitStop6.CancelFor(gameObject);
        swingReset = swingWindow = null;
        recordedSwing = null;
        nextDodgeTime = 0f;
        invulnerableUntil = dodgeEnd = -1f;
        empowered = swingEmpowered = false;
        ForgetJump();
        attackBuffer = 0f;
        // Death, respawn, disable and scene locks: a Shift still held must be released first.
        DisarmShift();
        // After CancelFor, so a hit stop holding our slow scale has handed it back.
        EndSlow();
        RestoreVisual();
        RestoreLiveSprite();
        attackWindowOpened = false;
        if (anim != null && anim.runtimeAnimatorController != null)
        {
            anim.SetBool("isAttacking", false);
            anim.SetBool("Grounded", grounded);
        }
        nextAttackTime = Mathf.Max(nextAttackTime, Time.time);
    }

    // ---- Dodge ----

    private void TryDodge()
    {
        if (Time.timeScale <= 0 || Time.time < nextDodgeTime || IsDodging) return;
        if (isAttacking) CancelSwing();
        // An attack pressed before the dodge would otherwise start in the middle of it.
        attackBuffer = 0f;
        float input = GetHorizontalInput();
        // Facing is kept so a backstep still faces the threat for the counter.
        dodgeDirection = input != 0f ? input : Mathf.Sign(transform.localScale.x);
        dodgeEnd = Time.time + dodgeDuration;
        invulnerableUntil = Time.time + dodgeInvulnerability;
        nextDodgeTime = dodgeEnd + dodgeCooldown;
        dodgeRewarded = false;
        // An F dodge during a Shift tap must not add a second dodge on release.
        shiftDodgeArmed = false;
    }

    // Both Shift keys act as one button: pressing the second while the first is held
    // is not a new press. Tap/hold is decided on unpaused real time so perfect-dodge
    // slow motion does not stretch the window, and hit stop or inventory time is skipped
    // (Update returns while timeScale <= 0). resumed = frames were skipped since the
    // last call (pause, disable); locked/blocked presses or releases never trigger a dodge.
    private void UpdateShift(bool held, float realDelta, bool resumed, bool dodgeBlocked)
    {
        if (resumed && held)
        {
            shiftLocked = true;
            shiftDodgeArmed = sprinting = false;
        }
        if (!held)
        {
            if (shiftWasHeld && realDelta > 0f) shiftHeldFor += realDelta;
            bool tapped = shiftWasHeld && shiftDodgeArmed && !shiftLocked && !resumed && !dodgeBlocked &&
                shiftHeldFor <= shiftTapWindow;
            shiftWasHeld = shiftDodgeArmed = shiftLocked = sprinting = false;
            shiftHeldFor = 0f;
            if (tapped) TryDodge();
            return;
        }
        if (!shiftWasHeld)
        {
            shiftWasHeld = true;
            shiftHeldFor = 0f;
            shiftDodgeArmed = !shiftLocked && !dodgeBlocked;
        }
        else if (realDelta > 0f) shiftHeldFor += realDelta;
        if (dodgeBlocked || shiftHeldFor > shiftTapWindow) shiftDodgeArmed = false;
        sprinting = !shiftLocked && shiftHeldFor > shiftTapWindow;
    }

    private void DisarmShift()
    {
        shiftLocked = true;
        shiftDodgeArmed = sprinting = shiftPreservedThroughHitStop = false;
        hitStopFrame = -1;
    }

    private void PauseShift()
    {
        if (sprinting && !shiftLocked && IsHitStopPause())
        {
            shiftDodgeArmed = false;
            shiftPreservedThroughHitStop = true;
            hitStopFrame = Time.frameCount;
            return;
        }
        DisarmShift();
    }

    private bool IsHitStopPause() =>
        !LevelFiveRun.Showing && !IsInventoryPanelOpen() && HitStop6.IsPausing(gameObject.scene);

    // Alt-tab can swallow the key-up; never dodge, swing or keep sprinting from a stale press.
    private void OnApplicationFocus(bool focused)
    {
        if (focused) return;
        DisarmShift();
        attackBuffer = 0f;
    }

    // ---- Movement ----

    private float GetHorizontalInput() => (Input.GetKey(R) ? 1f : 0f) - (Input.GetKey(L) ? 1f : 0f);

    protected override void HandleMovement()
    {
        if (LevelFiveRun.Showing || IsInventoryPanelOpen())
        {
            ForgetJump();
            DisarmShift();
            return;
        }
        if (Input.GetKeyDown(DodgeKey)) TryDodge();
        bool fromHitStop = shiftPreservedThroughHitStop && Time.frameCount == hitStopFrame + 1;
        shiftPreservedThroughHitStop = false;
        hitStopFrame = -1;
        bool resumed = !fromHitStop && Time.frameCount != shiftFrame + 1;
        shiftFrame = Time.frameCount;
        bool shiftHeld = Input.GetKey(RunKey) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        UpdateShift(shiftHeld, Time.unscaledDeltaTime, resumed, IsDodging || Time.time < nextDodgeTime || fromHitStop);
        Move(GetHorizontalInput(), Input.GetKeyDown(Spacebar), Input.GetKey(Spacebar), Time.deltaTime);
    }

    private void Move(float input, bool jumpPressed, bool jumpHeld, float deltaTime)
    {
        if (jumpPressed) jumpPressedAt = Time.time;
        bool footed = grounded && Time.time - jumpedAt >= TakeoffLockout;
        if (footed) lastGroundedAt = Time.time;

        if (IsDodging)
        {
            jumpCuttable = false;
            rb.velocity = new Vector2(dodgeDirection * dodgeSpeed, Mathf.Max(rb.velocity.y, 0f));
            return;
        }

        currentSpeed = sprinting ? moveSpeed * 2f : moveSpeed;
        if (!isAttacking)
        {
            if (Time.time - jumpPressedAt <= jumpBufferTime && (footed || Time.time - lastGroundedAt <= coyoteTime))
            {
                Jump();
                jumpedAt = Time.time;
                if (visuals) visuals.Takeoff();
                jumpPressedAt = lastGroundedAt = float.NegativeInfinity;
                jumpCuttable = true;
            }
            if (input != 0f) SetFacing(input);
        }

        if (jumpCuttable && (!jumpHeld || rb.velocity.y <= 0f))
        {
            if (rb.velocity.y > 0f) rb.velocity = new Vector2(rb.velocity.x, rb.velocity.y * jumpCutMultiplier);
            jumpCuttable = false;
        }

        Steer(input, deltaTime);
    }

    private void Steer(float input, float deltaTime)
    {
        float speed = rb.velocity.x;
        if (isAttacking)
        {
            // Ground swings are planted; air swings carry their momentum.
            if (grounded)
            {
                rb.velocity = new Vector2(0f, rb.velocity.y);
                return;
            }
            if (input == 0f) return;
        }
        float rate;
        if (input == 0f) rate = grounded ? groundBraking : airBraking;
        else if (speed * input < 0f) rate = grounded ? turnAcceleration : airAcceleration;
        else if (Mathf.Abs(speed) > currentSpeed) rate = grounded ? groundBraking : airBraking;
        else rate = grounded ? groundAcceleration : airAcceleration;
        rb.velocity = new Vector2(Mathf.MoveTowards(speed, input * currentSpeed, rate * deltaTime), rb.velocity.y);
    }

    private void ForgetJump()
    {
        lastGroundedAt = jumpPressedAt = float.NegativeInfinity;
        jumpCuttable = false;
    }

    // Flip the whole transform so the child attack hitbox flips with the player.
    protected void SetFacing(float direction)
    {
        float width = Mathf.Abs(authoredScale.x);
        transform.localScale = new Vector3(direction < 0f ? -width : width, authoredScale.y, authoredScale.z);
    }

    // Steering presses the body into walls and the dragon; default friction held it there in mid-air.
    // Ground stops come from groundBraking, so the body needs no friction of its own.
    private static PhysicsMaterial2D slick;

    // Centred on the root so mirroring never shifts the body; the authored feet stay put.
    private void ConfigureBodyCollider()
    {
        BoxCollider2D body = GetComponent<BoxCollider2D>();
        if (body == null || body.isTrigger) return;
        float scaleX = Mathf.Abs(authoredScale.x), scaleY = Mathf.Abs(authoredScale.y);
        if (scaleX <= 0f || scaleY <= 0f) return;
        float bottom = body.offset.y - body.size.y * 0.5f;
        body.size = new Vector2(BodyWidth / scaleX, BodyHeight / scaleY);
        body.offset = new Vector2(0f, bottom + body.size.y * 0.5f);
        if (slick == null) slick = new PhysicsMaterial2D("Atreus (LV5)") { friction = 0f, bounciness = 0f };
        body.sharedMaterial = slick;
        Physics2D.SyncTransforms();
    }

    // The press only: holding the button never repeats the swing.
    private static bool AttackPressed() =>
        Input.GetKeyDown(KeyCode.J) || (Input.GetMouseButtonDown(0) && !IsPointerOverUI());

    protected override void HandleAttackInput()
    {
        if (LevelFiveRun.Showing || IsInventoryPanelOpen()) attackBuffer = 0f;
        else UpdateAttack(AttackPressed(), Time.unscaledDeltaTime);
    }

    // One press is pending at a time and buys one swing: Attack refuses it until the interval
    // ends, then spends it. Real time, so perfect-dodge slow motion cannot keep an old press alive.
    private void UpdateAttack(bool pressed, float realDelta)
    {
        attackBuffer = pressed ? attackBufferTime : Mathf.Max(0f, attackBuffer - realDelta);
        if (pressed || attackBuffer > 0f) Attack();
    }

    // Frozen frames. A hit stop holds the press without aging it; menus and cinematics drop it.
    private void PauseAttack(bool pressed)
    {
        if (!IsHitStopPause()) attackBuffer = 0f;
        else if (pressed) attackBuffer = attackBufferTime;
    }

    protected override void UpdateAnimator()
    {
        base.UpdateAnimator();
        // Keep the Animator's attack-selection Grounded locked for the swing so
        // landing or leaving the ground mid-swing cannot restart into the other clip.
        anim.SetBool("Grounded", isAttacking ? swingGrounded : PoseGrounded);
        // The base reads the raw key; a Shift tap is a dodge, not a run.
        anim.SetBool("IsRunning", !IsDodging && sprinting);
        anim.SetBool("isAttacking", isAttacking);
    }

    // ---- Dodge art ----

    private bool IsDodgeArt(Sprite sprite) => sprite != null && sprite == dodgeArt;

    // Runs after the Animator has written this frame's sprite. A swing started mid-dodge
    // shows its own frames. If the Animator skipped a frame (culled, disabled) the last
    // live frame is put back, so the dodge art never sticks.
    private void LateUpdate()
    {
        if (sr == null) return;
        if (!IsDodgeArt(sr.sprite)) liveSprite = sr.sprite;
        Sprite art = IsDodging && !isAttacking ? dodgeArt : null;
        if (art != null) sr.sprite = art;
        else RestoreLiveSprite();
    }

    private void RestoreLiveSprite()
    {
        if (sr != null && IsDodgeArt(sr.sprite)) sr.sprite = liveSprite;
    }

    // ---- Perfect-dodge slow motion ----
    // Coexists with HitStop6 and the inventory pause: both save and restore the
    // current scale, and the slow only ends while time is running.

    private void BeginSlow()
    {
        if (perfectSlowScale <= 0f || perfectSlowDuration <= 0f || Time.timeScale <= 0f) return;
        if (fixedBeforeSlow <= 0f)
        {
            if (Time.timeScale <= perfectSlowScale) return; // a deeper slow already owns time
            scaleBeforeSlow = Time.timeScale;
            fixedBeforeSlow = Time.fixedDeltaTime;
            Time.timeScale = perfectSlowScale;
            Time.fixedDeltaTime = fixedBeforeSlow * perfectSlowScale / scaleBeforeSlow;
        }
        slowRemaining = perfectSlowDuration;
    }

    private void TickSlow()
    {
        if (fixedBeforeSlow <= 0f) return;
        slowRemaining -= Time.unscaledDeltaTime;
        if (slowRemaining <= 0f) EndSlow();
    }

    private void EndSlow()
    {
        if (fixedBeforeSlow <= 0f) return;
        if (Time.timeScale == 0f)
        {
            var hud = FindObjectOfType<ChronovarBossHealthUI>();
            if (hud) hud.ClearPausedSlow(perfectSlowScale, scaleBeforeSlow);
        }
        if (Mathf.Approximately(Time.timeScale, perfectSlowScale)) Time.timeScale = scaleBeforeSlow;
        Time.fixedDeltaTime = fixedBeforeSlow;
        fixedBeforeSlow = 0f;
        slowRemaining = 0f;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        DisarmShift();
        RestoreLiveSprite();
    }
}
