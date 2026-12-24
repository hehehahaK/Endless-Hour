using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(100)]
public class ChronovarFireBreath : MonoBehaviour
{
    [SerializeField] private Shader flameShader;
    public int damage = 10;
    public PolygonCollider2D breathCollider;
    public float extendDuration = 0.5f;
    public float maxScaleX = 5f;
    public Transform player;
    [Tooltip("Mouth position within the painted bounds of the left-facing flight sprite.")]
    public Vector2 mouthAnchor = new Vector2(0.33f, 0.5f);

    private Vector3 initialScale;
    private Mesh flameMesh;
    private Material flameMaterial;
    private MeshRenderer flameRenderer;
    private Chronovar owner;
    private readonly HashSet<PlayerSuperclass> hitPlayers = new HashSet<PlayerSuperclass>();

    private void Awake()
    {
        if (breathCollider == null) breathCollider = GetComponent<PolygonCollider2D>();
        initialScale = transform.localScale;
        owner = GetComponentInParent<Chronovar>();
        BuildFlame();
        DeactivateBreath();
    }

    private void BuildFlame()
    {
        if (breathCollider == null) return;
        Vector2[] outline = { new Vector2(0f, -0.06f), new Vector2(TipLocalX, -0.6f),
            new Vector2(TipLocalX, 0.6f), new Vector2(0f, 0.06f) };
        breathCollider.pathCount = 1;
        breathCollider.SetPath(0, outline);
        breathCollider.offset = Vector2.zero;
        breathCollider.isTrigger = true;
        GameObject visual = new GameObject("Breath Visual", typeof(MeshFilter), typeof(MeshRenderer));
        visual.transform.SetParent(transform, false);
        flameMesh = new Mesh { name = "Chronovar breath damage silhouette" };
        var vertices = new Vector3[4];
        for (int i = 0; i < 4; i++) vertices[i] = outline[i];
        flameMesh.vertices = vertices;
        flameMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        flameMesh.colors = new[] { Color.yellow, new Color(1f, 0.15f, 0f, 0.55f),
            new Color(1f, 0.15f, 0f, 0.55f), Color.yellow };
        flameMesh.RecalculateBounds();
        visual.GetComponent<MeshFilter>().sharedMesh = flameMesh;
        flameRenderer = visual.GetComponent<MeshRenderer>();
        flameMaterial = new Material(flameShader != null && flameShader.isSupported ? flameShader : Shader.Find("Sprites/Default"));
        flameRenderer.sharedMaterial = flameMaterial;
        flameRenderer.sortingOrder = 30;
        flameRenderer.enabled = false;

        // Child of the same transform and built from the damage outline, so it cannot drift from the hit area.
        var line = new GameObject("Breath Warning").AddComponent<LineRenderer>();
        line.transform.SetParent(transform, false);
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = outline.Length;
        for (int i = 0; i < outline.Length; i++) line.SetPosition(i, outline[i]);
        line.startWidth = line.endWidth = 0.08f;
        warningMaterial = new Material(Shader.Find("Sprites/Default"));
        line.sharedMaterial = warningMaterial;
        line.startColor = line.endColor = new Color(1f, 0.6f, 0.1f, 0.85f);
        line.enabled = false;
        warning = line;
    }

    private LineRenderer warning;
    private Material warningMaterial;
    private bool aimLocked;
    private Sprite alignedSprite;
    private Vector2 localMouth;

    // Mesh and collider tip sits at this local X per unit of localScale.x.
    private const float TipLocalX = 1.4f;
    // Extent requested by ExtendBreath; localScale.x is this value clipped to ground every LateUpdate.
    private float intendedExtent;
    private ContactFilter2D groundFilter;
    private readonly RaycastHit2D[] groundHits = new RaycastHit2D[1];

    private Vector2 MouthPosition(Sprite sprite)
    {
        // The pivot follows the torso, with the jaw aligned across all 12 poses.
        if (sprite.texture.name == "ChronovarFlight")
            return new Vector2(-141f, 54f) / sprite.pixelsPerUnit;

        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        foreach (Vector2 vertex in sprite.vertices)
        { min = Vector2.Min(min, vertex); max = Vector2.Max(max, vertex); }
        return new Vector2(Mathf.Lerp(min.x, max.x, mouthAnchor.x), Mathf.Lerp(min.y, max.y, mouthAnchor.y));
    }

