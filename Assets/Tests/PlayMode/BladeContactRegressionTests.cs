using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class BladeContactRegressionTests
{
    private MonoBehaviour boss, player, sword;

    private static Type Script(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    private static object Get(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name);
        return field != null ? field.GetValue(target) : target.GetType().GetProperty(name).GetValue(target, null);
    }
    private static void Set(object target, string name, object value) => target.GetType().GetField(name).SetValue(target, value);
    private static object Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(target, args);

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
        boss = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
        player = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Atreus5"));
        sword = (MonoBehaviour)player.GetComponentInChildren(Script("attackhitbox6"));
        boss.enabled = false;
        ((MonoBehaviour)Get(boss, "stateMachine")).enabled = false;
        player.enabled = false;
        Call(boss, "CancelAttacks");
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        if (boss != null) Call(boss, "CancelAttacks");
        yield return null;
    }

    [Test]
    public void BladeFrontStopsAtPaintedSwordForBothSwingsAndMirrors()
    {
        var blade = sword.GetComponent<Collider2D>();
        var anim = (Animator)Get(player, "anim");
        Set(player, "isAttacking", true);
        foreach (bool airborne in new[] { false, true })
        {
            float reach = (float)Get(sword, airborne ? "airReach" : "groundReach");
            anim.SetBool("Grounded", !airborne);
            Call(sword, "EnableDamage");
            foreach (float facing in new[] { 1f, -1f })
            {
                Call(player, "SetFacing", facing);
                Physics2D.SyncTransforms();
                float front = facing > 0f ? blade.bounds.max.x : blade.bounds.min.x;
                Assert.AreEqual(reach * Mathf.Abs(player.transform.lossyScale.x),
                    (front - player.transform.position.x) * facing, 0.01f, "airborne=" + airborne);
            }
        }
    }

    [Test]
    public void OneSwingStrikesBossAndReplayOnceEach()
    {
        var copy = (MonoBehaviour)Script("ChronovarPastSelf").GetMethod("Summon").Invoke(null, new object[] { boss, 1, 0f });
        var copyBody = copy.GetComponent<Collider2D>();
        var bossBody = boss.GetComponent<Collider2D>();
        int health = (int)Get(boss, "currentHealth");
        int damage = (int)Get(player, "AttackDamage");

        Call(sword, "EnableDamage");
        for (int i = 0; i < 2; i++)
        {
            Call(sword, "DealDamage", copyBody);
            Call(sword, "DealDamage", bossBody);
        }
        Assert.AreEqual(health - damage, Get(boss, "currentHealth"));
        Assert.IsTrue((bool)Get(copy, "IsAlive"), "One swing is only one of the replay's two hits.");

        Call(sword, "EnableDamage");
        Call(sword, "DealDamage", copyBody);
        Assert.IsFalse((bool)Get(copy, "IsAlive"));
    }

    [UnityTest]
    public IEnumerator OpeningAndFinalFightWireTheSlashEffect()
    {
        foreach (string scene in new[] { "LV5Scene1Final", "LV5SceneFight2" })
        {
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            var actor = UnityEngine.Object.FindObjectOfType(Script("Atreus5"));
            var slash = (GameObject)Get(actor, "slashVFX");
            Assert.IsTrue(slash != null, scene);
        }
        boss = null;
    }
}
