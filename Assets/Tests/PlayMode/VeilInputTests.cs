using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Atreus5's one pending attack press: what holds it, what spends it and what drops it.
// Legacy Input cannot be faked, so presses enter where Update hands over the real keys:
// UpdateAttack on running frames, PauseAttack on frozen ones.
public class VeilInputTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const float Frame = 1f / 60f;
    private MonoBehaviour player;

    private static Type Script(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    private static object Get(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, Any);
        return field != null ? field.GetValue(target) : target.GetType().GetProperty(name, Any).GetValue(target, null);
    }
    private static void Set(object target, string name, object value) =>
        target.GetType().GetField(name, Any).SetValue(target, value);
    private static object Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, Any).Invoke(target, args);

    private bool Attacking => (bool)Get(player, "isAttacking");
    private float Window => (float)Get(player, "attackBufferTime");
    private void Step(bool pressed = false) => Call(player, "UpdateAttack", pressed, Frame);
    private void Recovering() => Set(player, "nextAttackTime", Time.time + 10f);
    private void Recovered() => Set(player, "nextAttackTime", 0f);

    private static void HitStop(float seconds) =>
        Script("HitStop6").GetMethod("Execute").Invoke(null, new object[] { seconds, 0f });
    private void EndHitStop() =>
        Script("HitStop6").GetMethod("CancelFor").Invoke(null, new object[] { player.gameObject });

    // Bounded, so broken input fails the assertion that follows instead of hanging the run.
    private static IEnumerator Wait(Func<bool> done)
    {
        float deadline = Time.realtimeSinceStartup + 3f;
        while (!done() && Time.realtimeSinceStartup < deadline) yield return null;
    }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
        var boss = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
        Assert.IsNotNull(boss);
        boss.enabled = false;
        ((MonoBehaviour)Get(boss, "stateMachine")).enabled = false;
        Call(boss, "CancelAttacks");
        player = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Atreus5"));
        Assert.IsNotNull(player);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (player != null) Call(player, "CancelCombat"); // also ends a leftover hit stop
        Time.timeScale = 1f;
        yield return null;
    }

    [Test]
    public void PressJustBeforeRecoverySwingsOnceWhenItEnds()
    {
        Recovering();
        Step(true);
        Step(true); // mashing refreshes the pending press, it does not queue a second one
        for (float t = 0f; t < Window * 0.6f; t += Frame) Step();
        Assert.IsFalse(Attacking, "The attack interval still applies.");

        Recovered();
        Step();
        Assert.IsTrue(Attacking, "A click just before recovery must not be dropped.");

        // The button may still be down, and the window has not run out: only a new press may swing.
        Set(player, "isAttacking", false);
        Recovered();
        Step();
        Assert.IsFalse(Attacking, "One press buys one swing.");
    }

    [Test]
    public void StalePressExpiresAndAFreshOneIsImmediate()
    {
        Assert.LessOrEqual(Window, 0.2f, "Any longer and an old click swings by itself.");
        Recovering();
        Step(true);
        for (float t = 0f; t < Window; t += Frame) Step();
        Recovered();
        for (int i = 0; i < 5; i++) Step();
        Assert.IsFalse(Attacking, "A click from well before recovery must not swing later.");

        Step(true);
        Assert.IsTrue(Attacking, "A ready attack starts on the frame it is pressed.");
    }

    [Test]
    public void HitStopHoldsThePressWithoutAgingIt()
    {
        HitStop(1f);
        Assert.AreEqual(0f, Time.timeScale, "Precondition: the hit stop owns the clock.");
        Call(player, "PauseAttack", true);
        for (int i = 0; i < 120; i++) Call(player, "Update");
        Assert.IsFalse(Attacking, "Nothing starts while time is frozen.");

        EndHitStop();
        Step();
        Assert.IsTrue(Attacking, "A click during a hit stop must not be dropped.");
    }

    // The pending press would swing on the last step here if the event did not drop it.
    private void Drops(string cause, Action happen)
    {
        Recovering();
        Step(true);
        happen();
        Time.timeScale = 1f;
        Recovered();
        Step();
        Assert.IsFalse(Attacking, cause + " must drop the pending press.");
    }

    [Test]
    public void MenuDisableFocusLossAndDeathDropThePress()
    {
        var panel = (GameObject)Get(UnityEngine.Object.FindObjectOfType(Script("InventoryController")), "inventoryUI");
        Drops("Losing focus", () => Call(player, "OnApplicationFocus", false));
        Drops("Disabling the player", () => { player.enabled = false; player.enabled = true; });
        Drops("A pause no hit stop owns", () => { Time.timeScale = 0f; Call(player, "Update"); });
        try
        {
            Drops("The inventory", () =>
            {
                panel.SetActive(true);
                Assert.IsTrue(panel.activeInHierarchy, "Precondition: the inventory is open.");
                Call(player, "HandleAttackInput");
                panel.SetActive(false);
            });
            Drops("The inventory opened over a hit stop", () =>
            {
                HitStop(1f);
                panel.SetActive(true);
                Call(player, "Update");
                panel.SetActive(false);
                EndHitStop();
            });
        }
        finally { panel.SetActive(false); } // the panel outlives the scene

        // Last: the retry cinematic keeps running once the player has respawned.
        Drops("Death", () =>
        {
            Set(player, "health", 1f);
            Set(player, "isImmune", false);
            Call(player, "TakeDamage", 10);
            Assert.AreEqual(100f, Get(player, "health"), "Precondition: the hit killed and respawned the player.");
        });
    }

    [Test]
    public void DodgeDropsAnEarlierPressButNotALaterOne()
    {
        Drops("A dodge", () => Call(player, "TryDodge"));
        Assert.IsTrue((bool)Get(player, "IsDodging"), "The dodge plays on.");

        Recovering();
        Step(true);
        Recovered();
        Step();
        Assert.IsTrue(Attacking, "A click made during the dodge still counts.");
    }

    [Test]
    public void JumpAndAttackPressedInOneHitStopBothHappen()
    {
        Set(player, "attackBufferTime", 10f); // Update reads the real frame time, long after a scene load
        Set(player, "grounded", true);
        HitStop(1f);
        Set(player, "jumpPressedAt", Time.time); // what Space does while frozen
        Call(player, "PauseAttack", true);
        Call(player, "Update");
        EndHitStop();

        Call(player, "Update");
        Assert.Greater(player.GetComponent<Rigidbody2D>().velocity.y, 0f, "The buffered jump must still take off.");
        Assert.IsTrue(Attacking, "The buffered attack must follow it.");
        Assert.IsFalse(player.GetComponent<Animator>().GetBool("Grounded"), "After takeoff it is the air swing.");
    }

    [UnityTest]
    public IEnumerator SlowMotionDoesNotStretchTheWindow()
    {
        Time.timeScale = 0.3f; // a perfect dodge
        Recovering();
        Step(true);
        yield return new WaitForSecondsRealtime(Window + 0.1f);
        Recovered();
        yield return null;
        yield return null;
        Assert.IsFalse(Attacking, "The window is real time; in slowed time this press would still be pending.");
    }

    // The real Update, coroutines and Animator, from a click in the freeze to the swing it buys.
    [UnityTest]
    public IEnumerator HitStopPressPlaysOneOrdinarySwingAfterTheInterval()
    {
        // Outlives the interval, so a press the swing failed to spend would show up as a third swing.
        Set(player, "attackBufferTime", 5f);
        yield return Wait(() => (bool)Get(player, "grounded"));
        Assert.IsTrue((bool)Get(player, "grounded"), "Precondition: the player is standing.");
        Call(player, "Attack");
        float ready = (float)Get(player, "nextAttackTime");
        yield return Wait(() => !Attacking);
        Assert.Less(Time.time, ready, "Precondition: the interval outlasts the swing.");

        HitStop(0.1f);
        Call(player, "PauseAttack", true);
        yield return Wait(() => Attacking);
        Assert.IsTrue(Attacking, "The click during the hit stop was dropped.");
        Assert.GreaterOrEqual(Time.time, ready, "A pending press must not shorten the attack interval.");

        ready = (float)Get(player, "nextAttackTime");
        var anim = player.GetComponent<Animator>();
        bool animated = false, struck = false;
        yield return Wait(() =>
        {
            animated |= anim.GetCurrentAnimatorStateInfo(0).IsName("AtreusAttacks16");
            struck |= (bool)Get(player, "attackWindowOpened");
            return !Attacking;
        });
        Assert.IsTrue(animated, "The buffered swing must play the attack clip.");
        Assert.IsTrue(struck, "The buffered swing must open its strike window.");

        yield return Wait(() => Attacking || Time.time > ready + 0.1f);
        Assert.IsFalse(Attacking, "One press buys one swing.");
    }
}
