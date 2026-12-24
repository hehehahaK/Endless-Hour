using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class FinalCombatRegressionTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private MonoBehaviour boss;
    private Component hero;
    private object fight;

    private static Type Script(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    private static object Get(object target, string name)
    {
        var field = target.GetType().GetField(name, Any);
        return field != null ? field.GetValue(target) : target.GetType().GetProperty(name, Any).GetValue(target);
    }
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Any).SetValue(target, value);
    private static object Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, Any).Invoke(target, args);
    private int Tick(float dt) => (int)Call(hero, "Tick", boss, dt);

    [UnitySetUp]
    public IEnumerator OpenCrownFight()
    {
        yield return SceneManager.LoadSceneAsync("LV6Scene1");
        yield return null;
        boss = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("CorenBoss"));
        // The tests drive the simulation by hand.
        boss.enabled = false;
        Call(boss, "FinishDialogue");
        Call(boss, "Enter", Enum.Parse(Get(boss, "room").GetType(), "Crown"), -7f);
        Call(boss, "FinishDialogue");
        hero = (Component)Get(boss, "hero");
        fight = Get(boss, "fight");
    }

    [UnityTearDown]
    public IEnumerator LeaveLevelSix()
    {
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
    }

    [Test]
    public void PressBufferedThroughHitStopStillDashes()
    {
        Set(hero, "dashBuffer", .1f);
        Set(boss, "stop", .08f);
        Call(boss, "Update");
        Assert.AreEqual(.1f, (float)Get(hero, "dashBuffer"), "Hit stop must not use up the press.");
        Tick(.016f);
        Assert.IsTrue((bool)Get(hero, "Dashing"));
    }

    [Test]
    public void MeleeLandsOnceWhenTheBladeArrives()
    {
        Set(hero, "attackBuffer", .15f);
        Assert.AreEqual(0, Tick(.02f), "No damage on the press frame.");
        int hits = 0, power = 0;
        for (int i = 0; i < 20; i++)
        {
            int result = Tick(.02f);
            if (result > 0) { hits++; power = result; }
        }
        Assert.AreEqual(1, hits);
        Assert.AreEqual(13, power);
    }

    [Test]
    public void ComboFinisherLandsInsideTheShortestRest()
    {
        float elapsed = 0;
        bool finished = false;
        while (!finished && elapsed < .73f)
        {
            Set(hero, "attackBuffer", .15f);
            finished = Tick(1f / 60) == 23;
            elapsed += 1f / 60;
        }
        Assert.IsTrue(finished);
        Assert.Less(elapsed, .73f);
    }

    [Test]
    public void ParryingTheDelayedEchoDamagesAndOpensTheBoss()
    {
        var feet = (Vector2)Get(hero, "pos");
        Set(fight, "echo", feet + Vector2.up);
        Set(fight, "echoTime", .01f);
        Set(hero, "guard", .2f);
        int hp = (int)Get(fight, "hp");
        Call(fight, "Tick", boss, .02f);
        Assert.AreEqual(hp - 18, Get(fight, "hp"));
        var cue = Get(fight, "cue");
        Assert.AreEqual("Rest", Get(cue, "move").ToString());
        Assert.AreEqual(1.56f, (float)Get(cue, "duration"), .001f);
    }

    [Test]
    public void NeedleCannotBeSkippedBetweenSteps()
    {
        Set(hero, "grace", 0f);
        var chest = (Vector2)Get(hero, "pos") + Vector2.up * 1.2f;
        float health = (float)Get(hero, "health");
        // Starts and ends outside the hit radius, on opposite sides of the hero.
        var needle = Activator.CreateInstance(Script("HourNeedle"), chest + Vector2.left * 2, chest, 100f);
        Call(needle, "Tick", boss, .04f);
        Assert.Less((float)Get(hero, "health"), health);
    }

    [Test]
    public void ControlsStayHiddenUntilRevealed()
    {
        var controls = Script("HourStory").GetMethod("Controls", Any);
        string before = (string)controls.Invoke(null, new object[] { false, false });
        StringAssert.DoesNotContain("echo", before);
        StringAssert.DoesNotContain("Violet", before);
        string after = (string)controls.Invoke(null, new object[] { true, true });
        StringAssert.Contains("echo", after);
        StringAssert.Contains("Violet", after);
    }
}
