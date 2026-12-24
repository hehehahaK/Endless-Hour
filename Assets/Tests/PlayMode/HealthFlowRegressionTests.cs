using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class HealthFlowRegressionTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private static Type Script(string name) => Type.GetType(name + ", Assembly-CSharp", true);

    private static T Field<T>(object target, string name) =>
        (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(target);

    private static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(target, value);

    private static T Property<T>(object target, string name) =>
        (T)target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(target);

    private static object Invoke(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(target, args);

    [TearDown]
    public void RestoreClock()
    {
        Time.timeScale = 1f;
    }

    [UnityTest]
    public IEnumerator AttackSequenceIncrementsOncePerActualAttackStart()
    {
        Time.timeScale = 1f;
        var go = new GameObject("AttackSequenceTestPlayer");
        go.AddComponent<Rigidbody2D>().gravityScale = 0f;
        var animator = go.AddComponent<Animator>();
#if UNITY_EDITOR
        // No shipped controller declares every parameter the base player writes,
        // and each missing one logs a warning.
        var controller = new UnityEditor.Animations.AnimatorController();
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Height", AnimatorControllerParameterType.Float);
        controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsRunning", AnimatorControllerParameterType.Bool);
        controller.AddParameter("ShieldUp", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddLayer("Base");
        controller.layers[0].stateMachine.AddState("Idle");
        animator.runtimeAnimatorController = controller;
#endif
        try
        {
            var player = (MonoBehaviour)go.AddComponent(Script("PlayerSuperclass"));
            yield return null;

            Assert.AreEqual(0, Property<int>(player, "AttackSequence"));

            Invoke(player, "Attack");
            Assert.AreEqual(1, Property<int>(player, "AttackSequence"));
            Assert.IsTrue(Field<bool>(player, "isAttacking"));

            // Calling Attack again while already attacking must not increment sequence.
            Invoke(player, "Attack");
            Assert.AreEqual(1, Property<int>(player, "AttackSequence"));

            Invoke(player, "CancelCombat");
            Assert.IsFalse(Field<bool>(player, "isAttacking"));

            // Paused attacks must not start or increment sequence.
            Time.timeScale = 0f;
            Invoke(player, "Attack");
            Assert.AreEqual(1, Property<int>(player, "AttackSequence"));
            Assert.IsFalse(Field<bool>(player, "isAttacking"));

            Time.timeScale = 1f;
            Invoke(player, "Attack");
            Assert.AreEqual(2, Property<int>(player, "AttackSequence"));
        }
        finally
        {
            Time.timeScale = 1f;
            UnityEngine.Object.Destroy(go);
        }
    }

    [UnityTest]
    public IEnumerator Lv1StartingHealthAcceptsFiveDamageWithoutClampDrop()
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV1Scene1");
        yield return null;

        var player = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("PlayerSuperclass"));
        Assert.IsNotNull(player, "Expected a PlayerSuperclass in LV1Scene1.");

        float startHealth = Field<float>(player, "health");
        float maxHealth = Field<float>(player, "maxHealth");
        Assert.AreEqual(100f, maxHealth, "LV1Scene1 maxHealth should match the 100 starting health.");
        Assert.AreEqual(100f, startHealth);

        Invoke(player, "TakeDamage", 5);
        Assert.AreEqual(95f, Field<float>(player, "health"), 0.001f);
    }

    [UnityTest]
    public IEnumerator LethalDamageWithoutLevelManagerRestartsOnceWithoutFreeRefill()
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV1Scene2");
        yield return null;

        var levelManagerType = Type.GetType("LevelManager, Assembly-CSharp", false);
        if (levelManagerType != null)
            Assert.IsNull(UnityEngine.Object.FindObjectOfType(levelManagerType), "LV1Scene2 is expected to have no LevelManager.");

        var player = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("PlayerSuperclass"));
        Assert.IsNotNull(player, "Expected a PlayerSuperclass in LV1Scene2.");

        int lethalDamage = Mathf.CeilToInt(Field<float>(player, "maxHealth"));
        Invoke(player, "TakeDamage", lethalDamage);

        Assert.AreEqual(0f, Field<float>(player, "health"), 0.001f, "Lethal hit without LevelManager must not refill HP in place.");
        Assert.IsTrue((bool)player.GetType().GetField("deathRestartQueued", PrivateInstance).GetValue(player));

        // Second lethal hit while restart is queued must be ignored.
        Invoke(player, "TakeDamage", 5);
        Assert.AreEqual(0f, Field<float>(player, "health"), 0.001f);

        // Allow the single controlled scene reload to finish.
        float deadline = Time.realtimeSinceStartup + 3f;
        while (player != null && Time.realtimeSinceStartup < deadline)
            yield return null;
        yield return null;

        var reloadedPlayer = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("PlayerSuperclass"));
        Assert.IsNotNull(reloadedPlayer, "Expected LV1Scene2 to reload with a fresh player.");
        Assert.IsFalse((bool)reloadedPlayer.GetType().GetField("deathRestartQueued", PrivateInstance).GetValue(reloadedPlayer));
        Assert.AreEqual(Field<float>(reloadedPlayer, "maxHealth"), Field<float>(reloadedPlayer, "health"), 0.001f);
    }

    [Test]
    public void HeldAttackGatingRejectsPausedAndStaleMouseUntilRelease()
    {
        var go = new GameObject("HeldAttackGateTestPlayer");
        try
        {
            var player = (MonoBehaviour)go.AddComponent(Script("PlayerSuperclass"));
            var gate = player.GetType().GetMethod("ShouldStartHeldAttack", PrivateInstance);
            Assert.IsNotNull(gate);

            Assert.IsTrue((bool)gate.Invoke(player, new object[] { true, true, false }));
            Assert.IsTrue((bool)gate.Invoke(player, new object[] { true, false, false }));

            // Holding while blocked locks out stale held input after unblocking.
            Assert.IsFalse((bool)gate.Invoke(player, new object[] { true, false, true }));
            Assert.IsFalse((bool)gate.Invoke(player, new object[] { true, false, false }));

            // Releasing clears the lock so the next click attacks normally.
            Assert.IsFalse((bool)gate.Invoke(player, new object[] { false, false, false }));
            Assert.IsTrue((bool)gate.Invoke(player, new object[] { true, true, false }));

            // Clicking while blocked also locks until release or a fresh click.
            Assert.IsFalse((bool)gate.Invoke(player, new object[] { true, true, true }));
            Assert.IsFalse((bool)gate.Invoke(player, new object[] { true, false, false }));
            Assert.IsTrue((bool)gate.Invoke(player, new object[] { true, true, false }));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void GroundTriggerDoesNotGrantSupportButSolidPlatformDoes()
    {
        var playerGo = new GameObject("GroundCheckTestPlayer");
        var groundCheckGo = new GameObject("GroundCheck");
        var floorGo = new GameObject("TestFloor");
        try
        {
            groundCheckGo.transform.SetParent(playerGo.transform);
            playerGo.transform.position = new Vector3(1000f, 1000f, 0f);
            groundCheckGo.transform.position = new Vector3(1000f, 1000f, 0f);
            floorGo.transform.position = new Vector3(1000f, 1000f, 0f);
            floorGo.layer = 7;

            var player = (MonoBehaviour)playerGo.AddComponent(Script("PlayerSuperclass"));
            SetField(player, "groundCheck", groundCheckGo.transform);
            SetField(player, "groundCheckRadius", 0.5f);
            SetField(player, "whatIsGround", (LayerMask)(1 << 7));

            var col = floorGo.AddComponent<BoxCollider2D>();
            col.size = new Vector2(2f, 0.5f);
            col.isTrigger = true;
            Physics2D.SyncTransforms();

            Invoke(player, "FixedUpdate");
            Assert.IsFalse(Field<bool>(player, "grounded"), "Trigger collider on ground layer must not grant support.");

            col.isTrigger = false;
            Physics2D.SyncTransforms();

            Invoke(player, "FixedUpdate");
            Assert.IsTrue(Field<bool>(player, "grounded"), "Solid collider on ground layer must still grant support.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(playerGo);
            UnityEngine.Object.DestroyImmediate(floorGo);
        }
    }
}
