using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static ChronovarBossHealthUI;

public class changeScene : MonoBehaviour
{
    public Chronovar chronovar;
    public int sceneIndex; // index  Settings

    private bool hasLoaded = false; // prevent multiple loads

    private void Awake()
    {
        if (chronovar == null)
        {
            Debug.LogError("changeScene requires a Chronovar reference.", this);
            enabled = false;
            return;
        }

        if (sceneIndex < 0 || sceneIndex >= SceneManager.sceneCountInBuildSettings)
        {
            Debug.LogError("changeScene has an invalid build index: " + sceneIndex, this);
            enabled = false;
            return;
        }
        chronovar.Defeated += OnBossDefeated;
    }

    private void OnBossDefeated()
    {
        if (isActiveAndEnabled && !hasLoaded)
        {
            hasLoaded = true;
            StartCoroutine(LoadScene());
        }
    }

    private IEnumerator LoadScene()
    {
        int loop = chronovar.LoopNumber;
        var run = chronovar.run;
        var actor = chronovar.player != null ? chronovar.player.GetComponent<PlayerSuperclass>() : null;
        if (actor != null) actor.enabled = false;
        var visual = chronovar.spriteRenderer;
        Sprite pose = visual != null ? visual.sprite : null;
        if (run) yield return run.Victory(pose);
        if (loop < 3) yield return Interlude(loop, pose);

        AsyncOperation load = run && run.Replay
            ? SceneManager.LoadSceneAsync(LevelFiveRun.FirstScene)
            : SceneManager.LoadSceneAsync(sceneIndex);
        if (InventoryController.Instance != null)
            InventoryController.Instance.SuspendInputDuringLoad(load);
        yield return load;
    }

    // The exit outlives the defeated boss. Capture its last pose before destruction.
    private IEnumerator Interlude(int loop, Sprite pose)
    {
        var stage = new GameObject("Between Hours", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        stage.transform.SetParent(transform, false);
        var canvas = stage.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = stage.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.matchWidthOrHeight = 0.5f;
        var night = CreateImage(stage.transform, "Night", new Color(0.034f, 0.021f, 0.074f));
        night.anchorMin = Vector2.zero;
        night.anchorMax = Vector2.one;
        night.sizeDelta = Vector2.zero;
        Color gold = new Color(1f, 0.78f, 0.44f);
        Color violet = new Color(0.68f, 0.42f, 1f);
        var clock = CreateImage(night, "Broken dial", Color.clear);
        clock.anchoredPosition = new Vector2(0, 80);
        for (int i = 0; i < 60; i++)
        {
            if (i == 17 || i == 42 || (loop == 2 && i % 7 == 0)) continue;
            bool hour = i % 5 == 0;
            var mark = CreateImage(clock, "Tick", hour ? gold : new Color(.36f, .25f, .46f));
            mark.sizeDelta = hour ? new Vector2(6, 29) : new Vector2(3, 10);
            mark.localRotation = Quaternion.Euler(0, 0, i * 6);
            mark.anchoredPosition = mark.localRotation * (Vector3.up * 240);
        }
        var hand = CreateImage(clock, "Second hand", gold);
        hand.pivot = new Vector2(.5f, 0);
        hand.sizeDelta = new Vector2(3, 220);
        hand.anchoredPosition = Vector2.zero;
        var shadow = CreateImage(night, "Stolen moment", violet);
        var dragon = CreateImage(night, "Guardian", Color.white);
        foreach (var layer in new[] { shadow, dragon })
        {
            var image = layer.GetComponent<Image>();
            image.sprite = pose;
            image.preserveAspect = true;
            image.enabled = pose != null;
            layer.sizeDelta = new Vector2(670, 375);
        }
        void Line(string words, int size, float y, Color tint)
        {
            Text label = Caption(night, "Dialogue", null, size, TextAnchor.MiddleCenter, tint);
            label.text = words;
            var rect = label.rectTransform;
            rect.anchorMin = new Vector2(.04f, y);
            rect.anchorMax = new Vector2(.96f, y);
            rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0, 76);
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = size;
            label.resizeTextMinSize = 14;
        }
        Line(loop == 1 ? "I    /    CHRONOVAR" : "II    /    CHRONOVAR", 23, .265f, gold);
        Line(loop == 1 ? "I remember the blade. This time, I strike twice." :
            "You keep handing me your yesterdays.", 38, .202f, Color.white);
        Line(loop == 1 ? "Violet rings warn of a follow-up attack." :
            "Stand in the ghost ring and press Q when it turns gold to reflect the blow.", 26, .126f, violet);
        Line("ESC   /   SKIP", 17, .046f, gold);
        for (float elapsed = 0; elapsed < 4.5f; elapsed += Time.unscaledDeltaTime)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) break;
            float t = Mathf.SmoothStep(0, 1, elapsed / 4.5f);
            hand.localRotation = Quaternion.Euler(0, 0, 720 * t);
            clock.localRotation = Quaternion.Euler(0, 0, -36 * t);
            dragon.anchoredPosition = new Vector2(Mathf.Lerp(105, -55, t), 85);
            shadow.anchoredPosition = dragon.anchoredPosition + Vector2.right * (loop * 58 * Mathf.Sin(t * Mathf.PI));
            dragon.localScale = Vector3.one * (.82f + .23f * t);
            shadow.localScale = dragon.localScale;
            yield return null;
        }
    }

    private void OnDestroy()
    {
        if (chronovar != null) chronovar.Defeated -= OnBossDefeated;
    }
}
