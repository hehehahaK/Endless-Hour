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

    private void StepShift(bool pressed, bool held, bool resumed = false)
    {
        Call(atreus, "UpdateShift", pressed, held, resumed);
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
        StepShift(false, false);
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
    public void ShiftDodgesOnThePressLikeFAndSprintsWhileHeld()
    {
        StepShift(true, true);
        Assert.IsTrue((bool)Get(atreus, "IsDodging"), "Shift must dodge on the press, as F does.");
        Assert.IsTrue((bool)Get(atreus, "IsDodgeInvulnerable"));

        // Holding sprints and never dodges again; neither does letting go.
        ClearDodgeState();
        StepShift(false, true);
        Assert.IsTrue((bool)Get(atreus, "IsSprinting"));
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));
        StepShift(false, false);
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        // The cooldown refuses Shift just as it refuses F, but the sprint still starts.
        Set(atreus, "nextDodgeTime", Time.time + 10f);
        StepShift(true, true);
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));
        Assert.IsTrue((bool)Get(atreus, "IsSprinting"));
    }

    [Test]
    public void ShiftHeldThroughAPauseOrFocusLossNeedsAFreshPress()
    {
        StepShift(false, true, resumed: true);
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));
        StepShift(false, true);
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));

        StepShift(true, true);
        Assert.IsTrue((bool)Get(atreus, "IsSprinting"));
        Call(atreus, "OnApplicationFocus", false);
        ClearDodgeState();
        StepShift(false, true);
        Assert.IsFalse((bool)Get(atreus, "IsSprinting"));
        Assert.IsFalse((bool)Get(atreus, "IsDodging"));

        // Pressed on the very frame play resumes: a real press, not a stale one.
        StepShift(true, true, resumed: true);
        Assert.IsTrue((bool)Get(atreus, "IsSprinting"));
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
