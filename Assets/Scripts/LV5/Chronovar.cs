using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Chronovar : MonoBehaviour
{

    public LevelFiveRun run;
    // Dragon stats
    private bool hasDealtDamage = false;
    public Font hudFont;
    [SerializeField] private AudioClip rewindClip;
    private AudioSource rewindSource;
    public int LoopNumber { get; private set; }
    public int maxHealth = 100;
    public bool isLanding = false;

    public int currentHealth;
    public float stoppingDistance = 22f;
    public float moveSpeed = 3f;
    public int attackDamage = 10;
    public float shortRange = 30f;
    public float flyHeight = 3f; // desired Y offset above player
    public bool isDead = false;
    public bool isAttacking = false;
    protected PlayerSuperclass playerController;
    public SpriteRenderer spriteRenderer;

    public Animator anim;
    public Rigidbody2D rb;
    public ChronovarStateMachine stateMachine;
    public bool isFlying;
    public Transform player;
    public float hoverDistance = 12f;
    public float hoverTolerance = 2f;
    public GameObject lavaProjectilePrefab;
    public float lavaFallSpeed = 10f; // how fast it falls


    // Phase thresholds
    public float phase2Threshold = 0.6f; // 60% health
    public float phase3Threshold = 0.35f; // 35% health
    public bool isEnraged = false;
    public ChronovarFireBreath fireBreath;
    public Transform fireSpawnPoint;
    public float diveSpeed = 15f;
    public float impactRadius = 8f;
    public int diveBombDamage = 35;
    public LayerMask groundLayer; // bro needs access to layer :SOb:
    public float groundCheckDistance = 5f;
    public bool isGrounded = false;
    [Header("Phase 3")]
    public float lavaWarningDuration = 0.8f;
    public float lavaVolleyWarningDuration = 0.55f;
    public float lavaSpawnHeight = 8f;
    public float lavaImpactRadius = 1.75f;
    public int lavaDamage = 25;
    public float phase3Recovery = 0.65f;
    [Header("Attack hit areas")]
    public Vector2 biteHitboxOffset = new Vector2(4.2f, 0.2f);
    public Vector2 biteHitboxSize = new Vector2(5.5f, 3.5f);
    public Vector2 lungeHitboxOffset = new Vector2(4.5f, 0f);
    public Vector2 lungeHitboxSize = new Vector2(7f, 4f);
    public Vector2 tailHitboxOffset = Vector2.zero;
    public Vector2 tailHitboxSize = new Vector2(14f, 5f);
    public float diveWarningDuration = 0.6f;
    private const float DiveWindup = 0.32f;
    public float lungeStartTime = 0.25f;
    public float lungeEndTime = 0.65f;
    public float flightClearance = 1.5f;
    public Vector2 LastImpactPoint { get; private set; }
    public event System.Action Defeated;
    private Vector3 spawnPosition;
    private bool spawnFacing;
    private bool animationWaitSucceeded;
    [Header("Death feedback")]
    public float deathDuration = 1.5f;
    [SerializeField] private Shader emberShader;
    private Material emberMaterial;
    private float flashRemaining;
    private const float HitDuration = 0.115f;

    private void LateUpdate()
    {
        if (emberMaterial == null || flashRemaining <= 0f) return;
        flashRemaining = Mathf.Max(0f, flashRemaining - Time.unscaledDeltaTime);
        emberMaterial.SetFloat("_Hit", 0.72f * flashRemaining / HitDuration);
    }

    private void OnDestroy()
    {
        if (emberMaterial != null) Destroy(emberMaterial);
    }

    private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
    private readonly List<GameObject> spawnedHazards = new List<GameObject>();
    private Collider2D bodyCollider;
    private CameraZoom arena;
    private Collider2D ignoredPlayer;
    private float fireSpawnLocalX;
    private ChronovarBossHealthUI bossHealthUI;
    void Awake()
    {
        LoopNumber = gameObject.scene.name == "LV5SceneFight2" ? 3 :
            gameObject.scene.name == "LV5SceneFight" ? 2 : 1;
        if (rewindClip != null)
        {
            rewindSource = gameObject.AddComponent<AudioSource>();
            rewindSource.playOnAwake = false;
            rewindSource.clip = rewindClip;
            rewindSource.spatialBlend = 0f;
        }
        spawnPosition = transform.position;
        currentHealth = maxHealth;
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.useFullKinematicContacts = true;
        bodyCollider = GetComponent<Collider2D>();
        rb.gravityScale = 1f;
        anim = GetComponentInChildren<Animator>(true);
        stateMachine = GetComponent<ChronovarStateMachine>();
        if (player == null)
        {
            PlayerSuperclass target = FindObjectOfType<PlayerSuperclass>();
            if (target != null) player = target.transform;
        }
        if (player != null)
            playerController = player.GetComponent<PlayerSuperclass>();
        else
            Debug.LogError("Chronovar: 'player' is not assigned in the Inspector.");
        spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
        if (spriteRenderer != null && emberShader != null && emberShader.isSupported)
        {
            emberMaterial = new Material(emberShader);
            spriteRenderer.sharedMaterial = emberMaterial;
        }
        spawnFacing = spriteRenderer != null && spriteRenderer.flipX;
        // Put Atreus on the dragon's layer, in front of its body and behind the effects (+2).
        SpriteRenderer playerSprite = player != null ? player.GetComponent<SpriteRenderer>() : null;
        if (playerSprite != null && spriteRenderer != null)
        {
            playerSprite.sortingLayerID = spriteRenderer.sortingLayerID;
            playerSprite.sortingOrder = spriteRenderer.sortingOrder + 1;
        }
        bossHealthUI = GetComponent<ChronovarBossHealthUI>();
        if (bossHealthUI == null) bossHealthUI = gameObject.AddComponent<ChronovarBossHealthUI>();
        if (fireBreath == null) fireBreath = GetComponentInChildren<ChronovarFireBreath>(true);
        if (fireBreath != null)
        {
            fireBreath.player = player;
            if (fireSpawnPoint == null) fireSpawnPoint = fireBreath.transform;
        }
        if (fireSpawnPoint != null) fireSpawnLocalX = Mathf.Abs(fireSpawnPoint.localPosition.x);
        gameObject.AddComponent<ChronovarEffects>();
        gameObject.AddComponent<ChronovarSound>();
        if (player != null)
        {
            run = new GameObject("Level Five Run").AddComponent<LevelFiveRun>();
            run.Begin(this);
        }
    }

    private void Start()
    {
        Camera camera = Camera.main;
        if (camera != null) arena = camera.GetComponent<CameraZoom>();
    }

    private void Rewind()
    {
        if (rewindSource != null) rewindSource.Play();
        if (bossHealthUI != null) bossHealthUI.ShowRewind();
    }

    // Raycasts downward against groundLayer; keeps the isGrounded flag meaningful.
    private bool CheckGrounded()
    {
        Vector2 origin = bodyCollider != null
            ? new Vector2(bodyCollider.bounds.center.x, bodyCollider.bounds.min.y + 0.05f)
            : (Vector2)transform.position;
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, Mathf.Min(groundCheckDistance, 0.2f), groundLayer);
        isGrounded = hit.collider != null;
        return isGrounded;
    }

    private void FixedUpdate()
    {
        if (isDead || !rb.simulated) return;
        // Re-enabling solid contact while the bodies overlap ejects the player.
        if (ignoredPlayer != null && !isLanding && !bodyCollider.bounds.Intersects(ignoredPlayer.bounds))
            RestorePlayerContact();
        Vector2 velocity = rb.velocity;
        // Kinematic bodies ignore gravity and collision impulses. Apply gravity
        // ourselves, then sweep the boss body so it stops at the actual floor.
        velocity += Physics2D.gravity * rb.gravityScale * Time.fixedDeltaTime;
        if (velocity.y < 0f)
            velocity.y = -GroundTravel(-velocity.y * Time.fixedDeltaTime) / Time.fixedDeltaTime;
        if (Mathf.Abs(velocity.x) > 0.001f)
            velocity.x = Mathf.Sign(velocity.x) * HorizontalTravel(Mathf.Abs(velocity.x) * Time.fixedDeltaTime,
                Mathf.Sign(velocity.x)) / Time.fixedDeltaTime;
        rb.velocity = velocity;
    }

    private float GroundTravel(float distance)
    {
        if (bodyCollider == null) return distance;
        var filter = new ContactFilter2D();
        filter.SetLayerMask(groundLayer);
        filter.useTriggers = false;
        int count = bodyCollider.Cast(Vector2.down, filter, groundHits, distance + 0.02f);
        for (int i = 0; i < count; i++)
        {
            if (groundHits[i].normal.y > 0.5f)
                distance = Mathf.Min(distance, Mathf.Max(0f, groundHits[i].distance - 0.01f));
        }
        return distance;
    }

    private void MoveWithGroundCheck(Vector2 position)
    {
        float descent = rb.position.y - position.y;
        if (descent > 0f) position.y = rb.position.y - GroundTravel(descent);
        float horizontal = position.x - rb.position.x;
        if (Mathf.Abs(horizontal) > 0.001f)
            position.x = rb.position.x + Mathf.Sign(horizontal) * HorizontalTravel(Mathf.Abs(horizontal), Mathf.Sign(horizontal));
        rb.MovePosition(position);
    }

    private float HorizontalTravel(float distance, float direction)
    {
        if (bodyCollider == null) return distance;
        var filter = new ContactFilter2D();
        filter.SetLayerMask(groundLayer);
        filter.useTriggers = false;
        int count = bodyCollider.Cast(Vector2.right * direction, filter, groundHits, distance + 0.02f);
        for (int i = 0; i < count; i++)
            if (groundHits[i].normal.x * direction < -0.5f)
                distance = Mathf.Min(distance, Mathf.Max(0f, groundHits[i].distance - 0.01f));
        return distance;
    }

    void Update()
    {
        if (isDead || stateMachine == null) return;
        if (currentHealth <= maxHealth * phase3Threshold && stateMachine.phase < 3)
        {
            stateMachine.ChangeState(stateMachine.phase3State);
            stateMachine.phase = 3;
        }
        else if (currentHealth <= maxHealth * phase2Threshold && stateMachine.phase < 2)
        {
            stateMachine.ChangeState(stateMachine.phase2State);
            stateMachine.phase = 2;
        }
        ReturnToLocomotion();
    }

    public void CancelAttacks()
    {
        StopAllCoroutines();
        if (anim != null) anim.speed = 1f;
        if (fireBreath != null) fireBreath.DeactivateBreath();
        DestroySpawnedHazards();
        isAttacking = false;
        isLanding = false;
        hasDealtDamage = false;
        if (rb != null) rb.velocity = Vector2.zero;
        ReturnToLocomotion();
    }

    private void FinishAttack()
    {
        isAttacking = false;
        isLanding = false;
        rb.velocity = Vector2.zero;
        ReturnToLocomotion();
    }

    public void ReturnToLocomotion()
    {
        if (isDead || isAttacking || isLanding || anim == null || !anim.isActiveAndEnabled) return;
        float speed = Mathf.Abs(rb.velocity.x);
        bool walking = !isFlying && speed > 0.05f;
        string state = isFlying ? "chronovflyinh" : walking ? "ChronovarWalk" : "ChronovarIdle";
        anim.SetBool("isFlying", isFlying);
        anim.SetBool("isMoving", walking);
        if (!anim.GetCurrentAnimatorStateInfo(0).IsName(state)) PlayState(state);
        // Keep footsteps in pace with pursuit without racing through poses
        // when closing the initial long gap across the arena.
        anim.speed = walking ? Mathf.Clamp(speed / Mathf.Max(0.01f, moveSpeed), 0.45f, 1.8f) : 1f;
    }

    public void ResetEncounter()
    {
        CancelAttacks();
        isDead = false;
        flashRemaining = 0f;
        if (emberMaterial != null)
        {
            emberMaterial.SetFloat("_Hit", 0f);
            emberMaterial.SetFloat("_Ash", 0f);
        }
        isEnraged = false;
        isFlying = false;
        currentHealth = maxHealth;
        transform.position = spawnPosition;
        rb.position = spawnPosition;
        rb.simulated = true;
        rb.gravityScale = 1f;
        if (bodyCollider != null) bodyCollider.enabled = true;
        if (spriteRenderer != null) { spriteRenderer.color = Color.white; spriteRenderer.flipX = spawnFacing; }
        if (anim != null) { anim.enabled = true; anim.speed = 1f; }
        ChronovarVisualStabilizer visual = GetComponentInChildren<ChronovarVisualStabilizer>(true);
        if (visual != null) { visual.enabled = true; visual.ApplyCurrentSprite(); }
        if (stateMachine != null) stateMachine.ResetToPhaseOne();
        ReturnToLocomotion();
        if (bossHealthUI != null) bossHealthUI.Refresh();
        Physics2D.SyncTransforms();
        RestorePlayerContact();
        if (arena != null) arena.ResetFraming();
        Rewind();
        if (run != null) run.StartCoroutine(run.Lost());
    }

    private void BeginAttack()
    {
        hasDealtDamage = false;
        isAttacking = true;
        if (anim != null) anim.SetBool("isMoving", false);
        rb.velocity = new Vector2(0f, isFlying ? 0f : rb.velocity.y);
    }

    public void FacePlayer()
    {
        if (player == null || spriteRenderer == null) return;
        bool facesRight = player.position.x > transform.position.x;
        spriteRenderer.flipX = facesRight;
        if (fireSpawnPoint != null)
        {
            Vector3 local = fireSpawnPoint.localPosition;
            local.x = facesRight ? fireSpawnLocalX : -fireSpawnLocalX;
            fireSpawnPoint.localPosition = local;
        }
    }

    private void PlayState(string stateName)
    {
        if (anim == null || !anim.isActiveAndEnabled) return;
        anim.speed = 1f;
        anim.Play(stateName, 0, 0f);
        anim.Update(0f);
    }

    private IEnumerator WaitForState(string stateName, float normalizedTime)
    {
        animationWaitSucceeded = false;
        if (anim == null) yield break;
        float timeout = 5f;
        while (timeout > 0f)
        {
            AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(0);
            if (info.IsName(stateName) && info.normalizedTime >= normalizedTime)
            { animationWaitSucceeded = true; yield break; }
            timeout -= Time.deltaTime;
            yield return null;
        }
    }

    public void RegisterHazard(GameObject hazard)
    {
        if (hazard != null && !spawnedHazards.Contains(hazard)) spawnedHazards.Add(hazard);
    }

    public void UnregisterHazard(GameObject hazard)
    {
        spawnedHazards.Remove(hazard);
    }

    public int ActiveHazardCount
    {
        get
        {
            spawnedHazards.RemoveAll(item => item == null);
            return spawnedHazards.Count;
        }
    }

    private void DestroySpawnedHazards()
    {
        for (int i = spawnedHazards.Count - 1; i >= 0; i--)
        {
            var hazard = spawnedHazards[i];
            if (hazard == null) continue;
            // Destroy is deferred. Suppress pending damage in this same frame.
            hazard.SetActive(false);
            Destroy(hazard);
        }
        spawnedHazards.Clear();
    }

    private void RestorePlayerContact()
    {
        if (ignoredPlayer == null) return;
        Physics2D.IgnoreCollision(bodyCollider, ignoredPlayer, false);
        ignoredPlayer = null;
    }

    private void OnDisable()
    {
        CancelAttacks();
        RestorePlayerContact();
    }

    // MOVEMENT  LOGIC
    public IEnumerator FireBreathRoutine()
    {
        if (isDead || isAttacking || player == null || fireBreath == null) yield break;
        BeginAttack();
        FacePlayer();
        PlayState("chronovarFlyAttack");
        fireBreath.LockAim();
        yield return WaitForState("chronovarFlyAttack", 0.18f);
        if (!animationWaitSucceeded) { fireBreath.DeactivateBreath(); FinishAttack(); yield break; }
        fireBreath.ActivateBreath();
        yield return WaitForState("chronovarFlyAttack", 0.78f);
        fireBreath.DeactivateBreath();
        yield return WaitForState("chronovarFlyAttack", 0.96f);
        FinishAttack();
    }


    public float TailReach => tailHitboxOffset.x + tailHitboxSize.x * 0.5f;
    public float BiteReach => biteHitboxOffset.x + biteHitboxSize.x * 0.5f;

    // Wall to boss centre. Leaves a cornered player enough floor to clear a lava volley with one dodge;
    // he is too tall to jump and too wide to dodge past.
    private const float CornerClearance = 10.5f;

    // Floor between the player and the arena wall on the side away from the boss.
    private float RoomBehindPlayer(float dx)
    {
        if (arena == null || !arena.IsLevelFiveArena) return float.PositiveInfinity;
        return dx < 0f ? player.position.x - arena.ArenaBounds.min.x : arena.ArenaBounds.max.x - player.position.x;
    }

    public void GroundMove()
    {
        if (!player || isDead || isAttacking || isLanding) return;
        FacePlayer();
        float dx = player.position.x - transform.position.x;
        float spacing = Mathf.Min(stoppingDistance, 0.85f * Mathf.Min(TailReach, BiteReach));
        float wanted = Mathf.Max(spacing, CornerClearance - RoomBehindPlayer(dx));
        float remaining = Mathf.Max(0f, Mathf.Abs(dx) - wanted);
        // Close long arena gaps promptly, easing back to the authored speed
        // before any melee windup can begin.
        float approach = Mathf.InverseLerp(shortRange, shortRange + 12f, Mathf.Abs(dx));
        float speed = Mathf.Min(moveSpeed * Mathf.SmoothStep(1f, 3.5f, approach), remaining * 4f);
        // Only a cornered player makes him give ground.
        if (wanted > spacing && Mathf.Abs(dx) < wanted)
            speed = -Mathf.Min(moveSpeed, (wanted - Mathf.Abs(dx)) * 4f);
        rb.velocity = new Vector2(Mathf.Sign(dx) * speed, rb.velocity.y);
        ReturnToLocomotion();
    }

    public void AirMove()
    {
        if (!player || isLanding || isAttacking) return;
        Vector2 ground;
        if (!TryGetGroundPoint(transform.position.x, out ground)) { rb.velocity = Vector2.zero; return; }
        float feetOffset = bodyCollider != null ? transform.position.y - bodyCollider.bounds.min.y : 0f;
        float targetY = ground.y + feetOffset + Mathf.Max(flightClearance, flyHeight);
        float dx = player.position.x - transform.position.x;
        float side = Mathf.Abs(dx) > 0.1f ? Mathf.Sign(dx) : (spriteRenderer.flipX ? 1f : -1f);
        float error = Mathf.Abs(dx) - hoverDistance;
        float drift = Mathf.Max(0f, Mathf.Abs(error) - hoverTolerance);
        float vx = side * Mathf.Sign(error) * Mathf.Min(moveSpeed, drift * 2f);
        rb.velocity = new Vector2(vx, Mathf.Clamp((targetY - transform.position.y) * 2f, -moveSpeed, moveSpeed));
        rb.gravityScale = 0f;
        FacePlayer();
        ReturnToLocomotion();
    }

    public IEnumerator LandRoutine()
    {
        if (isDead) yield break;
        BeginAttack();
        isLanding = true;
        isFlying = false;
        anim.SetBool("isFlying", false);
        rb.gravityScale = 1f;
        PlayState("chronoDiveBomb");
        const float descentSpeed = 12f;
        // Near the floor the transition has less than a full windup to land.
        float contactTime = GroundTravel(descentSpeed * DiveWindup) / descentSpeed;
        anim.speed = DiveWindup / Mathf.Max(0.08f, contactTime);
        rb.velocity = Vector2.down * descentSpeed;

        // Wait until ground hit (with a safety timeout so the boss never freezes mid-land)
        float landTimeout = 4f;
        while (!CheckGrounded() && landTimeout > 0f)
        {
            landTimeout -= Time.deltaTime;
            yield return null;
        }

        rb.velocity = Vector2.zero;
        if (isGrounded)
        {
            PlayState("chronoBOMB");
            yield return WaitForState("chronoBOMB", 1f);
        }
        FinishAttack();
    }

    public IEnumerator DiveBombRoutine()
    {
        if (isDead || isAttacking || player == null) yield break;
        Vector2 impactPoint;
        float targetX = player.position.x;
        if (arena != null && arena.IsLevelFiveArena && bodyCollider != null)
        {
            float halfWidth = bodyCollider.bounds.extents.x + 0.03f;
            targetX = Mathf.Clamp(targetX, arena.ArenaBounds.min.x + halfWidth,
                arena.ArenaBounds.max.x - halfWidth);
        }
        if (!TryGetGroundPoint(targetX, out impactPoint)) yield break;
        BeginAttack();
        isLanding = true;
        rb.gravityScale = 0f;
        rb.velocity = Vector2.zero;
        float feetOffset = bodyCollider != null ? transform.position.y - bodyCollider.bounds.min.y : 0f;
        Vector2 landingRoot = impactPoint + Vector2.up * feetOffset;
        var targetBody = player.GetComponent<Collider2D>();
        float clearance = Mathf.Max(2f, flightClearance);
        if (targetBody != null && bodyCollider != null)
        {
            clearance = Mathf.Max(clearance, targetBody.bounds.size.y + 0.5f);
            // Ignore only body contact. Sword, breath and ground queries stay live.
            if (!Physics2D.GetIgnoreCollision(bodyCollider, targetBody))
            {
                ignoredPlayer = targetBody;
                Physics2D.IgnoreCollision(bodyCollider, targetBody, true);
            }
        }
        Vector2 hoverPos = landingRoot + Vector2.up * clearance;
        // Preserve the current wingbeat while lining up over the target.
        if (!anim.GetCurrentAnimatorStateInfo(0).IsName("chronovflyinh"))
            PlayState("chronovflyinh");
        float hoverTimeout = 3f;
        while (Vector2.Distance(rb.position, hoverPos) > 0.1f && hoverTimeout > 0f)
        {
            MoveWithGroundCheck(Vector2.MoveTowards(rb.position, hoverPos, Mathf.Max(moveSpeed, 8f) * Time.fixedDeltaTime));
            hoverTimeout -= Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }
        if (Vector2.Distance(rb.position, hoverPos) > 0.2f) { FinishAttack(); yield break; }
        ChronovarLavaWarning warning = ChronovarLavaWarning.Create(this, impactPoint, impactRadius,
            diveWarningDuration + Vector2.Distance(hoverPos, landingRoot) / Mathf.Max(0.1f, diveSpeed));
        // Fold the wings during the last part of the countdown. The non-looping
        // clip holds its final pose until physical contact triggers recovery.
        float releaseTime = Time.time + diveWarningDuration;
        if (diveWarningDuration > DiveWindup)
            yield return new WaitForSeconds(diveWarningDuration - DiveWindup);
        PlayState("chronoDiveBomb");
        anim.speed = DiveWindup / Mathf.Max(0.01f, releaseTime - Time.time);
        while (Time.time < releaseTime) yield return null;
        anim.speed = 1f;
        float diveTimeout = 3f;
        while (Vector2.Distance(rb.position, landingRoot) > 0.1f && diveTimeout > 0f)
        {
            MoveWithGroundCheck(Vector2.MoveTowards(rb.position, landingRoot, diveSpeed * Time.fixedDeltaTime));
            diveTimeout -= Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }
        if (warning != null) warning.Remove();
        if (Vector2.Distance(rb.position, landingRoot) > 0.2f) { FinishAttack(); yield break; }
        LastImpactPoint = impactPoint;
        PlayState("chronoBOMB");
        Collider2D[] impactHits = Physics2D.OverlapCircleAll(impactPoint, impactRadius);
        foreach (Collider2D h in impactHits)
        {
            PlayerSuperclass ps = CombatHurtboxes.Player(h);
            if (ps != null)
            {
                LevelFiveRun.Hit(ps, diveBombDamage, "You watched my wings. Watch the ground.");
                break;
            }
        }

        yield return WaitForState("chronoBOMB", 1f);
        FinishAttack();
    }



    public IEnumerator Phase3EntryRoutine()
    {
        if (isDead || player == null) yield break;
        BeginAttack();
        isFlying = false;
        rb.gravityScale = 1f;
        anim.SetBool("isFlying", false);
        if (!CheckGrounded()) yield return LandRoutine();
        if (isDead) yield break;
        BeginAttack();
        FacePlayer();
        PlayState("chronovarRoar");
        yield return WaitForState("chronovarRoar", 0.92f);
        FinishAttack();
    }

    public IEnumerator Phase3AttackRoutine(int pattern)
    {
        if (isDead || isAttacking || player == null || lavaProjectilePrefab == null) yield break;
        BeginAttack();
        FacePlayer();
        int drops = pattern == 1 ? 3 : 1;
        float warning = drops > 1 ? lavaVolleyWarningDuration : lavaWarningDuration;
        float flight = lavaSpawnHeight / Mathf.Max(0.1f, lavaFallSpeed);
        // One sustained roar spans the volley and resolves with the last impact.
        PlayState("chronovarRoar");
        anim.speed = anim.GetCurrentAnimatorStateInfo(0).length / Mathf.Max(0.05f, drops * warning + flight);
        for (int i = 0; i < drops && !isDead; i++)
        {
            Vector2 target;
            if (!TryGetGroundPoint(player.position.x, out target)) break;
            ChronovarLavaWarning marker = ChronovarLavaWarning.Create(this, target, lavaImpactRadius, warning + flight);
            yield return new WaitForSeconds(warning);
            if (isDead) yield break;
            SpawnLava(target, marker);
        }
        float resolveTimeout = 3f;
        while (ActiveHazardCount > 0 && resolveTimeout > 0f)
        {
            AnimatorStateInfo pose = anim.GetCurrentAnimatorStateInfo(0);
            if (pose.IsName("chronovarRoar") && pose.normalizedTime >= 1f) PlayState("ChronovarIdle");
            resolveTimeout -= Time.deltaTime;
            yield return null;
        }
        yield return new WaitForSeconds(phase3Recovery);
        FinishAttack();
    }

    public IEnumerator Phase3Attack1Routine()
    {
        yield return Phase3AttackRoutine(0);
    }

    private Vector2 GetGroundPoint(float x)
    {
        Vector2 point;
        return TryGetGroundPoint(x, out point) ? point : new Vector2(x, transform.position.y);
    }

    private bool TryGetGroundPoint(float x, out Vector2 point)
    {
        Collider2D playerBody = player != null ? player.GetComponent<Collider2D>() : null;
        float feetY = playerBody != null ? playerBody.bounds.min.y : transform.position.y;
        // Search below the target's feet; overhead platforms are not dive targets.
        Vector2 origin = new Vector2(x, feetY + 0.25f);
        var filter = new ContactFilter2D();
        filter.SetLayerMask(groundLayer);
        filter.useTriggers = false;
        int count = Physics2D.Raycast(origin, Vector2.down, filter, groundHits, 100f);
        for (int i = 0; i < count; i++)
            if (groundHits[i].normal.y > 0.5f)
            { point = groundHits[i].point + Vector2.up * 0.05f; return true; }
        point = Vector2.zero;
        return false;
    }

    private void SpawnLava(Vector2 target, ChronovarLavaWarning marker)
    {
        GameObject lava = Instantiate(lavaProjectilePrefab, target + Vector2.up * lavaSpawnHeight, Quaternion.Euler(0f, 0f, 90f));
        LAVA projectile = lava.GetComponent<LAVA>();
        if (projectile == null) projectile = lava.AddComponent<LAVA>();
        projectile.Configure(this, target, lavaFallSpeed, lavaDamage, lavaImpactRadius);
        projectile.SetWarning(marker);
    }


    public void TakeDamage(int damage)
    {

        if (isDead || damage <= 0) return;

        currentHealth = Mathf.Max(0, currentHealth - damage);
        flashRemaining = HitDuration;
        if (bossHealthUI != null) bossHealthUI.Refresh();

        if (currentHealth <= 0)
            Die();
    }
    public void Die()
    {
        if (isDead) return;
        isDead = true;
        CancelAttacks();
        RestorePlayerContact();
        if (LoopNumber < 3) Rewind();
        else if (bossHealthUI != null) bossHealthUI.ShowFinale();
        if (stateMachine != null) stateMachine.enabled = false;
        foreach (Collider2D hitbox in GetComponentsInChildren<Collider2D>()) hitbox.enabled = false;
        if (rb != null) rb.simulated = false;
        if (anim != null) anim.enabled = false;
        ChronovarVisualStabilizer stabilizer = GetComponentInChildren<ChronovarVisualStabilizer>();
        if (stabilizer != null) stabilizer.enabled = false;
        StartCoroutine(DeathFeedbackRoutine());
    }

    private IEnumerator DeathFeedbackRoutine()
    {
        Transform visual = spriteRenderer != null ? spriteRenderer.transform : transform;
        Vector3 startScale = visual.localScale;
        float elapsed = 0f;
        while (elapsed < deathDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, deathDuration));
            if (spriteRenderer != null)
            {
                if (emberMaterial != null)
                    emberMaterial.SetFloat("_Ash", Mathf.SmoothStep(0f, 1f, t));
                else
                    spriteRenderer.color = Color.Lerp(Color.white, Color.clear, t);
                visual.localScale = Vector3.Lerp(startScale, startScale * 0.75f, t);
            }
            yield return null;
        }
        Defeated?.Invoke();
        Destroy(gameObject);
    }


    public IEnumerator Phase1TailRoutine()
    {
        if (isDead || isAttacking || player == null) yield break;
        BeginAttack();
        rb.velocity = Vector2.zero;

        FacePlayer();
        PlayState("chronoSweep");
        yield return WaitForState("chronoSweep", 0.55f);
        if (!animationWaitSucceeded) { FinishAttack(); yield break; }
        DealAttackDamage(tailHitboxOffset, tailHitboxSize);
        yield return WaitForState("chronoSweep", 0.95f);
        FinishAttack();
    }

    private float lockedLungeX;

    internal float LungeTravel(float direction, float seconds)
    {
        float remaining = Mathf.Max(0f, (lockedLungeX - rb.position.x) * direction - stoppingDistance * 0.65f);
        return HorizontalTravel(Mathf.Min(remaining, moveSpeed * 2.2f * seconds), direction);
    }

    public IEnumerator Phase1LungeRoutine()
    {
        if (isDead || isAttacking || player == null) yield break;
        BeginAttack();
        FacePlayer();
        lockedLungeX = player.position.x;
        PlayState("chronovarlunge");
        yield return WaitForState("chronovarlunge", lungeStartTime);
        if (!animationWaitSucceeded) { FinishAttack(); yield break; }
        float timeout = 3f;
        while (timeout > 0f && anim.GetCurrentAnimatorStateInfo(0).IsName("chronovarlunge") &&
            anim.GetCurrentAnimatorStateInfo(0).normalizedTime < lungeEndTime)
        {
            float direction = spriteRenderer.flipX ? 1f : -1f;
            float step = LungeTravel(direction, Time.fixedDeltaTime);
            Vector2 center = AttackCenter(lungeHitboxOffset);
            DealDamageInBox(center + Vector2.right * direction * step * 0.5f,
                lungeHitboxSize + Vector2.right * step);
            rb.velocity = new Vector2(direction * step / Time.fixedDeltaTime, rb.velocity.y);
            timeout -= Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }
        rb.velocity = new Vector2(0f, rb.velocity.y);
        yield return WaitForState("chronovarlunge", 0.92f);
        FinishAttack();
    }

    public IEnumerator Phase1BiteRoutine()
    {
        if (isDead || isAttacking || player == null) yield break;
        BeginAttack();
        rb.velocity = new Vector2(0f, rb.velocity.y);
        FacePlayer();
        PlayState("chronobite");
        yield return WaitForState("chronobite", 0.48f);
        if (!animationWaitSucceeded) { FinishAttack(); yield break; }
        DealAttackDamage(biteHitboxOffset, biteHitboxSize);
        yield return WaitForState("chronobite", 0.92f);
        FinishAttack();
    }

    private Vector2 AttackCenter(Vector2 localOffset)
    {
        float direction = spriteRenderer != null && spriteRenderer.flipX ? 1f : -1f;
        return (Vector2)transform.position + new Vector2(localOffset.x * direction, localOffset.y);
    }

    private void DealAttackDamage(Vector2 localOffset, Vector2 size)
    {
        DealDamageInBox(AttackCenter(localOffset), size);
    }

    private void DealDamageInBox(Vector2 center, Vector2 size)
    {
        if (isDead || hasDealtDamage || player == null) return;
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(center, size, 0f))
        {
            PlayerSuperclass target = CombatHurtboxes.Player(hit);
            if (target == null) continue;
            LevelFiveRun.Hit(target, attackDamage, "My reach is longer than your memory.");
            hasDealtDamage = true;
            return;
        }
    }

    private void OnDrawGizmosSelected()
    {
        DrawAttackBox(biteHitboxOffset, biteHitboxSize, new Color(1f, 0.3f, 0.1f, 0.35f));
        DrawAttackBox(lungeHitboxOffset, lungeHitboxSize, new Color(1f, 0.75f, 0.1f, 0.3f));
        DrawAttackBox(tailHitboxOffset, tailHitboxSize, new Color(0.8f, 0.15f, 1f, 0.25f));
    }

    private void DrawAttackBox(Vector2 offset, Vector2 size, Color color)
    {
        Gizmos.color = color;
        Vector2 center = Application.isPlaying ? AttackCenter(offset) : (Vector2)transform.position + offset;
        Gizmos.DrawCube(center, size);
        Gizmos.color = new Color(color.r, color.g, color.b, 0.9f);
        Gizmos.DrawWireCube(center, size);
    }
}
