using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class CharacterVisualsTests
{
    static Type Script(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    static void Call(Component target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Invoke(target, args);

    static Vector4 Pose(SpriteRenderer sr)
    {
        var block = new MaterialPropertyBlock();
        sr.GetPropertyBlock(block);
        return block.GetVector("_VisualPose");
    }

    static void CheckArt(SpriteRenderer sr)
    {
        Assert.IsNotNull(sr.sprite);
        // Size and PPU differ per painting; only the foot pivot and filtering are shared.
        Assert.That(sr.sprite.pivot.y / sr.sprite.rect.height, Is.InRange(0f, .3f), sr.sprite.name);
        Assert.AreEqual(FilterMode.Bilinear, sr.sprite.texture.filterMode, sr.sprite.name);
    }

    // Compare the same camera with and without the player so an opaque foreground
    // layer or a missing shader cannot pass just because the sprite is assigned.
    static void CheckCamera(SpriteRenderer sr, string pose)
    {
        var camera = Camera.main;
        Assert.IsTrue(sr.enabled);
        var previous = RenderTexture.active;
        var original = camera.targetTexture;
        var target = RenderTexture.GetTemporary(960, 540, 24);
        var pixels = new Texture2D(960, 540, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            var foot = camera.WorldToViewportPoint(sr.transform.position);
            Assert.That(foot.x, Is.InRange(.01f, .99f));
            Assert.That(foot.y, Is.InRange(.01f, .99f));
            sr.enabled = false;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            var background = pixels.GetPixels32();
            sr.enabled = true;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            var visible = pixels.GetPixels32();
            int changed = 0;
            for (int i = 0; i < visible.Length; i++)
                if (Math.Abs(visible[i].r - background[i].r) + Math.Abs(visible[i].g - background[i].g)
                    + Math.Abs(visible[i].b - background[i].b) > 35) changed++;
            Assert.Greater(changed, 300, pose + " obscured in " + sr.gameObject.scene.name);
            if (System.IO.Directory.Exists("Logs/HourArt"))
                System.IO.File.WriteAllBytes("Logs/HourArt/" + sr.gameObject.scene.name + "-" + pose + ".png", pixels.EncodeToPNG());
        }
        finally
        {
            sr.enabled = true;
            camera.targetTexture = original;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
        }
    }

    // Same frame, same pose. Read back the player layer to distinguish a real
    // flash from a property block that the active shader ignores.
    static int BrightPixels(SpriteRenderer sr)
    {
        var go = new GameObject("Flash probe");
        var camera = go.AddComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true;
        camera.orthographicSize = 3;
        camera.transform.position = sr.bounds.center - Vector3.forward * 10;
        camera.cullingMask = 1 << sr.gameObject.layer;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(128, 128, 16);
        var pixels = new Texture2D(128, 128, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
            return pixels.GetPixels32().Count(c => c.r > 190 && c.g > 160);
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
            Object.Destroy(go);
        }
    }

    [TearDown]
    public void RestoreTime() => Time.timeScale = 1f;

    [UnityTest] public IEnumerator FirstLoop() => Check("LV5Scene1Final");
    [UnityTest] public IEnumerator SecondLoop() => Check("LV5SceneFight");
    [UnityTest] public IEnumerator ThirdLoop() => Check("LV5SceneFight2");

    IEnumerator Check(string scene)
    {
        Time.timeScale = 1;
        yield return SceneManager.LoadSceneAsync(scene);
        yield return null;
        var boss = (Behaviour)Object.FindObjectOfType(Script("Chronovar"));
        boss.enabled = false;
        ((Behaviour)boss.GetComponent(Script("ChronovarStateMachine"))).enabled = false;
        float timeout = Time.realtimeSinceStartup + 7f;
        while (Time.timeScale == 0 && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.Greater(Time.timeScale, 0f);
        var player = (Behaviour)Object.FindObjectOfType(Script("Atreus5"));
        var fx = player.GetComponent(Script("CharacterVisuals"));
        Assert.IsNotNull(fx);
        var body = player.GetComponent<Rigidbody2D>();
        var sr = player.GetComponent<SpriteRenderer>();
        var anim = player.GetComponent<Animator>();
        Assert.AreEqual("Atreus5Reforged", anim.runtimeAnimatorController.name);
        var dust = GameObject.Find("AtreusFootFX(Clone)").GetComponent<ParticleSystem>();
        var shadow = dust.GetComponentInChildren<SpriteRenderer>();
        Assert.IsNotNull(shadow.sprite);
        Assert.AreEqual("Endless Hour/Atreus Rim", sr.sharedMaterial.shader.name);
        Assert.IsTrue(sr.sharedMaterial.HasProperty("_VisualPose"));
        timeout = Time.realtimeSinceStartup + 4f;
        while (!shadow.enabled && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsTrue(shadow.enabled, "No foot contact in " + scene);
        yield return new WaitForSeconds(.2f);
        CheckArt(sr);
        StringAssert.StartsWith("Idle", sr.sprite.name);
        CheckCamera(sr, "ground");
        Call(player, "SetFacing", -Mathf.Sign(player.transform.localScale.x));
        CheckCamera(sr, "turn");
        Call(player, "SetFacing", -Mathf.Sign(player.transform.localScale.x));
        Assert.AreEqual(0, Pose(sr).z);
        var scale = player.transform.localScale;
        var box = player.GetComponent<BoxCollider2D>();
        var size = box.size;

        dust.Clear();
        Call(player, "Move", 0f, true, true, .02f);
        Call(player, "UpdateAnimator");
        Assert.IsFalse(anim.GetBool("Grounded"));
        Assert.AreEqual(3, dust.particleCount);
        yield return null;
        Assert.Greater(Pose(sr).x, 0f);
        Assert.IsFalse(shadow.enabled);
        CheckArt(sr);
        StringAssert.StartsWith("Jump", sr.sprite.name);
        CheckCamera(sr, "jump");
        timeout = Time.realtimeSinceStartup + 3f;
        while (!shadow.enabled && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsTrue(shadow.enabled);
        Assert.Less(Pose(sr).x, 0f);
        Assert.GreaterOrEqual(dust.particleCount, 2);
        Assert.AreEqual(scale, player.transform.localScale);
        Assert.AreEqual(size, box.size);

        foreach (string gait in new[] { "Atreuswalking6", "Atreusrunning6" })
        {
            yield return new WaitForSeconds(.2f);
            bool run = gait == "Atreusrunning6";
            body.velocity = new Vector2(run ? 10 : 5, 0);
            anim.SetBool("Grounded", true);
            anim.SetBool("IsRunning", run);
            anim.SetFloat("Speed", body.velocity.x);
            anim.Play(gait, 0, .1f);
            anim.Update(0);
            var first = sr.sprite;
            anim.Play(gait, 0, .6f);
            anim.Update(0);
            Assert.AreNotSame(first, sr.sprite, gait + " is frozen on one pose.");
            CheckArt(sr);
            StringAssert.StartsWith(run ? "Run" : "Walk", sr.sprite.name);
            CheckCamera(sr, run ? "run" : "walk");
            // The restored gait clips carry no Footstep events, so playing them raises no dust.
            Assert.IsEmpty(anim.runtimeAnimatorController.animationClips.Single(c => c.name == gait).events);
            dust.Clear();
            anim.Update(.5f);
            Assert.AreEqual(0, dust.particleCount, gait);
            body.velocity = Vector2.zero;
        }

        int baseline = BrightPixels(sr);
        Call(player, "TakeDamage", 1);
        Call(fx, "LateUpdate");
        Assert.Greater(Pose(sr).z, .5f);
        Assert.Greater(BrightPixels(sr), baseline + 100);
        yield return new WaitForSecondsRealtime(.15f);
        Assert.AreEqual(0f, Pose(sr).z);
        Call(player, "TakeDamage", 1);
        Call(fx, "LateUpdate");
        Assert.AreEqual(0f, Pose(sr).z, "Immune hit flashed again");

        Call(player, "TryDodge");
        yield return null;
        Assert.Less(Pose(sr).x, 0);
        CheckArt(sr);
        var dodgeArt = Resources.Load<Sprite>("Level5Art/Atreus-dodge");
        Assert.IsNotNull(dodgeArt);
        Assert.AreSame(dodgeArt, sr.sprite);
        Assert.AreNotSame(dodgeArt, player.GetType().GetProperty("PoseSprite").GetValue(player),
            "Echoes must record the animator frame, not the dodge painting.");
        CheckCamera(sr, "dodge");
        var ghosts = Object.FindObjectsOfType<SpriteRenderer>().Where(s => s.name == "Time trail" && s.enabled).ToArray();
        Assert.IsNotEmpty(ghosts);
        Assert.IsTrue(ghosts.All(s => s.color.a > 0 && s.color.a <= .201f));
        yield return new WaitForSeconds(.4f);
        Assert.IsTrue(ghosts.All(s => !s.enabled));
        Assert.AreNotSame(dodgeArt, sr.sprite, "Dodge painting stuck after the dodge.");

        var slash = (GameObject)player.GetType().GetField("slashVFX").GetValue(player);
        Assert.IsNotNull(slash);
        Assert.IsFalse(slash.activeSelf);
        Call(player, "Attack");
        timeout = Time.realtimeSinceStartup + 2f;
        while (!slash.activeSelf && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsTrue(slash.activeSelf, "No slash in the strike window.");
        CheckArt(sr);
        StringAssert.StartsWith("Attack", sr.sprite.name);
        CheckCamera(sr, "strike");
        Assert.IsFalse(Object.FindObjectsOfType<SpriteRenderer>().Any(s => s.name == "Time trail" && s.enabled));
        Assert.AreEqual(Vector4.zero, Pose(sr));
        timeout = Time.realtimeSinceStartup + 2f;
        while (slash.activeSelf && Time.realtimeSinceStartup < timeout) yield return null;
        Assert.IsFalse(slash.activeSelf, "Slash outlived the strike.");
    }
}
