using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class Atreus5AttackTransitionTests
{
    private MonoBehaviour boss;
    private MonoBehaviour player;
    private Animator anim;
    private Rigidbody2D playerBody;

    private static Type Script(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    private static object Get(object target, string name)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        FieldInfo field = target.GetType().GetField(name, flags);
        return field != null ? field.GetValue(target) : target.GetType().GetProperty(name, flags).GetValue(target, null);
    }
    private static void Set(object target, string name, object value)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        target.GetType().GetField(name, flags).SetValue(target, value);
    }
    private static object Call(object target, string name, params object[] args)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        return target.GetType().GetMethod(name, flags).Invoke(target, args);
    }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
        boss = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
        player = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Atreus5"));
        Assert.IsNotNull(boss);
        Assert.IsNotNull(player);
        anim = player.GetComponent<Animator>();
        playerBody = player.GetComponent<Rigidbody2D>();
        Assert.IsNotNull(anim);
        Assert.IsNotNull(playerBody);

        // Keep boss stationary so only Atreus's real Animator, physics and hitbox run.
        boss.enabled = false;
        ((Behaviour)boss.GetComponent(Script("ChronovarStateMachine"))).enabled = false;
        boss.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
        playerBody.constraints = RigidbodyConstraints2D.FreezeRotation;
        player.enabled = true;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        yield return null;
    }

    private float FindFloorY()
    {
        LayerMask ground = (LayerMask)Get(player, "whatIsGround");
        Transform groundCheck = (Transform)Get(player, "groundCheck");
        RaycastHit2D hit = Physics2D.Raycast(groundCheck.position + Vector3.up * 2f, Vector2.down, 20f, ground);
        Assert.IsNotNull(hit.collider, "LV5SceneFight needs a ground collider beneath Atreus.");
        return hit.point.y;
    }

    [UnityTest]
    public IEnumerator AirAttackLandingMidSwingKeepsAirClipAndHitsOnce()
    {
        float floorY = FindFloorY();
        Transform groundCheck = (Transform)Get(player, "groundCheck");
        float checkOffsetY = player.transform.position.y - groundCheck.position.y;
        float radius = (float)Get(player, "groundCheckRadius");

        // Start clearly airborne so FixedUpdate sets grounded = false, then fall onto the floor mid-swing.
        player.transform.position = new Vector3(player.transform.position.x, floorY + checkOffsetY + radius + 0.35f, 0f);
        playerBody.velocity = new Vector2(0f, -5f);
        Physics2D.SyncTransforms();
        yield return new WaitForFixedUpdate();
        Assert.IsFalse((bool)Get(player, "grounded"), "Precondition: Atreus must start airborne.");

        var blade = player.GetComponentInChildren(Script("attackhitbox6")).GetComponent<Collider2D>();
        Physics2D.IgnoreCollision(player.GetComponent<Collider2D>(), boss.GetComponent<Collider2D>(), true);
        boss.transform.position += blade.bounds.center - boss.GetComponent<Collider2D>().bounds.center + Vector3.down * 0.25f;
        Physics2D.SyncTransforms();

        int startHealth = (int)Get(boss, "currentHealth");
        int damage = (int)Get(player, "AttackDamage");

        Call(player, "Attack");
        Assert.IsTrue((bool)Get(player, "isAttacking"));

        bool sawAir = false, landedMidSwing = false;
        float lastNormalized = -1f;
        float deadline = Time.realtimeSinceStartup + 2f;
        while ((bool)Get(player, "isAttacking") && Time.realtimeSinceStartup < deadline)
        {
            if ((bool)Get(player, "grounded")) landedMidSwing = true;
            AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(0);
            Assert.IsFalse(info.IsName("AtreusAttacks16"), "Landing mid-air-swing switched to the ground attack clip.");
            if (info.IsName("Atreusairattack6"))
            {
                sawAir = true;
                Assert.GreaterOrEqual(info.normalizedTime + 0.001f, lastNormalized, "Air attack restarted mid-swing.");
                lastNormalized = info.normalizedTime;
            }
            yield return null;
        }

        Assert.IsFalse((bool)Get(player, "isAttacking"), "Swing did not finish.");
        Assert.IsTrue(sawAir, "Never entered Atreusairattack6.");
        Assert.IsTrue(landedMidSwing, "Physics did not land Atreus during the swing.");
        Assert.IsTrue(anim.GetBool("Grounded"), "Animator Grounded did not sync back to real grounded on exit.");
        Assert.AreEqual(startHealth - damage, Get(boss, "currentHealth"), "Air attack must connect exactly once.");
    }

    [UnityTest]
    public IEnumerator GroundAttackLeavingGroundMidSwingKeepsGroundClipAndHitsOnce()
    {
        float floorY = FindFloorY();
        Transform groundCheck = (Transform)Get(player, "groundCheck");
        float checkOffsetY = player.transform.position.y - groundCheck.position.y;

        player.transform.position = new Vector3(player.transform.position.x, floorY + checkOffsetY, 0f);
        playerBody.velocity = Vector2.zero;
        Physics2D.SyncTransforms();
        yield return new WaitForFixedUpdate();
        Assert.IsTrue((bool)Get(player, "grounded"), "Precondition: Atreus must start grounded.");

        var blade = player.GetComponentInChildren(Script("attackhitbox6")).GetComponent<Collider2D>();
        Physics2D.IgnoreCollision(player.GetComponent<Collider2D>(), boss.GetComponent<Collider2D>(), true);
        boss.transform.position += blade.bounds.center - boss.GetComponent<Collider2D>().bounds.center + Vector3.up * 0.25f;
        Physics2D.SyncTransforms();

        int startHealth = (int)Get(boss, "currentHealth");
        int damage = (int)Get(player, "AttackDamage");

        Call(player, "Attack");
        Assert.IsTrue((bool)Get(player, "isAttacking"));

        bool sawGround = false, leftGroundMidSwing = false, launched = false;
        float lastNormalized = -1f;
        float deadline = Time.realtimeSinceStartup + 2f;
        while ((bool)Get(player, "isAttacking") && Time.realtimeSinceStartup < deadline)
        {
            if (sawGround && !launched)
            {
                playerBody.velocity = new Vector2(0f, 7f);
                launched = true;
            }
            if (!(bool)Get(player, "grounded")) leftGroundMidSwing = true;
            AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(0);
            Assert.IsFalse(info.IsName("Atreusairattack6"), "Leaving ground mid-swing switched to the air attack clip.");
            if (info.IsName("AtreusAttacks16"))
            {
                sawGround = true;
                Assert.GreaterOrEqual(info.normalizedTime + 0.001f, lastNormalized, "Ground attack restarted mid-swing.");
                lastNormalized = info.normalizedTime;
            }
            yield return null;
        }

        Assert.IsFalse((bool)Get(player, "isAttacking"), "Swing did not finish.");
        Assert.IsTrue(sawGround, "Never entered AtreusAttacks16.");
        Assert.IsTrue(leftGroundMidSwing, "Physics did not leave the ground during the swing.");
        Assert.IsFalse(anim.GetBool("Grounded"), "Animator Grounded did not sync back to real grounded on exit.");
        Assert.AreEqual(startHealth - damage, Get(boss, "currentHealth"), "Ground attack must connect exactly once.");
    }

    [Test]
    public void ExtendedAttackWindowMatchesPreExtensionRealSeconds()
    {
        Set(player, "isAttacking", true);
        AnimationClip groundClip = anim.runtimeAnimatorController.animationClips.Single(c => c.name == "AtreusAttacks16");
        AnimationClip airClip = anim.runtimeAnimatorController.animationClips.Single(c => c.name == "Atreusairattack6");

        AssertStrikeAt("AtreusAttacks16", groundClip, 0.11f, false);
        AssertStrikeAt("AtreusAttacks16", groundClip, 0.13f, true);
        AssertStrikeAt("AtreusAttacks16", groundClip, 0.20f, true);
        AssertStrikeAt("AtreusAttacks16", groundClip, 0.22f, false);
        if (groundClip.length >= 0.30f) AssertStrikeAt("AtreusAttacks16", groundClip, 0.30f, false);

        AssertStrikeAt("Atreusairattack6", airClip, 0.13f, false);
        AssertStrikeAt("Atreusairattack6", airClip, 0.15f, true);
        AssertStrikeAt("Atreusairattack6", airClip, 0.24f, true);
        AssertStrikeAt("Atreusairattack6", airClip, 0.26f, false);
        if (airClip.length >= 0.30f) AssertStrikeAt("Atreusairattack6", airClip, 0.30f, false);
    }

    [Test]
    public void IdleStaysPlantedAndCanBeInterrupted()
    {
        SpriteRenderer sr = player.GetComponent<SpriteRenderer>();
        Assert.IsNotNull(sr, "Atreus5 needs a SpriteRenderer.");

        anim.SetFloat("Speed", 0f);
        anim.SetFloat("Height", 0f);
        anim.SetBool("Grounded", true);
        anim.SetBool("IsRunning", false);
        anim.SetBool("isAttacking", false);
        anim.Play("Atreusidle6", 0, 0f);
        anim.Update(0f);

        AnimatorStateInfo state = anim.GetCurrentAnimatorStateInfo(0);
        Assert.IsTrue(state.IsName("Atreusidle6"), "Animator did not enter Atreusidle6 at rest.");

        AnimatorClipInfo[] clips = anim.GetCurrentAnimatorClipInfo(0);
        Assert.Greater(clips.Length, 0, "Atreusidle6 has no active animation clip.");
        AnimationClip idleClip = clips[0].clip;
        Assert.IsNotNull(idleClip, "Atreusidle6 animation clip is null.");
        Assert.GreaterOrEqual(idleClip.length, 15f, "Imported idle clip must last at least 15 seconds.");

        Assert.IsNotNull(sr.sprite, "Atreusidle6 sprite was null at 0s.");
        float baselineMinY = sr.bounds.min.y;
        float lastNormalized = state.normalizedTime;

        const float step = 0.5f;
        for (float t = step; t <= 3f; t += step)
        {
            anim.Update(step);
            state = anim.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(state.IsName("Atreusidle6"), $"Animator left Atreusidle6 at {t:F2}s while at rest.");
            Assert.Greater(state.normalizedTime, lastNormalized, $"Atreusidle6 restarted or stalled at {t:F2}s.");
            Assert.Less(state.normalizedTime, 1f, $"Atreusidle6 restarted within the first 3s (at {t:F2}s).");
            Assert.IsNotNull(sr.sprite, $"Atreusidle6 sprite was null at {t:F2}s.");
            Assert.AreEqual(baselineMinY, sr.bounds.min.y, 0.05f, $"Feet pivot baseline shifted at {t:F2}s.");
            lastNormalized = state.normalizedTime;
        }

        float midTarget = idleClip.length * 0.5f;
        anim.Update(midTarget - 3f);
        state = anim.GetCurrentAnimatorStateInfo(0);
        Assert.IsTrue(state.IsName("Atreusidle6"), "Animator left Atreusidle6 at mid-idle while at rest.");
        Assert.Greater(state.normalizedTime, lastNormalized, "Atreusidle6 did not advance to mid-idle.");
        Assert.Less(state.normalizedTime, 1f, "Atreusidle6 wrapped before mid-idle.");
        Assert.IsNotNull(sr.sprite, "Atreusidle6 sprite was null at mid-idle.");
        Assert.AreEqual(baselineMinY, sr.bounds.min.y, 0.05f, "Feet pivot baseline shifted at mid-idle.");

        anim.SetFloat("Speed", 1f);
        anim.Update(0.02f);
        Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName("Atreuswalking6"),
            "Movement did not immediately interrupt Atreusidle6 mid-idle.");

        anim.SetFloat("Speed", 0f);
        anim.Play("Atreusidle6", 0, 0.5f);
        anim.Update(0f);
        Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName("Atreusidle6"),
            "Precondition: Animator must be in mid-idle before attack interrupt.");

        anim.SetBool("isAttacking", true);
        anim.Update(0.02f);
        Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName("AtreusAttacks16"),
            "Attack did not immediately interrupt Atreusidle6 mid-idle.");
    }

    private void AssertStrikeAt(string stateName, AnimationClip clip, float seconds, bool expected)
    {
        anim.Play(stateName, 0, seconds / clip.length);
        anim.Update(0f);
        Assert.AreEqual(expected, (bool)Call(player, "IsStrikeFrame"),
            $"{stateName} at {seconds:F3}s (clip length {clip.length:F3}s)");
    }
}
