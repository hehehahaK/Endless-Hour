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
        Vector2[] outline = { new Vector2(0f, -0.06f), new Vector2(1.4f, -0.6f),
            new Vector2(1.4f, 0.6f), new Vector2(0f, 0.06f) };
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
    }

    // Jaw positions on the 640 x 588 flight cells, measured from top left.
    // Wing tips move independently and cannot serve as mouth landmarks.
    private static readonly Vector2[] Jaw = {
        new Vector2(269,269), new Vector2(269,260), new Vector2(275,238), new Vector2(280,227), new Vector2(284,221),
        new Vector2(286,218), new Vector2(288,219), new Vector2(288,224), new Vector2(286,244), new Vector2(283,255),
        new Vector2(280,264), new Vector2(275,273), new Vector2(271,268), new Vector2(271,260), new Vector2(275,243),
        new Vector2(277,237), new Vector2(281,227), new Vector2(284,220), new Vector2(287,219), new Vector2(288,226),
        new Vector2(287,236), new Vector2(285,249), new Vector2(282,260), new Vector2(277,273), new Vector2(272,273)
    };
    private Sprite alignedSprite;
    private Vector2 localMouth;

    private Vector2 MouthPosition(Sprite sprite)
    {
        string name = sprite.name;
        if (name.StartsWith("ChronovarFlying25_") &&
            int.TryParse(name.Substring(name.LastIndexOf('_') + 1), out int frame) && frame >= 0 && frame < Jaw.Length)
        {
            Vector2 pixel = new Vector2(Jaw[frame].x, 588f - Jaw[frame].y);
            return (pixel - sprite.pivot) / sprite.pixelsPerUnit;
        }

        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        foreach (Vector2 vertex in sprite.vertices)
        { min = Vector2.Min(min, vertex); max = Vector2.Max(max, vertex); }
        return new Vector2(Mathf.Lerp(min.x, max.x, mouthAnchor.x), Mathf.Lerp(min.y, max.y, mouthAnchor.y));
    }

    private void AlignMouth()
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
        flameRenderer.sortingOrder = sr.sortingOrder + 1;
    }

    private void LateUpdate()
    {
        if (breathCollider != null && breathCollider.enabled) AlignMouth();
    }

    public void ActivateBreath()
    {
        DeactivateBreath();
        if (breathCollider == null) return;
        hitPlayers.Clear();
        AlignMouth();
        if (player != null)
        {
            Collider2D targetBody = player.GetComponent<Collider2D>();
            Vector3 target = targetBody != null ? targetBody.bounds.center : player.position;
            Vector2 dir = (target - transform.position).normalized;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }
        StartCoroutine(ExtendBreath());
    }

    public void DeactivateBreath()
    {
        StopAllCoroutines();
        if (breathCollider != null) breathCollider.enabled = false;
        if (flameRenderer != null) flameRenderer.enabled = false;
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
            transform.localScale = new Vector3(Mathf.Abs(extent), initialScale.y, initialScale.z);
            yield return null;
        }
        // The boss attack routine owns the end of this damage window.
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (breathCollider == null || !breathCollider.enabled) return;
        PlayerSuperclass target = CombatHurtboxes.Player(other);
        if (target != null && hitPlayers.Add(target)) target.TakeDamage(damage);
    }

    private void OnDisable() { DeactivateBreath(); }
    private void OnDestroy()
    {
        if (flameMesh != null) Destroy(flameMesh);
        if (flameMaterial != null) Destroy(flameMaterial);
    }
}