    internal void AlignMouth()
    {
        if (owner == null || owner.spriteRenderer == null || owner.spriteRenderer.sprite == null) return;
        SpriteRenderer sr = owner.spriteRenderer;
        if (alignedSprite != sr.sprite)
        {
            alignedSprite = sr.sprite;
            localMouth = MouthPosition(alignedSprite);
        }
        Vector3 mouth = localMouth;
        if (sr.flipX) mouth.x = -mouth.x;
        transform.position = sr.transform.TransformPoint(mouth);
        flameRenderer.sortingLayerID = sr.sortingLayerID;
        flameRenderer.sortingOrder = sr.sortingOrder + 2;
        warning.sortingLayerID = sr.sortingLayerID;
        warning.sortingOrder = sr.sortingOrder + 2;
    }

    private void LateUpdate()
    {
        if (breathCollider != null && (breathCollider.enabled || aimLocked))
        {
            AlignMouth();
            ClipToGround();
        }
    }

    // Caps the centerline tip at the first ground hit. The parent scale is nonuniform, so the
    // world tip offset per unit localScale.x is measured through the parent rather than assumed.
    // shortcut: single centerline ray, not the full breath outline; fine for a thin cone, upgrade if the sides clip through floors.
    private void ClipToGround()
    {
        Vector3 worldPerUnit = (transform.parent != null ? transform.parent.TransformVector(transform.localRotation * Vector3.right) : transform.right) * TipLocalX;
        float reach = worldPerUnit.magnitude;
        float scaleX = intendedExtent;
        if (owner != null && reach > 0f && worldPerUnit.y < 0f)
        {
            groundFilter.useTriggers = false;
            groundFilter.SetLayerMask(owner.groundLayer);
            Vector2 dir = worldPerUnit / reach;
            float maxDistance = reach * scaleX;
            if (maxDistance > 0f && Physics2D.Raycast(transform.position, dir, groundFilter, groundHits, maxDistance) > 0)
                scaleX = groundHits[0].distance / reach;
        }
        transform.localScale = new Vector3(scaleX, initialScale.y, initialScale.z);
    }

    // Fixes the direction at windup and shows the full damage outline until the flame starts.
    public void LockAim()
    {
        DeactivateBreath();
        if (breathCollider == null) return;
        AlignMouth();
        if (player != null)
        {
            Collider2D targetBody = player.GetComponent<Collider2D>();
            Vector3 target = targetBody != null ? targetBody.bounds.center : player.position;
            Vector2 dir = (target - transform.position).normalized;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }
        aimLocked = true;
        intendedExtent = Mathf.Abs(maxScaleX);
        warning.enabled = true;
        ClipToGround();
    }

    public void ActivateBreath()
    {
        if (breathCollider == null) return;
        if (!aimLocked) LockAim();
        aimLocked = false;
        warning.enabled = false;
        intendedExtent = 0f;
        transform.localScale = new Vector3(0f, initialScale.y, initialScale.z);
        hitPlayers.Clear();
        StartCoroutine(ExtendBreath());
    }

    public void DeactivateBreath()
    {
        StopAllCoroutines();
        if (breathCollider != null) breathCollider.enabled = false;
        if (flameRenderer != null) flameRenderer.enabled = false;
        if (warning != null) warning.enabled = false;
        aimLocked = false;
        intendedExtent = 0f;
        transform.localScale = new Vector3(0f, initialScale.y, initialScale.z);
    }

    private IEnumerator ExtendBreath()
    {
        breathCollider.enabled = true;
        if (flameRenderer != null) flameRenderer.enabled = true;
        float timer = 0f;
        while (timer < extendDuration)
        {
            timer += Time.deltaTime;
            float extent = Mathf.Lerp(0f, maxScaleX, timer / Mathf.Max(0.01f, extendDuration));
            intendedExtent = Mathf.Abs(extent);
            yield return null;
        }
        // The boss attack routine owns the end of this damage window.
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (breathCollider == null || !breathCollider.enabled) return;
        PlayerSuperclass target = CombatHurtboxes.Player(other);
        if (target != null && hitPlayers.Add(target)) LevelFiveRun.Hit(target, damage, "Another breath. Another pile of ash.");
    }

    private void OnDisable() { DeactivateBreath(); }
    private void OnDestroy()
    {
        if (flameMesh != null) Destroy(flameMesh);
        if (flameMaterial != null) Destroy(flameMaterial);
        if (warningMaterial != null) Destroy(warningMaterial);
    }
}
