using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class HitStopTests
{
    private MonoBehaviour boss;
    private MonoBehaviour player;

    // The test assembly cannot reference the game's predefined Assembly-CSharp.
    private static Type Script(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    private static T Field<T>(Component target, string name) =>
        (T)target.GetType().GetField(name).GetValue(target);

    [UnitySetUp]
    public IEnumerator LoadFight()
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
        boss = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
        player = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Atreus5"));
        // Keep the contact geometry fixed while the actual animators and triggers run.
        boss.enabled = false;
        ((Behaviour)boss.GetComponent(Script("ChronovarStateMachine"))).enabled = false;
        boss.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
    }

    [TearDown]
    public void RestoreClock()
    {
        Time.timeScale = 1f;
    }

    private static IEnumerator ObserveImpact(float minimumSeconds)
    {
        // Scaled waits and fixed updates can stall forever if hit stop gets stuck.
        float deadline = Time.realtimeSinceStartup + 2f;
        while (Time.timeScale > 0f && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.AreEqual(0f, Time.timeScale, "No hit stop during the strike.");

        float start = Time.realtimeSinceStartup;
        int firstFrame = Time.frameCount;
        while (Time.timeScale == 0f && Time.realtimeSinceStartup - start < 0.5f)
        {
            yield return null;
            if (Time.timeScale == 0f)
                Assert.AreEqual(0f, Time.deltaTime, "Simulation advanced during hit stop.");
        }
        Assert.AreEqual(1f, Time.timeScale, "Combat never resumed.");
        Assert.GreaterOrEqual(Time.frameCount - firstFrame, 2, "The freeze must span multiple frames.");
        Assert.GreaterOrEqual(Time.realtimeSinceStartup - start, minimumSeconds);
    }

    [UnityTest]
    public IEnumerator SwordContactFreezesTheFightDuringAnAnimatedSwing()
    {
        var blade = player.GetComponentInChildren(Script("attackhitbox6")).GetComponent<Collider2D>();
        player.transform.position += boss.GetComponent<Collider2D>().bounds.center - blade.bounds.center;
        Physics2D.SyncTransforms();
        int health = Field<int>(boss, "currentHealth");
        player.GetType().GetMethod("Attack").Invoke(player, null);
        Assert.AreEqual(1f, Time.timeScale, "Starting a swing must not pause combat.");
        yield return ObserveImpact(0.08f);
        Assert.AreEqual(health - Field<int>(player, "AttackDamage"), Field<int>(boss, "currentHealth"));
    }

    [UnityTest]
    public IEnumerator BiteFreezesOnDamageButImmuneHitsDoNotRetriggerIt()
    {
        player.transform.position = boss.transform.position + Vector3.left * 5f;
        Physics2D.SyncTransforms();
        float health = Field<float>(player, "health");
        var damage = player.GetType().GetMethod("TakeDamage");
        damage.Invoke(player, new object[] { 0 });
        Assert.AreEqual(1f, Time.timeScale);

        var bite = (IEnumerator)boss.GetType().GetMethod("Phase1BiteRoutine").Invoke(boss, null);
        boss.StartCoroutine(bite);
        Assert.AreEqual(1f, Time.timeScale, "The windup must remain playable.");
        yield return ObserveImpact(0.05f);
        float afterBite = health - Field<int>(boss, "attackDamage");
        Assert.AreEqual(afterBite, Field<float>(player, "health"));
        Assert.IsTrue(Field<bool>(player, "isImmune"));
        damage.Invoke(player, new object[] { 10 });
        Assert.AreEqual(afterBite, Field<float>(player, "health"));
        Assert.AreEqual(1f, Time.timeScale, "An ignored hit must not trigger another pause.");
    }
}
