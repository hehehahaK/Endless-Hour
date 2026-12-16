using UnityEngine;

[RequireComponent(typeof(Camera))]
public class camerafollowlv6test : MonoBehaviour
{
    public SpriteRenderer backdrop;
    public BoxCollider2D floor;
    public Vector3 offset = new Vector3(0, 0, -10);
    [Range(0, 1)] public float smoothSpeed = 0.125f;
    public Vector2 Shake { get; set; }

    private Camera view;
    private Collider2D player;
    private SpriteRenderer heroSprite, boss;
    private Collider2D bossBody;
    private Vector3 focus;
    private float requestedZoom;
    private Rect arena;
    private Bounds art;
    private Vector3 originalScale;

    void Start()
    {
        view = GetComponent<Camera>();
        var hero = FindObjectOfType<Atreus6PlayerSuperclassa>();
        var coren = FindObjectOfType<CorenMovement>();
        if (!hero || !coren || !floor || !backdrop)
        {
            enabled = false;
            return;
        }
        player = hero.GetComponent<BoxCollider2D>();
        heroSprite = hero.GetComponent<SpriteRenderer>();
        boss = coren.GetComponent<SpriteRenderer>();
        bossBody = coren.GetComponent<BoxCollider2D>();

        art = backdrop.bounds;
        originalScale = backdrop.transform.localScale;
        Bounds ground = floor.GetComponent<SpriteRenderer>().bounds;
        float left = Mathf.Max(floor.bounds.min.x, ground.min.x, art.min.x) + 0.1f;
        float right = Mathf.Min(floor.bounds.max.x, ground.max.x, art.max.x) - 0.1f;
        arena = Rect.MinMaxRect(left, ground.min.y + 0.1f, right, art.max.y + 1.5f);

        // Keep a margin for sprite overhang beyond the physical body.
        AddWall(left + 0.5f, -1);
        AddWall(right - 0.5f, 1);
        coren.SetArena(left, right, floor.bounds.max.y);
        requestedZoom = view.orthographicSize;
        focus = player.bounds.center;
        Frame(1f);
    }

    private void AddWall(float edge, int direction)
    {
        var wall = new GameObject(direction < 0 ? "Left arena wall" : "Right arena wall");
        wall.transform.position = new Vector3(edge + direction, arena.center.y, 0f);
        wall.AddComponent<BoxCollider2D>().size = new Vector2(2f, arena.height + 20f);
    }

    void LateUpdate()
    {
        if (!player) return;
        if (Time.timeScale > 0f)
            requestedZoom = Mathf.Clamp(requestedZoom - Input.GetAxis("Mouse ScrollWheel"), 3f, 6f);
        Frame(1f - Mathf.Pow(1f - smoothSpeed, Time.deltaTime * 60f));
    }

    private void Frame(float blend)
    {
        Bounds fighters = player.bounds;
        if (heroSprite && heroSprite.enabled) fighters.Encapsulate(heroSprite.bounds);
        if (boss && boss.gameObject.activeInHierarchy)
        {
            fighters.Encapsulate(boss.bounds);
            if (bossBody.enabled) fighters.Encapsulate(bossBody.bounds);
        }
        fighters.Expand(new Vector3(1f, 1f, 0f));
        float aspect = Mathf.Max(view.aspect, 0.01f);
        float required = Mathf.Max(fighters.extents.y, fighters.extents.x / aspect);
        // Zoom out immediately when necessary, ease back to the user's zoom.
        float halfY = Mathf.Max(required, Mathf.Lerp(view.orthographicSize, requestedZoom, blend));
        float halfX = halfY * aspect;
        view.orthographicSize = halfY;
        // Project the smoothed center into the range that keeps both bodies visible.
        focus = Vector3.Lerp(focus, fighters.center, blend);
        focus.x = Mathf.Clamp(focus.x, fighters.max.x - halfX, fighters.min.x + halfX);
        focus.y = Mathf.Clamp(focus.y, fighters.max.y - halfY, fighters.min.y + halfY);
        float x = Fit(focus.x + Shake.x, halfX, arena.xMin, arena.xMax);
        float y = halfY * 2f >= arena.height ? arena.yMin + halfY :
            Fit(focus.y + Shake.y, halfY, arena.yMin, arena.yMax);
        transform.position = new Vector3(x, y, offset.z);

        // At extreme aspect ratios the fighters can require more space than
        // the painted area. Extend the backdrop without changing physics.
        float sx = (Mathf.Abs(x - art.center.x) + halfX + 0.05f) / art.extents.x;
        float sy = (Mathf.Abs(y - art.center.y) + halfY + 0.05f) / art.extents.y;
        float baseY = (art.center.y - arena.yMin + 0.05f) / art.extents.y;
        backdrop.transform.localScale = Vector3.Scale(originalScale,
            new Vector3(Mathf.Max(1f, sx), Mathf.Max(baseY, sy), 1f));
        backdrop.transform.position += art.center - backdrop.bounds.center;
    }

    private static float Fit(float center, float half, float low, float high)
    {
        if (half * 2f >= high - low) return (low + high) * 0.5f;
        return Mathf.Clamp(center, low + half, high - half);
    }
}
