using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// Exercises Atreus5's actual UpdateShift, TryDodge, LateUpdate, CancelCombat, OnDisable and
// OnApplicationFocus logic directly without OS key injection or loading a full arena scene.
public class Atreus5ShiftDodgeTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private GameObject host;
    private MonoBehaviour atreus;
    private SpriteRenderer sr;
    private Texture2D tex;
    private Sprite liveA;
    private Sprite liveB;
    private Sprite dodgeArt;

    private static Type Script(string name) => Type.GetType(name + ", Assembly-CSharp", true);

    private static object Get(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, Flags);
        if (field != null) return field.GetValue(target);
        return target.GetType().GetProperty(name, Flags).GetValue(target, null);
    }

    private static void Set(object target, string name, object value)
    {
        target.GetType().GetField(name, Flags).SetValue(target, value);
    }

    private static object Call(object target, string name, params object[] args)
    {
        return target.GetType().GetMethod(name, Flags).Invoke(target, args);
    }

    private void StepShift(bool held, float realDelta, bool resumed = false, bool dodgeBlocked = false)
    {
        Call(atreus, "UpdateShift", held, realDelta, resumed, dodgeBlocked);
    }

    private void ClearDodgeState()
    {
        Set(atreus, "dodgeEnd", -1f);
        Set(atreus, "invulnerableUntil", -1f);
        Set(atreus, "nextDodgeTime", 0f);
    }

    private static Sprite MakeSprite(Texture2D texture, string name)
    {
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = name;
        return sprite;
    }

    [SetUp]
    public void SetUp()
    {
        Time.timeScale = 1f;
        host = new GameObject("Atreus5 Test Host");
        host.SetActive(false);
        sr = host.AddComponent<SpriteRenderer>();
        host.AddComponent<Rigidbody2D>();
        atreus = (MonoBehaviour)host.AddComponent(Script("Atreus5"));
        Set(atreus, "sr", sr);
        tex = new Texture2D(4, 4);
        liveA = MakeSprite(tex, "LiveA");
        liveB = MakeSprite(tex, "LiveB");
        dodgeArt = MakeSprite(tex, "DodgeArt");
        sr.sprite = liveA;
        Set(atreus, "liveSprite", liveA);
        Set(atreus, "dodgeArt", dodgeArt);
        host.SetActive(true);
        // Drain any lock set during initial inactive setup.
        StepShift(false, 0f);
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        if (host != null) UnityEngine.Object.DestroyImmediate(host);
        if (liveA != null) UnityEngine.Object.DestroyImmediate(liveA);
        if (liveB != null) UnityEngine.Object.DestroyImmediate(liveB);
        if (dodgeArt != null) UnityEngine.Object.DestroyImmediate(dodgeArt);
        if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
    }

    [Test]
    public void DefaultsPreserveTimingAndFDodgeBinding()
    {
        Assert.AreEqual(0.18f, (float)Get(atreus, "shiftTapWindow"), 0.0001f);
        Assert.AreEqual(KeyCode.F, (KeyCode)Get(atreus, "DodgeKey"));
        Assert.AreEqual(0.2f, (float)Get(atreus, "dodgeDuration"), 0.0001f);
        Assert.AreEqual(0.24f, (float)Get(atreus, "dodgeInvulnerability"), 0.0001f);
        Assert.AreEqual(0.45f, (float)Get(atreus, "dodgeCooldown"), 0.0001f);
    }

    [Test]
    public void ShiftTapWithinPointOneEightRealSecondsDodgesOnce()
    {
        StepShift(true, 0.016f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"), "Pressing Shift must not dodge immediately.");
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));

        StepShift(true, 0.09f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));

        StepShift(false, 0.01f);
        Assert.IsTrue((bool)Get(atreus, "IsDodging"));
        Assert.IsTrue((bool)Get(atreus, "IsDodgeInvulnerable"));
        float firstEnd = (float)Get(atreus, "dodgeEnd");
        Assert.Greater(firstEnd, Time.time);

        // Next release-free frames do not re-trigger, even if cooldown and dodgeEnd are cleared.
        StepShift(false, 0.016f);
        Assert.AreEqual(firstEnd, (float)Get(atreus, "dodgeEnd"), 0.0001f);
        ClearDodgeState();
        StepShift(false, 0.016f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));
        Assert.AreEqual(-1f, (float)Get(atreus, "dodgeEnd"), 0.0001f);

        // Exact 0.18s release boundary still counts as a tap.
        ClearDodgeState();
        StepShift(true, 0.016f);
        StepShift(false, 0.18f);
        Assert.IsTrue((bool)Get(atreus, "IsDodging"));

        // Holding to exact 0.18s must not sprint, and releasing on the next zero-delta frame still dodges.
        ClearDodgeState();
        StepShift(true, 0.016f);
        StepShift(true, 0.18f);
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));
        StepShift(false, 0f);
        Assert.IsTrue((bool)Get(atreus, "IsDodging"));
    }

    [Test]
    public void HoldingShiftPastWindowSprintsWithoutDodgeOnPressOrRelease()
    {
        StepShift(true, 0.016f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));

        // Exact 0.18s stays in the tap window; holding strictly past it starts sprinting.
        StepShift(true, 0.18f);
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        StepShift(true, 0.01f);
        Assert.IsTrue((bool)Get(atreus, "IsSprinting"));
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        StepShift(true, 0.40f);
        Assert.IsTrue((bool)Get(atreus, "IsSprinting"));
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        StepShift(false, 0.016f);
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        // Release frame delta crossing 0.18s (e.g. slow frame: 0.15s held + 0.10s release) must not dodge.
        StepShift(true, 0.016f);
        StepShift(true, 0.15f);
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));
        StepShift(false, 0.10f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        // Many short frames adding up past 0.18s real time also sprint without dodging on release.
        StepShift(true, 0.016f);
        for (int i = 0; i < 12; i++) StepShift(true, 0.02f);
        Assert.IsTrue((bool)Get(atreus, "IsSprinting"));
        StepShift(false, 0.016f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));
    }

    [Test]
    public void PauseCooldownDisableFocusLossAndFDodgePreventStaleAndDoubleTriggers()
    {
        // Resumed while Shift is still held (after pause/hit-stop/inventory): release must not dodge.
        StepShift(true, 0.016f);
        StepShift(true, 0.05f, resumed: true);
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));
        StepShift(false, 0.01f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        // Resumed on the release frame itself (frames skipped while Shift was released) must not dodge.
        StepShift(true, 0.016f);
        StepShift(false, 0.016f, resumed: true);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        // Pause hit during Update (timeScale == 0) locks out pending tap until release.
        StepShift(true, 0.016f);
        Time.timeScale = 0f;
        Call(atreus, "Update");
        Time.timeScale = 1f;
        StepShift(true, 0.02f);
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));
        StepShift(false, 0.01f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        // Pause active on the release frame itself must not dodge.
        StepShift(true, 0.016f);
        Time.timeScale = 0f;
        StepShift(false, 0.016f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));
        Time.timeScale = 1f;

        // Pressed during dodge/cooldown lock, released right after unlock.
        StepShift(true, 0.016f, dodgeBlocked: true);
        StepShift(true, 0.04f, dodgeBlocked: false);
        StepShift(false, 0.02f, dodgeBlocked: false);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        // Armed before dodge/cooldown lock, blocked mid-hold, released after unlock.
        StepShift(true, 0.016f);
        StepShift(true, 0.04f, dodgeBlocked: true);
        StepShift(false, 0.02f, dodgeBlocked: false);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        // Armed before CancelCombat / OnDisable.
        StepShift(true, 0.016f);
        Call(atreus, "OnDisable");
        StepShift(true, 0.02f);
        StepShift(false, 0.02f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        // Focus loss while sprinting cancels sprint immediately and blocks re-sprint/dodge until release.
        StepShift(true, 0.016f);
        StepShift(true, 0.20f);
        Assert.IsTrue((bool)Get(atreus, "IsSprinting"));
        Call(atreus, "OnApplicationFocus", false);
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));
        StepShift(true, 0.02f);
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));
        StepShift(false, 0.02f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        // Armed before OnApplicationFocus(false).
        StepShift(true, 0.016f);
        Call(atreus, "OnApplicationFocus", false);
        StepShift(false, 0.02f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        // F dodge while Shift tap is armed must not double-trigger when Shift is released.
        StepShift(true, 0.016f);
        Call(atreus, "TryDodge");
        Assert.IsTrue((bool)Get(atreus, "IsDodging"));
        Assert.IsFalse((bool)Get(atreus, "shiftDodgeArmed"));
        ClearDodgeState();
        StepShift(false, 0.02f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));
        Assert.AreEqual(-1f, (float)Get(atreus, "dodgeEnd"), 0.0001f);

        // Fresh tap after release works normally.
        StepShift(true, 0.016f);
        StepShift(false, 0.05f);
        Assert.IsTrue((bool)Get(atreus, "IsDodging"));
    }

    [Test]
    public void DodgeArtOverridesAnimatorInLateUpdateAndRestoresOnExitAttackAndDisable()
    {
        Vector3 leftFacing = new Vector3(-2f, 2f, 1f);
        Color flickerTint = new Color(1f, 0.62f, 0.45f, 0.65f);
        host.transform.localScale = leftFacing;
        sr.color = flickerTint;
        sr.enabled = true;

        Call(atreus, "LateUpdate");
        Assert.AreSame(liveA, sr.sprite);
        Assert.AreSame(liveA, Get(atreus, "PoseSprite"));

        // Actual evade shows dodge art while preserving PoseSprite, facing, color and enabled state.
        Set(atreus, "dodgeEnd", Time.time + 0.5f);
        Set(atreus, "invulnerableUntil", Time.time + 0.6f);
        Call(atreus, "LateUpdate");
        Assert.AreSame(dodgeArt, sr.sprite);
        Assert.AreSame(liveA, Get(atreus, "PoseSprite"));
        Assert.AreEqual(leftFacing, host.transform.localScale);
        Assert.AreEqual(flickerTint, sr.color);
        Assert.IsTrue(sr.enabled);

        // Animator writes a newer frame mid-dodge; LateUpdate tracks it and keeps dodge art overlaid.
        sr.sprite = liveB;
        Call(atreus, "LateUpdate");
        Assert.AreSame(dodgeArt, sr.sprite);
        Assert.AreSame(liveB, Get(atreus, "PoseSprite"));

        // Leaving dodge (while invulnerability tail remains) restores the latest live frame.
        Set(atreus, "dodgeEnd", Time.time - 0.01f);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));
        Assert.IsTrue((bool)Get(atreus, "IsDodgeInvulnerable"));
        Call(atreus, "LateUpdate");
        Assert.AreSame(liveB, sr.sprite);
        Assert.AreSame(liveB, Get(atreus, "PoseSprite"));

        // Attack started mid-dodge shows live frames, never dodge art.
        Set(atreus, "dodgeEnd", Time.time + 0.5f);
        Call(atreus, "LateUpdate");
        Assert.AreSame(dodgeArt, sr.sprite);
        Set(atreus, "isAttacking", true);
        Call(atreus, "LateUpdate");
        Assert.AreSame(liveB, sr.sprite);
        Set(atreus, "isAttacking", false);

        // OnDisable mid-dodge restores the live frame immediately.
        Call(atreus, "LateUpdate");
        Assert.AreSame(dodgeArt, sr.sprite);
        Call(atreus, "OnDisable");
        Assert.AreSame(liveB, sr.sprite);
        Assert.AreSame(liveB, Get(atreus, "PoseSprite"));

        // CancelCombat mid-dodge restores the live frame immediately.
        Set(atreus, "dodgeEnd", Time.time + 0.5f);
        Call(atreus, "LateUpdate");
        Assert.AreSame(dodgeArt, sr.sprite);
        Call(atreus, "CancelCombat");
        Assert.AreSame(liveB, sr.sprite);
        Assert.AreSame(liveB, Get(atreus, "PoseSprite"));

        // Missing dodge art leaves live frame untouched.
        Set(atreus, "dodgeArt", null);
        Set(atreus, "dodgeEnd", Time.time + 0.5f);
        Call(atreus, "LateUpdate");
        Assert.AreSame(liveB, sr.sprite);
    }
}
