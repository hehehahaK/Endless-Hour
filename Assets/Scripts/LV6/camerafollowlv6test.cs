using UnityEngine;

public class camerafollowlv6test : MonoBehaviour
{
    public Transform target; // Atreus
    public float smoothSpeed = 0.125f;
    public Vector3 offset = new Vector3(0, 0, -10);

    // World bounds
    public float minX = -0.7f;
    public float maxX = 34.6f;
    public float minY = 0f;
    public float maxY = 15f;

    private Camera view;

    void Start()
    {
        view = GetComponent<Camera>();
        target = FindObjectOfType<Atreus6PlayerSuperclassa>()?.transform;
    }
    void LateUpdate()
    {
        if (target == null || Time.timeScale == 0f) return;
        Vector3 desiredPosition = target.position + offset;
        Vector3 smoothedPosition = Vector3.Lerp(transform.position, desiredPosition, 1f - Mathf.Pow(1f - smoothSpeed, Time.deltaTime * 60f));

        // Clamp camera within bounds
        float halfWidth = view.orthographicSize * view.aspect;
        float left = Mathf.Min(minX, target.position.x + halfWidth - 1.5f);
        float right = Mathf.Max(maxX, target.position.x - halfWidth + 1.5f);
        smoothedPosition.x = Mathf.Clamp(smoothedPosition.x, left, right);
        // Keep the player's feet in frame at the closest zoom.
        float lowerLimit = Mathf.Min(minY, target.position.y + view.orthographicSize - 0.5f);
        smoothedPosition.y = Mathf.Clamp(smoothedPosition.y, lowerLimit, maxY);
        smoothedPosition.z = offset.z;

        transform.position = smoothedPosition;
    }
}
