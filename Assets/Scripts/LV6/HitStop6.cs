using System.Collections;
using UnityEngine;

public class HitStop6 : MonoBehaviour
{
    private Coroutine routine;
    private bool ownsPause;
    private float previousTimeScale;
    private Camera shakeCamera;
    private Vector3 previousCameraPosition;
    private float direction;
    // Most recently enabled or pausing runner, so IsPausing needs no scene search.
    private static HitStop6 current;

    // True only while a hit stop in this scene owns the frozen clock. Callers must
    // still check their own menus, which may also hold timeScale at zero.
    public static bool IsPausing(UnityEngine.SceneManagement.Scene scene) =>
        current != null && current.ownsPause && Time.timeScale == 0f && current.gameObject.scene == scene;

    public static void Execute(float duration, float shakeAmount)
    {
        if (duration <= 0f || !Application.isPlaying) return;
        HitStop6 instance = FindObjectOfType<HitStop6>();
        // A menu pause is never ours to release, even on a fresh scene.
        if (Time.timeScale <= 0f && (instance == null || !instance.ownsPause)) return;
        // Any combat scene can request hitstop without an Inspector-only dependency.
        if (instance == null)
            instance = new GameObject("HitStop6").AddComponent<HitStop6>();
        instance.enabled = true;
        var boss = instance.gameObject.scene.name.StartsWith("LV5") ? FindObjectOfType<Chronovar>() : null;
        instance.direction = boss != null && boss.player != null ? Mathf.Sign(boss.player.position.x - boss.transform.position.x) : 1f;
        instance.StopEffect();
        instance.routine = instance.StartCoroutine(instance.HitStopCoroutine(duration, shakeAmount));
    }

    public static void CancelFor(GameObject actor)
    {
        var instance = FindObjectOfType<HitStop6>();
        if (instance != null && instance.gameObject.scene == actor.scene) instance.StopEffect();
    }

    private IEnumerator HitStopCoroutine(float duration, float shakeAmount)
    {
        previousTimeScale = Time.timeScale;
        current = this;
        ownsPause = true;
        Time.timeScale = 0f;
        shakeCamera = shakeAmount > 0f ? Camera.main : null;
        if (shakeCamera != null) previousCameraPosition = shakeCamera.transform.position;

        // Sword contacts arrive in a physics callback. The previous fixed step
        // elapsed before impact and must not count toward the visible freeze.
        double started = Time.realtimeSinceStartupAsDouble;
        bool levelFive = gameObject.scene.name.StartsWith("LV5");
        float elapsed = 0f;
        while (elapsed < duration && Time.timeScale == 0f)
        {
            if (shakeCamera != null)
            {
                // Level 5 kicks immediately and settles before motion resumes.
                // CameraZoom clamps the resulting view in LateUpdate.
                float t = elapsed / duration;
                Vector2 offset = levelFive
                    ? new Vector2(direction * Mathf.Cos(t * Mathf.PI * 3f), 0.4f * Mathf.Sin(t * Mathf.PI * 4f)) * (1f - t)
                    : Random.insideUnitCircle;
                shakeCamera.transform.position = previousCameraPosition + (Vector3)offset * shakeAmount;
            }
            yield return null;
            elapsed = (float)(Time.realtimeSinceStartupAsDouble - started);
        }
        Restore();
        routine = null;
    }

    private void Restore()
    {
        if (shakeCamera != null) shakeCamera.transform.position = previousCameraPosition;
        shakeCamera = null;
        if (ownsPause && Time.timeScale == 0f) Time.timeScale = previousTimeScale;
        ownsPause = false;
    }

    private void StopEffect()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        Restore();
    }

    // Scene unload or disabling the component must never leave the game frozen.
    private void OnDisable()
    {
        StopEffect();
        if (current == this) current = null;
    }

    private void OnEnable() { current = this; }
}
