
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CameraZoom : MonoBehaviour
{
    private Camera Cam;
    public ChronovarArena Arena { get; private set; }

    public float TargetZoom = 3;
    private float ScrollData;       
    public float ZoomSpeed = 3;
    private float minimumZoom;
    private float maximumZoom;
    private bool hasBackgroundBounds;
    private Bounds backgroundBounds;
    private bool levelFiveArena;
    private const float WallThickness = 0.5f;
    // Keep the source image's thin outer border outside the gameplay view too.
    private const float BackgroundInset = 0.45f;
    void Start()
    {
        Cam = GetComponent<Camera>();
        TargetZoom = defaultZoom = Cam.orthographicSize;
        levelFiveArena = gameObject.scene.name.StartsWith("LV5");
        minimumZoom = levelFiveArena ? 6f : 3f;
        maximumZoom = levelFiveArena ? Mathf.Max(9f, TargetZoom) : 6f;
        if (levelFiveArena)
        {
            SpriteRenderer[] backgrounds = FindObjectsOfType<SpriteRenderer>();
            float arenaRow = float.MaxValue;
            foreach (SpriteRenderer background in backgrounds)
                if (IsArenaBackground(background)) arenaRow = Mathf.Min(arenaRow, background.bounds.center.y);
            foreach (SpriteRenderer background in backgrounds)
            {
                // Upper copies contain a visible horizontal join. The boss fight
                // fits the ground row, so frame that continuous strip of art.
                if (!IsArenaBackground(background) || background.bounds.center.y > arenaRow + 0.5f) continue;
                if (!hasBackgroundBounds) backgroundBounds = background.bounds;
                else backgroundBounds.Encapsulate(background.bounds);
                hasBackgroundBounds = true;
            }
            if (hasBackgroundBounds)
            {
                CreateArenaWalls();
                Chronovar boss = FindObjectOfType<Chronovar>();
                if (boss != null && boss.gameObject.scene == gameObject.scene)
                {
                    Arena = gameObject.AddComponent<ChronovarArena>();
                    Arena.Initialize(boss, Cam, ArenaBounds.center);
                }
            }
        }
    }

    public bool IsLevelFiveArena => levelFiveArena && hasBackgroundBounds;
    public Bounds ArenaBounds { get; private set; }

    private void CreateArenaWalls()
    {
        // Leave room for the character artwork and hit-stop kick at either edge.
        Bounds playable = backgroundBounds;
        playable.Expand(new Vector3(-2f * (BackgroundInset + 0.8f), 0f, 0f));
        ArenaBounds = playable;
        CreateWall("LV5 Arena Left Wall", playable.min.x - WallThickness * 0.5f);
        CreateWall("LV5 Arena Right Wall", playable.max.x + WallThickness * 0.5f);
    }

    private void CreateWall(string name, float x)
    {
        var wall = new GameObject(name);
        wall.layer = LayerMask.NameToLayer("ground");
        wall.transform.position = new Vector3(x, ArenaBounds.center.y, 0f);
        wall.AddComponent<BoxCollider2D>().size = new Vector2(WallThickness, ArenaBounds.size.y * 2f);
    }

    private bool IsArenaBackground(SpriteRenderer background)
    {
        return background.enabled && background.gameObject.scene == gameObject.scene &&
            background.sprite != null && background.name.StartsWith("LV5S");
    }
    private float defaultZoom;

    // Back to automatic boss framing after a retry or a manual recenter.
    public void ResetFraming()
    {
        if (Arena == null) return;
        Arena.ManualZoom = false;
        TargetZoom = defaultZoom;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.C) || Input.GetMouseButtonDown(2)) ResetFraming();
        ScrollData = Input.GetAxis("Mouse ScrollWheel");
        // Take over from the current view once; later notches accumulate on the target.
        if (Arena != null && !Arena.ManualZoom && ScrollData != 0f)
        {
            Arena.ManualZoom = true;
            TargetZoom = Cam.orthographicSize;
        }
        TargetZoom -= ScrollData;
        float limit = MaximumFittingZoom();
        TargetZoom = Mathf.Clamp(TargetZoom, Mathf.Min(minimumZoom, limit), limit);
        float goal = Arena != null ? Mathf.Min(limit, Arena.FrameSize(TargetZoom)) : TargetZoom;
        Cam.orthographicSize = Mathf.Lerp(Cam.orthographicSize, goal, Time.deltaTime * ZoomSpeed);
    }

    private float MaximumFittingZoom()
    {
        if (!hasBackgroundBounds) return maximumZoom;
        return Mathf.Max(0.1f, Mathf.Min(maximumZoom, backgroundBounds.extents.y - BackgroundInset,
            (backgroundBounds.extents.x - BackgroundInset) / Mathf.Max(0.1f, Cam.aspect)));
    }

    private void LateUpdate()
    {
        if (!hasBackgroundBounds || Cam == null || !Cam.orthographic) return;
        // CameraFollow constrains the camera centre; the visible rectangle must
        // also stay inside the background as zoom/aspect change.
        Cam.orthographicSize = Mathf.Min(Cam.orthographicSize, MaximumFittingZoom());
        float halfHeight = Cam.orthographicSize;
        float halfWidth = halfHeight * Cam.aspect;
        Vector3 position = transform.position;
        position.x = Mathf.Clamp(position.x, backgroundBounds.min.x + halfWidth + BackgroundInset,
            backgroundBounds.max.x - halfWidth - BackgroundInset);
        position.y = Mathf.Clamp(position.y, backgroundBounds.min.y + halfHeight + BackgroundInset,
            backgroundBounds.max.y - halfHeight - BackgroundInset);
        transform.position = position;
    }
}
