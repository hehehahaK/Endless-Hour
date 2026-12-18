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
