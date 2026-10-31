using System;
using System.Collections;
using NUnit.Framework;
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

    [UnityTest]
    public IEnumerator PhaseTwoKeepsPlayerAndClockTemplateAcrossSceneUnload()
    {
        yield return SceneManager.LoadSceneAsync("LV6Scene1");
        yield return null;

        var boss = FindScript("CorenBoss");
        var player = FindScript("Atreus6PlayerSuperclassa");
        // Isolate spawn placement from gravity and ground penetration correction.
        player.GetComponent<Rigidbody2D>().simulated = false;
        var health = (int)boss.GetType().GetField("currentHealth").GetValue(boss);
        boss.GetType().GetMethod("TakeDamage").Invoke(boss, new object[] { health - 1 });

        var timeout = Time.realtimeSinceStartup + 15f;
        while (SceneManager.GetActiveScene().name != "LV6Scene2" && Time.realtimeSinceStartup < timeout)
            yield return null;
        Assert.AreEqual("LV6Scene2", SceneManager.GetActiveScene().name);
        yield return null;
        yield return null;

        Assert.AreSame(player, FindScript("Atreus6PlayerSuperclassa"));
        Assert.AreSame(boss, FindScript("CorenBoss"));
        var spawn = FindScript("PlayerSpawn");
        Assert.Less(Vector3.Distance(player.transform.position, spawn.transform.position), 0.01f);
        var machine = FindScript("CorenStateMachine");
        var phase = FindScript("CorenPhase2");
        Assert.AreSame(phase, machine.GetType().GetField("activeState").GetValue(machine));
        var clock = (GameObject)phase.GetType().GetField("clockHandPrefab").GetValue(phase);
        Assert.IsTrue(clock != null, "Clock template was lost on scene unload");
        Assert.IsFalse(clock.scene.IsValid(), "Clock template must reference a prefab asset");
    }

    [UnityTearDown]
    public IEnumerator LeaveLevelSix()
    {
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
    }
}
