using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class GaitSpeedRegressionTests
{
    [UnityTest]
    public IEnumerator WalkPlaysAtItsOwnRateAtAnyVelocity()
    {
        yield return CheckGait("Atreuswalking6", 1f);
    }

    [UnityTest]
    public IEnumerator RunPlaysAtItsOwnRateAtAnyVelocity()
    {
        yield return CheckGait("Atreusrunning6", 2f);
    }

    // Drives the same velocity-to-Animator path as gameplay, including during braking.
    private static IEnumerator CheckGait(string state, float sprintMultiplier)
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
        var type = Type.GetType("Atreus5, Assembly-CSharp", true);
        var player = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(type);
        Assert.IsNotNull(player);
        player.enabled = false; // keeps Update from overwriting the parameters set here
        var anim = player.GetComponent<Animator>();
        float speed = (float)type.GetField("moveSpeed").GetValue(player) * sprintMultiplier;

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        type.GetField("grounded").SetValue(player, true);
        type.GetField("sprinting", flags).SetValue(player, sprintMultiplier > 1f);
        var updateAnimator = type.GetMethod("UpdateAnimator", flags);
        var body = player.GetComponent<Rigidbody2D>();

        float fullSpeedAdvance = 0f;
        foreach (float ratio in new[] { 1f, .5f, -.75f, 1.25f })
        {
            body.velocity = Vector2.right * (speed * ratio);
            updateAnimator.Invoke(player, null);
            for (int i = 0; i < 3; i++) anim.Update(0.02f);
            Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName(state), state + " at " + ratio);
            anim.Play(state, 0, 0f);
            anim.Update(0f);
            anim.Update(0.1f);
            float advance = anim.GetCurrentAnimatorStateInfo(0).normalizedTime;
            if (ratio == 1f) fullSpeedAdvance = advance;
            Assert.Greater(advance, 0f, state);
            Assert.AreEqual(fullSpeedAdvance, advance, 0.001f, "Playback must not scale with velocity.");
        }

        body.velocity = Vector2.zero;
        updateAnimator.Invoke(player, null);
        for (int i = 0; i < 3; i++) anim.Update(0.02f);
        Assert.IsTrue(anim.GetCurrentAnimatorStateInfo(0).IsName("Atreusidle6"), "Stopping must leave " + state);
    }
}
