using UnityEngine;

[RequireComponent(typeof(Atreus5), typeof(SpriteRenderer))]
public sealed class CharacterVisuals : MonoBehaviour
{
    [SerializeField] ParticleSystem footEffects = null;
    [SerializeField, Range(0f, .06f)] float jump = .032f, land = .044f, dash = .025f;
    [SerializeField, Range(0f, 2f)] float leanDegrees = .9f;
    [SerializeField, Range(0f, .012f)] float breathing = .005f;
    [SerializeField, Min(.01f)] float settleSeconds = .14f;
    [SerializeField, Min(.01f)] float flashSeconds = .075f;
    [Tooltip("Half the drawn stance. Keep it between the ground check radius (0.2) and the body box (1.27).")]
    [SerializeField, Range(.2f, 1.2f)] float footHalfWidth = .5f;
    [SerializeField] AnimationCurve settle = new AnimationCurve(
        new Keyframe(0, 1), new Keyframe(.65f, -.12f), new Keyframe(1, 0));

    // A ledge stops the body box up to 1.07 units before the narrower ground check reaches it, .21s at
    // walking speed. Support any later than this is a step onto the ledge, not the end of that fall.
    const float LandingWindow = .25f;

    static readonly int Pose = Shader.PropertyToID("_VisualPose");
    MaterialPropertyBlock block;
    readonly RaycastHit2D[] floor = new RaycastHit2D[1];
    Atreus5 player;
    SpriteRenderer body;
    ParticleSystem dust;
    SpriteRenderer shadow;
    float pulse, started, shear, flashUntil, fallSpeed, fellAt, nextStep;
    bool supported, dodging, spent;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        player = GetComponent<Atreus5>();
        body = GetComponent<SpriteRenderer>();
        // MC mirrors X and has zero Z scale. Keep the world emitter independent.
        dust = Instantiate(footEffects, transform.position, Quaternion.identity);
        shadow = dust.GetComponentInChildren<SpriteRenderer>();
        shadow.sortingLayerID = dust.GetComponent<ParticleSystemRenderer>().sortingLayerID = body.sortingLayerID;
    }

    public void Takeoff()
    {
        if (!isActiveAndEnabled) return;
        Pulse(jump);
        if (supported) dust.Emit(3);
    }

    public void Hit()
    {
        if (isActiveAndEnabled) flashUntil = Time.unscaledTime + flashSeconds;
    }

    // Walk and run share this receiver across all three Reforged scenes.
    public void Footstep()
    {
        if (!isActiveAndEnabled || !supported || !player.rb || !player.grounded ||
            player.IsDodging || player.isAttacking || Time.time < nextStep) return;
        Vector2 v = player.rb.velocity;
        if (Mathf.Abs(v.x) < 2f || v.y > .1f) return;
        dust.Emit(1);
        nextStep = Time.time + .14f;
    }

    void Pulse(float amount)
    {
        pulse = amount;
        started = Time.time;
    }

    void LateUpdate()
    {
        if (!player.rb) return;
        Vector2 velocity = player.rb.velocity;
        bool onGround = FindFloor(velocity.y);
        bool dashing = player.IsDodging && !player.isAttacking;

        UpdateImpacts(onGround, dashing, velocity.y);
        UpdatePose(velocity.x, onGround && !dashing);
        shadow.enabled = onGround;
    }

    bool FindFloor(float verticalSpeed)
    {
        if (!player.grounded || verticalSpeed > .1f) return false;

        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(player.whatIsGround);
        Vector3 feet = transform.position;
        RaycastHit2D highest = default;
        int carried = 0;
        // The ground check also accepts a ledge beside the centre line, where one ray finds nothing.
        for (int side = -1; side <= 1; side++)
        {
            var origin = new Vector2(feet.x + side * footHalfWidth, feet.y + .3f);
            if (Physics2D.Raycast(origin, Vector2.down, filter, floor, .36f) == 0) continue;
            if (carried++ == 0 || floor[0].point.y > highest.point.y) highest = floor[0];
        }
        if (carried == 0) return false;

        // Where the floor ends, dust and shadow stay on it instead of following the body over the drop.
        if (carried < 3)
        {
            Bounds ledge = highest.collider.bounds;
            feet.x = Mathf.Clamp(feet.x, ledge.min.x + footHalfWidth, ledge.max.x - footHalfWidth);
        }
        dust.transform.position = new Vector3(feet.x, highest.point.y + .05f, feet.z);
        return true;
    }

    void UpdateImpacts(bool onGround, bool dashing, float verticalSpeed)
    {
        bool landed = onGround && !supported && fallSpeed < 0f;
        if (dashing && !dodging) Pulse(-dash);
        else if (landed && !player.isAttacking)
        {
            Pulse(-land * Mathf.Clamp01(-fallSpeed / 8f));
            dust.Emit(fallSpeed < -6f ? 5 : 2);
            nextStep = Time.time + .14f; // the same contact must not also puff as a footstep
        }

        // Contact zeroes the velocity before support is reported, so hold the impact speed until then.
        // One fall lands once: support can flicker at a lip while physics still carries the old speed.
        bool falling = verticalSpeed < -2f;
        spent = landed || (spent && falling);
        if (onGround || dashing || verticalSpeed > .1f) fallSpeed = 0f;
        else if (falling && !spent)
        {
            fallSpeed = verticalSpeed;
            fellAt = Time.time;
        }
        else if (Time.time - fellAt > LandingWindow) fallSpeed = 0f;

        supported = onGround;
        dodging = dashing;
    }

    void UpdatePose(float horizontalSpeed, bool canBreathe)
    {
        float t = Mathf.Clamp01((Time.time - started) / settleSeconds);
        float stretch = t < 1 ? pulse * settle.Evaluate(t) : 0;
        if (canBreathe && Mathf.Abs(horizontalSpeed) < .2f)
            stretch += breathing * Mathf.Sin(Time.time * 2f * Mathf.PI / 3.6f);
        float goal = Mathf.Clamp(horizontalSpeed / 10f, -1f, 1f) * Mathf.Tan(leanDegrees * Mathf.Deg2Rad);
        shear = Mathf.Lerp(shear, goal, 1f - Mathf.Exp(-22f * Time.deltaTime));
        if (player.isAttacking) shear = stretch = pulse = 0;
        float flash = Mathf.Clamp01((flashUntil - Time.unscaledTime) / flashSeconds);
        WritePose(new Vector4(stretch, shear * Mathf.Sign(transform.lossyScale.x), flash, 0));
    }

    void WritePose(Vector4 pose)
    {
        body.GetPropertyBlock(block);
        block.SetVector(Pose, pose);
        body.SetPropertyBlock(block);
    }

    void OnDestroy()
    {
        if (dust) Destroy(dust.gameObject);
    }

    void OnDisable()
    {
        if (body) WritePose(Vector4.zero);
        if (shadow) shadow.enabled = false;
        if (dust) dust.Clear();
        supported = dodging = spent = false;
        pulse = shear = flashUntil = nextStep = fallSpeed = 0;
    }
}
