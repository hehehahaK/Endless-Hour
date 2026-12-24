using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class AtreusClipsRegressionTests
{
    private Animator anim;
    private SpriteRenderer sr;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
        var player = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Type.GetType("Atreus5, Assembly-CSharp", true));
        Assert.IsNotNull(player);
        player.enabled = false; // keeps Update from overwriting the parameters set here
        anim = player.GetComponent<Animator>();
        sr = player.GetComponent<SpriteRenderer>();
    }

    private void Drive(bool grounded, float speed, float height, bool running, bool attacking)
    {
        anim.SetBool("Grounded", grounded);
        anim.SetFloat("Speed", speed);
        anim.SetFloat("Height", height);
        anim.SetBool("IsRunning", running);
        anim.SetBool("isAttacking", attacking);
    }

    private void Settle()
    {
        for (int i = 0; i < 3; i++) anim.Update(0.02f);
    }

    [TestCase("Atreusidle6", true, 0f, 0f, false, false)]
    [TestCase("Atreuswalking6", true, 5f, 0f, false, false)]
    [TestCase("Atreusrunning6", true, 10f, 0f, true, false)]
    [TestCase("Blend Tree", false, 0f, 5f, false, false)]
    [TestCase("AtreusAttacks16", true, 0f, 0f, false, true)]
    [TestCase("Atreusairattack6", false, 0f, 0f, false, true)]
    public void ClipAnimatesWithoutBlankFrames(string state, bool grounded, float speed, float height,
        bool running, bool attacking)
    {
        Drive(grounded, speed, height, running, attacking);
        var seen = new HashSet<Sprite>();
        const int samples = 4000;
        for (int i = 0; i < samples; i++)
        {
            anim.Play(state, 0, (i + 0.5f) / samples);
            anim.Update(0f);
            Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName(state), state);
            Assert.IsNotNull(sr.sprite, state);
            seen.Add(sr.sprite);
        }
        Assert.Greater(seen.Count, 1, state + " is frozen on one pose.");
    }

    [TestCase("AtreusAttacks16")]
    [TestCase("Atreusairattack6")]
    public void SwingClipRunsOnceAndCarriesItsHitEvent(string name)
    {
        AnimationClip clip = anim.runtimeAnimatorController.animationClips.Single(c => c.name == name);
        Assert.IsFalse(clip.isLooping);
        Assert.AreEqual(1, clip.events.Count(e => e.functionName == "OnAttackConnect"));
    }

    [Test]
    public void ControllerHasNoGaitScalingAndKeepsRestoredFallState()
    {
        CollectionAssert.DoesNotContain(anim.parameters.Select(p => p.name).ToArray(), "GaitRate");
        // Nothing transitions into this state; airborne rise and fall come from the Height blend.
        Assert.IsTrue(anim.HasState(0, Animator.StringToHash("Base Layer.Atreusfalling6")));
    }

    [Test]
    public void RiseAndFallShareOneAirStateAndLandingRuns()
    {
        Drive(true, 0f, 0f, false, false);
        anim.Play("Atreusidle6", 0, 0f);
        anim.Update(0f);

        Drive(false, 0f, 8f, false, false);
        Settle();
        anim.Update(0.3f);
        AnimatorStateInfo rising = anim.GetCurrentAnimatorStateInfo(0);
        Assert.IsTrue(rising.IsName("Blend Tree"));

        Drive(false, 0f, -5f, false, false);
        Settle();
        AnimatorStateInfo falling = anim.GetCurrentAnimatorStateInfo(0);
        Assert.IsTrue(falling.IsName("Blend Tree"));
        Assert.Greater(falling.normalizedTime, rising.normalizedTime, "The apex must not restart the air clip.");

        Drive(true, 10f, 0f, true, false);
        Settle();
        Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName("Atreusrunning6"));
    }
}
