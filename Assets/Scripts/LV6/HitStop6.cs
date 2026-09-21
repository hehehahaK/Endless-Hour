using System.Collections;
using UnityEngine;

public class HitStop6 : MonoBehaviour
{
    private Coroutine routine;
    private bool ownsPause;
    private float previousTimeScale;
    private Camera shakeCamera;
    private Vector3 previousCameraPosition;

    public static void Execute(float duration, float shakeAmount)
    {
        if (duration <= 0f || !Application.isPlaying) return;
        HitStop6 instance = FindObjectOfType<HitStop6>();
        // Any combat scene can request hitstop without an Inspector-only dependency.
        if (instance == null)
            instance = new GameObject("HitStop6").AddComponent<HitStop6>();
        instance.enabled = true;
        instance.StopEffect();
        // Do not take ownership of a pause belonging to a menu or another system.
        if (Time.timeScale <= 0f) return;
        instance.routine = instance.StartCoroutine(instance.HitStopCoroutine(duration, shakeAmount));
    }

    private IEnumerator HitStopCoroutine(float duration, float shakeAmount)
    {
        previousTimeScale = Time.timeScale;
        ownsPause = true;
        Time.timeScale = 0f;
        shakeCamera = Camera.main;
        if (shakeCamera != null) previousCameraPosition = shakeCamera.transform.position;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            if (shakeCamera != null)
            {
                Vector2 offset = Random.insideUnitCircle * Mathf.Max(0f, shakeAmount);
                shakeCamera.transform.position = previousCameraPosition + new Vector3(offset.x, offset.y, 0f);
            }
            yield return null;
        }
        Restore();
        routine = null;
    }

    private void Restore()
    {
        if (shakeCamera != null) shakeCamera.transform.position = previousCameraPosition;
        shakeCamera = null;
        if (ownsPause) Time.timeScale = previousTimeScale;
        ownsPause = false;
    }

    private void StopEffect()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        Restore();
    }

    // Scene unload or disabling the component must never leave the game frozen.
    private void OnDisable() { StopEffect(); }
}
