using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Drives Atreus5's Shift state machine frame by frame with explicit key state and
// real-time deltas (legacy Input cannot be faked), on the player in the real fight scene.
// The component stays disabled so its own Update cannot read the physical keyboard.
public class Level5ShiftInputTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private MonoBehaviour player;
    private float fixedStep;

    private static Type Script(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }
    private object Get(string name)
    {
        FieldInfo field = player.GetType().GetField(name, Any);
        return field != null ? field.GetValue(player) : player.GetType().GetProperty(name, Any).GetValue(player, null);
    }
    private object Call(string name, params object[] args) { return player.GetType().GetMethod(name, Any).Invoke(player, args); }

    // One player frame of Shift input.
    private void Shift(bool held, float realDelta = 1f / 60f, bool resumed = false, bool dodgeBlocked = false)
    {
        Call("UpdateShift", held, realDelta, resumed, dodgeBlocked);
    }
    private bool Dodging => (bool)Get("IsDodging");
    private bool Sprinting => (bool)Get("IsSprinting");
    private float Window => (float)Get("shiftTapWindow");

    private void HoldFor(float seconds)
    {
        Shift(true);
        for (float t = 0f; t < seconds; t += 1f / 60f) Shift(true);
    }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        fixedStep = Time.fixedDeltaTime;
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
        var boss = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
        Assert.IsNotNull(boss);
        boss.enabled = false;
        ((MonoBehaviour)boss.GetType().GetField("stateMachine").GetValue(boss)).enabled = false;
        boss.GetType().GetMethod("CancelAttacks").Invoke(boss, null);
        player = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Atreus5"));
        Assert.IsNotNull(player);
        player.enabled = false;
        // Disabling ran CancelCombat, which waits for a frame with Shift released.
        Shift(false, 0f, true);
        Assert.AreEqual(0.18f, Window, 0.001f);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = fixedStep;
        yield return null;
    }

    [Test]
    public void LongHoldSprintsWithoutSpendingTheDodge()
    {
        HoldFor(Window + 0.05f);
        Assert.IsTrue(Sprinting);
        Assert.IsFalse(Dodging);
        Call("UpdateAnimator");
        Assert.IsTrue(player.GetComponent<Animator>().GetBool("IsRunning"));

        Shift(false);
        Assert.IsFalse(Sprinting);
        Assert.IsFalse(Dodging, "releasing a sprint must not dodge");
        Assert.AreEqual(0f, (float)Get("nextDodgeTime"), "no dodge cooldown was spent");
        Call("UpdateAnimator");
        Assert.IsFalse(player.GetComponent<Animator>().GetBool("IsRunning"));

        // The dodge is still immediately available on F.
        Call("TryDodge");
        Assert.IsTrue(Dodging);
    }

    [Test]
    public void DeathOrLockCancelsHeldShiftUntilReleased()
    {
        Shift(true);
        Call("CancelCombat");
        Shift(false);
        Assert.IsFalse(Dodging, "a tap interrupted by respawn or a lock must not dodge");

        HoldFor(Window * 0.5f);
        Call("CancelCombat");
        HoldFor(Window + 0.05f);
        Assert.IsFalse(Sprinting, "a Shift held through a lock must be released before sprinting");
        Shift(false);
        Assert.IsFalse(Dodging);

        // A fresh press after the release works normally on the scene player.
        Shift(true);
        Assert.IsFalse(Dodging, "pressing Shift must not dodge");
        Shift(false);
        Assert.IsTrue(Dodging);
        Assert.IsTrue((bool)Get("IsDodgeInvulnerable"));
        Assert.Greater((float)Get("dodgeEnd"), Time.time);
    }
}
