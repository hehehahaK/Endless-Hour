using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

// Reflection-free UI inspection in the EndlessHour.Level5.Tests asmdef.
public class OpeningReadabilityRegressionTests
{
    private static readonly Regex Spoiler =
        new Regex(@"ATRIUM|LYRA|LEVEL\s*6|\bV\s*I\b");

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        yield return null;
    }

    [UnityTest]
    public IEnumerator OpeningOverlayKeepsBackdropOpaqueWheneverStageArtIsVisible()
    {
        Sprite heroArt = Resources.Load<Sprite>("Level5Art/Atreus-hero");
        Assert.IsNotNull(heroArt, "Missing Resources/Level5Art/Atreus-hero.");

        yield return SceneManager.LoadSceneAsync("LV5Scene1Final");

        GameObject shot = null;
        float findDeadline = Time.realtimeSinceStartup + 3f;
        while ((shot = GameObject.Find("HourCinema_0")) == null && Time.realtimeSinceStartup < findDeadline)
            yield return null;

        Assert.IsNotNull(shot, "HourCinema_0 did not start.");
        CanvasGroup rootGroup = shot.GetComponent<CanvasGroup>();
        Transform stage = shot.transform.Find("Stage");
        Assert.IsNotNull(rootGroup);
        Assert.IsNotNull(stage, "HourCinema_0 needs a Stage child.");
        CanvasGroup stageGroup = stage.GetComponent<CanvasGroup>();
        Assert.IsNotNull(stageGroup, "Stage needs its own CanvasGroup so art fades without exposing gameplay.");

        Image backdrop = shot.transform.GetChild(0).GetComponent<Image>();
        Assert.IsNotNull(backdrop);
        Assert.IsTrue(stage.GetComponentsInChildren<Image>(true).Any(img => img.sprite == heroArt),
            "Opening must show the painted hero sprite.");
        Assert.IsTrue(stage.GetComponentsInChildren<Text>(true).Any(t => t.text == "[ESC] SKIP"),
            "Opening must show [ESC] SKIP.");

        GameObject bannerObj = GameObject.Find("Inscription");
        Assert.IsNotNull(bannerObj);
        string bannerText = bannerObj.GetComponent<Text>().text;
        Assert.IsFalse(Spoiler.IsMatch(bannerText.ToUpperInvariant()), bannerText);
        Assert.LessOrEqual(bannerText.Split(new[] { '•' }).Length, 3,
            "Opening banner should stay concise (at most 3 items): " + bannerText);

        bool sawArt = false;
        bool sawReveal = false;
        float deadline = Time.realtimeSinceStartup + 5f;
        while (shot != null && Time.realtimeSinceStartup < deadline)
        {
            if (stageGroup.alpha > 0.01f)
            {
                sawArt = true;
                Assert.AreEqual(1f, rootGroup.alpha, 0.001f,
                    "Root CanvasGroup must stay opaque while opening art is visible.");
                Assert.GreaterOrEqual(backdrop.color.a, 0.99f,
                    "Backdrop must stay opaque while opening art is visible.");
            }
            else if (sawArt && backdrop.color.a < 0.99f)
            {
                sawReveal = true;
            }
            yield return null;
        }

        Assert.IsTrue(sawArt, "Opening stage art never became visible.");
        Assert.IsTrue(sawReveal || shot == null, "Opening did not reveal gameplay cleanly.");
        Assert.IsTrue(shot == null, "HourCinema_0 did not finish within the expected window.");
        Assert.AreEqual(1f, Time.timeScale, 0.001f);
    }

    [UnityTest]
    public IEnumerator LoopThreeIntroducesQCounterWithoutFreezingOrSpoilingLevelSix()
    {
        yield return SceneManager.LoadSceneAsync("LV5SceneFight2");
        yield return null;

        Assert.AreEqual(1f, Time.timeScale, 0.001f,
            "Loop 3 Q-counter hint must not freeze combat.");

        GameObject bannerObj = GameObject.Find("Inscription");
        Assert.IsNotNull(bannerObj, "Loop 3 should show the Q-counter banner.");
        Text label = bannerObj.GetComponent<Text>();
        Assert.IsTrue(label.enabled);
        Assert.IsTrue(label.text.Contains("Q"), "Expected Q counter hint, got: " + label.text);
        Assert.IsFalse(Spoiler.IsMatch(label.text.ToUpperInvariant()), label.text);

        yield return new WaitForSecondsRealtime(4.0f);
        if (label != null)
            Assert.IsFalse(label.enabled, "Loop 3 Q-counter banner should auto-hide before cluttering combat.");
    }
}
