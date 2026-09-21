
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CameraZoom : MonoBehaviour
{
    private Camera Cam;

    public float TargetZoom = 3;
    private float ScrollData;       
    public float ZoomSpeed = 3;
    private float minimumZoom;
    private float maximumZoom;
    private bool hasBackgroundBounds;
    private Bounds backgroundBounds;
    // Keep the source image's thin outer border outside the gameplay view too.
    private const float BackgroundInset = 0.45f;
    void Start()
    {
        Cam = GetComponent<Camera>();
        TargetZoom = Cam.orthographicSize; 
        bool levelFive = gameObject.scene.name.StartsWith("LV5");
        minimumZoom = levelFive ? 6f : 3f;
        maximumZoom = levelFive ? Mathf.Max(9f, TargetZoom) : 6f;
        if (levelFive)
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
        }
    }

    private bool IsArenaBackground(SpriteRenderer background)
    {
        return background.enabled && background.gameObject.scene == gameObject.scene &&
            background.sprite != null && background.name.StartsWith("LV5S");
    }
    void Update()
    {
        ScrollData = Input.GetAxis("Mouse ScrollWheel");
        TargetZoom = TargetZoom - ScrollData;
        float limit = MaximumFittingZoom();
        TargetZoom = Mathf.Clamp(TargetZoom, Mathf.Min(minimumZoom, limit), limit);
        Cam.orthographicSize = Mathf.Lerp(Cam.orthographicSize, TargetZoom, Time.deltaTime * ZoomSpeed);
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
