using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform Target;
    public float CameraSpeed;
    public float minX, maxX;
    public float minY, maxY;
    private CameraZoom levelFiveBounds;

    private void Awake()
    {
        levelFiveBounds = GetComponent<CameraZoom>();
    }

    void FixedUpdate()
    {
        if (Target == null) return;
        Vector2 focus = Target.position;
        if (levelFiveBounds != null && levelFiveBounds.Arena != null)
            focus = levelFiveBounds.Arena.Focus(focus);
        Vector2 next = Vector2.Lerp(transform.position, focus, Time.fixedDeltaTime * CameraSpeed);
        // CameraZoom clamps the full Level 5 viewport after zoom and camera shake.
        if (levelFiveBounds == null || !levelFiveBounds.IsLevelFiveArena)
            next.x = Mathf.Clamp(next.x, minX, maxX);
        transform.position = new Vector3(next.x, Mathf.Clamp(next.y, minY, maxY), -10f);
    }
}
