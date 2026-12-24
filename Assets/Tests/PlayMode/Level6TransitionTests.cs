using System;
using System.Collections;
using NUnit.Framework;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class Level6TransitionTests
{
    private static Component FindScript(string name)
    {
        var type = Type.GetType(name + ", Assembly-CSharp", true);
        var component = (Component)UnityEngine.Object.FindObjectOfType(type);
        Assert.IsTrue(component != null, "Missing " + name);
        return component;
    }

    private static object Field(object target, string name) => target.GetType().GetField(name).GetValue(target);

    private static void Invoke(object target, string name, params object[] args)
    {
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Invoke(target, args);
    }

    [UnityTest]
    public IEnumerator StrangerStaysAnonymousUntilSheIntroducesHerself()
    {
        yield return SceneManager.LoadSceneAsync("LV6Scene1");
        yield return null;
        var boss = FindScript("CorenBoss");
        var rooms = Field(boss, "room").GetType();
        var interact = boss.GetType().GetField("interact", BindingFlags.NonPublic | BindingFlags.Instance);
        void Interact() => ((Action)interact.GetValue(boss))();
        // Enter places the hero at x; Explore only offers what is within reach of it.
        void Visit(string room, float x)
        {
            Invoke(boss, "Enter", Enum.Parse(rooms, room), x);
            Invoke(boss, "Explore", 0f);
        }

        var intro = (string[])Field(boss,"lines");
        StringAssert.StartsWith("???|", intro[1]);
        AssertAnonymous(intro);
        Invoke(boss,"FinishDialogue");

        // The Archive note is hers too, and can be read before meeting her.
        Visit("Archive", 0f);
        Assert.AreEqual("Examine the sealed hatch", Field(boss, "prompt"));
        Interact();
        var note = (string[])Field(boss, "lines");
        StringAssert.StartsWith("UNSIGNED NOTE|", note[0]);
        AssertAnonymous(note);
        Invoke(boss, "FinishDialogue");

        Visit("Atrium", -5f);
        Assert.AreEqual("Speak to ???",Field(boss,"prompt"));
        Interact();
        var greeting = (string[])Field(boss,"lines");
        StringAssert.StartsWith("???|I'm Lyra",greeting[0]);
        for (int i = 1; i < greeting.Length; i++) StringAssert.StartsWith("LYRA|", greeting[i]);
        Invoke(boss,"FinishDialogue");
        Visit("Atrium", -5f);
        Assert.AreEqual("Speak to Lyra",Field(boss,"prompt"));
    }

    private static void AssertAnonymous(string[] lines)
    {
        foreach (string line in lines)
            StringAssert.DoesNotContain("LYRA", line.ToUpperInvariant(), "Her name leaked before she introduced herself.");
    }

    [UnityTest]
    public IEnumerator CrownVictoryCarriesMemoryAndRelicsToMidnight()
    {
        yield return SceneManager.LoadSceneAsync("LV6Scene1");
        yield return null;
        var boss = FindScript("CorenBoss");
        var player = FindScript("Atreus6PlayerSuperclassa");
        Assert.AreSame(player, Field(boss, "hero"));
        Assert.AreEqual("Atrium", Field(boss, "room").ToString());
        Invoke(boss, "FinishDialogue");

        // Skip exploration and simulate collecting the memory and two relics.
        boss.GetType().GetField("memory").SetValue(boss, true);
        var map = Field(boss, "map");
        map.GetType().GetField("relics").SetValue(map, 5);
        Invoke(boss, "Enter", Enum.Parse(Field(boss, "room").GetType(), "Crown"), -7f);
        Invoke(boss, "FinishDialogue");
        var fight = Field(boss, "fight");
        Assert.AreEqual(true, Field(fight, "active"));
        Invoke(fight, "Damage", boss, Field(fight, "hp"));
        Assert.AreEqual(false, Field(fight, "active"));
        Invoke(boss, "Won");
        Invoke(boss, "FinishDialogue");

        var timeout = Time.realtimeSinceStartup + 15f;
        while (SceneManager.GetActiveScene().name != "LV6Scene2" && Time.realtimeSinceStartup < timeout)
            yield return null;
        Assert.AreEqual("LV6Scene2", SceneManager.GetActiveScene().name);
        yield return null;
        Assert.IsTrue(player == null && boss == null, "Old combatants survived the scene change.");
        var midnight = FindScript("CorenBoss");
        Assert.AreEqual("Midnight", Field(midnight, "room").ToString());
        Assert.AreEqual(true, Field(midnight, "memory"));
        Assert.AreEqual(5, Field(Field(midnight, "map"), "relics"));
        Assert.AreEqual(141f, Field(Field(midnight, "hero"), "health"));
        Invoke(midnight, "FinishDialogue");
        Assert.AreEqual(true, Field(Field(midnight, "fight"), "active"));
        Assert.AreEqual(540, Field(Field(midnight, "fight"), "hp"));
    }

    [UnityTearDown]
    public IEnumerator LeaveLevelSix()
    {
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
    }
}
