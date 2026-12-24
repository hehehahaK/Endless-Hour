using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Exercise phase scheduling in the real second loop and isolate the third
// loop's echo damage with a short delay for cancellation and dodge tests.
public class ChronovarComboTests
{
    private const float Delay = 0.4f;
    private MonoBehaviour boss;
    private MonoBehaviour machine;
    private MonoBehaviour player;
    private Rigidbody2D playerBody;
    private Collider2D playerCollider;

    private static Type Script(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }
    private static object Get(object target, string name)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        FieldInfo field = target.GetType().GetField(name, flags);
        if (field != null) return field.GetValue(target);
        return target.GetType().GetProperty(name, flags).GetValue(target, null);
    }
    private static void Set(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(target, value);
    }
    private static object Call(object target, string name, params object[] args)
    {
        return target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(target, args);
    }
    private static MonoBehaviour Strike(object owner)
    {
        return (MonoBehaviour)Script("ChronovarEcho").GetMethod("CreateStrike").Invoke(null, new object[] { owner, Delay });
    }
    private static MonoBehaviour Tell(object owner)
    {
        return (MonoBehaviour)Script("ChronovarEcho").GetMethod("CreateTell").Invoke(null, new object[] { owner, 0.5f });
    }
    private int Hazards() { return (int)Get(boss, "ActiveHazardCount"); }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
        boss = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
        Assert.IsNotNull(boss);
        machine = (MonoBehaviour)Get(boss, "stateMachine");
        player = (MonoBehaviour)((Transform)Get(boss, "player")).GetComponent(Script("PlayerSuperclass"));
        playerBody = player.GetComponent<Rigidbody2D>();
        playerCollider = player.GetComponent<Collider2D>();
        boss.enabled = false;
        machine.enabled = false;
        Call(boss, "CancelAttacks");
        player.enabled = false;
        playerBody.velocity = Vector2.zero;
        for (int i = 0; i < 20; i++) yield return new WaitForFixedUpdate();
        Set(player, "isImmune", false);
        Set(player, "health", 100f);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        if (boss != null) Call(boss, "CancelAttacks");
        yield return null;
    }

    [UnityTest]
    public IEnumerator SecondLoopMeleePairWaitsForTheFullTellAndStopsAfterTwoMoves()
    {
        var phase = Get(machine, "phase1State");
        var combo = Get(phase, "combo");
        playerBody.constraints = RigidbodyConstraints2D.FreezeAll;
        player.transform.position = boss.transform.position + Vector3.left * 5f;
        boss.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        Physics2D.SyncTransforms();

        // Tick only the scheduler ourselves. Unity runs the actual attack clips.
        for (int cycle = 0; cycle < 2; cycle++)
        {
            Set(phase, "attackTimer", 0f);
            Call(phase, "UpdateState");
            Assert.IsTrue((bool)Get(boss, "isAttacking"));
            int first = (int)Get(phase, "lastAttack");
            yield return WaitForRecovery();
            Call(phase, "UpdateState");
            if (cycle == 0)
            {
                Assert.AreEqual(0, Hazards(), "The opening move should stand alone.");
                continue;
            }

            var tell = (MonoBehaviour)Get(combo, "tell");
            Assert.IsTrue(tell != null);
            Assert.AreEqual(1, Get(combo, "Chain"), "The first move allows a follow-up.");
            float deadline = Time.realtimeSinceStartup + 3f;
            while (!(bool)Get(tell, "IsDue") && Time.realtimeSinceStartup < deadline)
            {
                Call(phase, "UpdateState");
                Assert.IsFalse((bool)Get(boss, "isAttacking"), "The follow-up beat the visible ring.");
                yield return null;
            }
            Assert.IsTrue((bool)Get(tell, "IsDue"));
            Call(phase, "UpdateState");
            Assert.AreEqual(first == 0 ? 2 : 0, Get(phase, "lastAttack"));
            Assert.AreEqual(2, Get(combo, "Chain"), "A follow-up must not start a fresh chain.");
            Assert.IsTrue((bool)Get(boss, "isAttacking"));
            yield return WaitForRecovery();
            Call(phase, "UpdateState");
            Assert.AreEqual(0, Hazards());
            Assert.IsFalse((bool)Get(combo, "IsPending"));
            Assert.AreEqual(0, Get(combo, "Chain"), "Recovery resets the chain limit.");
            Assert.IsFalse((bool)Get(combo, "Awaiting"), "Completion must only fire once.");
            Assert.IsFalse((bool)Get(boss, "isAttacking"));
        }
    }

    private IEnumerator WaitForRecovery()
    {
        float deadline = Time.realtimeSinceStartup + 5f;
        while ((bool)Get(boss, "isAttacking") && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.IsFalse((bool)Get(boss, "isAttacking"), "The melee attack never ended.");
    }

    [UnityTest]
    public IEnumerator EchoStrikeDamagesOnlyAfterItsClockAndRegistersAsHazard()
    {
        MonoBehaviour echo = Strike(boss);
        Assert.IsNotNull(echo);
        Assert.AreEqual(1, Hazards(), "The echo must be a registered Chronovar hazard.");
        yield return new WaitForSeconds(Delay * 0.6f);
        Assert.AreEqual(100f, Get(player, "health"), "No damage before the ring finishes contracting.");
        yield return new WaitForSeconds(Delay * 0.6f);
        Assert.AreEqual(100f - (int)Get(boss, "attackDamage"), Get(player, "health"),
            "A player left on the locked spot takes attackDamage.");
        yield return new WaitForSeconds(0.4f);
        Assert.AreEqual(0, Hazards(), "A resolved echo removes itself.");
    }

    [UnityTest]
    public IEnumerator GoldCounterReflectsOnceAndEarlyPressCommits()
    {
        int hp = (int)Get(boss, "currentHealth");
        int damage = (int)Get(boss, "attackDamage");
        var echo = Strike(boss);
        Time.timeScale = 0;
        Call(echo, "TryReflect");
        Assert.IsFalse((bool)Get(echo, "attempted"));
        Time.timeScale = 1;
        Set(echo, "startTime", Time.time - Delay * .8f);
        Call(echo, "TryReflect");
        Call(echo, "TryReflect");
        Assert.AreEqual(hp - damage, Get(boss, "currentHealth"));
        yield return new WaitForSeconds(.55f);
        Assert.AreEqual(100f, Get(player, "health"));
        Assert.AreEqual(0, Hazards());
        echo = Strike(boss);
        Call(echo, "TryReflect");
        Set(echo, "startTime", Time.time - Delay * .8f);
        Call(echo, "TryReflect");
        yield return new WaitForSeconds(.25f);
        Assert.AreEqual(hp - damage, Get(boss, "currentHealth"));
        Assert.AreEqual(100f - damage, Get(player, "health"));
    }

    [UnityTest]
    public IEnumerator EchoStrikeMissesAPlayerWhoLeavesTheLockedPosition()
    {
        MonoBehaviour echo = Strike(boss);
        Vector2 locked = (Vector2)Get(echo, "Center");
        float radius = (float)Get(echo, "Radius");
        Vector2 moved = playerBody.position + Vector2.right * (radius + 3f);
        playerBody.position = moved;
        Physics2D.SyncTransforms();
        if (Vector2.Distance(playerCollider.bounds.center, locked) <= radius + 0.3f)
        {
            playerBody.position = playerBody.position - Vector2.right * 2f * (radius + 3f);
            Physics2D.SyncTransforms();
        }
        Assert.Greater(Vector2.Distance(playerCollider.bounds.center, locked), radius + 0.3f);
        yield return new WaitForSeconds(Delay + 0.3f);
        Assert.AreEqual(100f, Get(player, "health"), "The echo uses the locked position, not the live player.");
    }

    [UnityTest]
    public IEnumerator CancelAttacksAndPhaseChangeDestroyEchoesAndTells()
    {
        var echo = Strike(boss);
        var tell = Tell(boss);
        Assert.AreEqual(2, Hazards());
        Call(boss, "CancelAttacks");
        Assert.IsFalse(echo.isActiveAndEnabled, "A cancelled echo must stop before deferred destruction.");
        Assert.IsFalse(tell.isActiveAndEnabled);
        yield return null;
        Assert.AreEqual(0, Hazards());
        Assert.AreEqual(100f, Get(player, "health"));

        Strike(boss);
        Call(machine, "ChangeState", Get(machine, "phase2State"));
        yield return null;
        Assert.AreEqual(0, Hazards(), "A phase change cancels pending echoes.");
        yield return new WaitForSeconds(Delay + 0.2f);
        Assert.AreEqual(100f, Get(player, "health"), "A cancelled echo must never damage.");
    }

    [UnityTest]
    public IEnumerator EchoFreezesWhileTimeIsPaused()
    {
        MonoBehaviour echo = Strike(boss);
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(Delay + 0.3f);
        Assert.IsFalse((bool)Get(echo, "IsResolved"), "A paused echo must not resolve.");
        Assert.AreEqual(100f, Get(player, "health"));
        Time.timeScale = 1f;
        yield return new WaitForSeconds(Delay + 0.2f);
        Assert.AreEqual(100f - (int)Get(boss, "attackDamage"), Get(player, "health"));
    }

    [UnityTest]
    public IEnumerator DeadBossRemovesItsEcho()
    {
        MonoBehaviour echo = Strike(boss);
        Set(boss, "isDead", true);
        yield return null;
        yield return null;
        Assert.IsTrue(echo == null, "The echo should clean itself up once the boss is dead.");
        Assert.AreEqual(100f, Get(player, "health"));
        Set(boss, "isDead", false);
    }
}
