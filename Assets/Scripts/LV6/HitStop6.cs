using System.Collections;
using UnityEngine;

public class HitStop6 : MonoBehaviour
{
    private bool running;
    private float previousScale;
    private camerafollowlv6test view;

    public static void Execute(float duration, float shakeAmount)
    {
        var effect = FindObjectOfType<HitStop6>();
        if (effect != null && !effect.running && Time.timeScale > 0f)
            effect.StartCoroutine(effect.Shake(duration, shakeAmount));
    }

    private IEnumerator Shake(float duration, float amount)
    {
        running = true;
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        view = Camera.main ? Camera.main.GetComponent<camerafollowlv6test>() : null;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            if (view != null)
                view.Shake = Random.insideUnitCircle * amount;
            yield return null;
        }
        Restore();
    }

    void OnDisable()
    {
        StopAllCoroutines();
        Restore();
    }

    private void Restore()
    {
        if (!running) return;
        if (view != null) view.Shake = Vector2.zero;
        Time.timeScale = previousScale;
        running = false;
    }
}
