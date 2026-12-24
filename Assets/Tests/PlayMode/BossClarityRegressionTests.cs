using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class BossClarityRegressionTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private MonoBehaviour boss;
    private Transform player;

    private static Type Script(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }
    private static object Get(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, Flags);
        if (field != null) return field.GetValue(target);
        return target.GetType().GetProperty(name, Flags).GetValue(target, null);
    }
    private static void Set(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, Flags);
        if (field != null) field.SetValue(target, value);
        else target.GetType().GetProperty(name, Flags).SetValue(target, value, null);
    }
    private static object Call(object target, string name, params object[] args)
    {
        return target.GetType().GetMethod(name, Flags).Invoke(target, args);
    }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
        boss = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
        Assert.IsNotNull(boss);
        player = (Transform)Get(boss, "player");
        boss.enabled = false;
        ((MonoBehaviour)Get(boss, "stateMachine")).enabled = false;
        Call(boss, "CancelAttacks");
        ((MonoBehaviour)player.GetComponent(Script("PlayerSuperclass"))).enabled = false;
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        if (boss != null) Call(boss, "CancelAttacks");
        yield return null;
    }

    [Test]
    public void OutOfReachCounterPressDoesNotSpendTheAttempt()
    {
        var echo = Script("ChronovarEcho").GetMethod("CreateStrike").Invoke(null, new object[] { boss, 2f });
        Vector3 inside = player.position;
        player.position = inside + Vector3.right * 30f;
        Physics2D.SyncTransforms();
        Call(echo, "TryReflect");
        Assert.IsFalse((bool)Get(echo, "attempted"));

        player.position = inside;
        Physics2D.SyncTransforms();
        Call(echo, "TryReflect"); // early but in reach: commits
        Assert.IsTrue((bool)Get(echo, "attempted"));
    }

    [UnityTest]
    public IEnumerator BreathWarningLocksTheAimUsedByTheFlame()
    {
        var breath = (MonoBehaviour)Get(boss, "fireBreath");
        var collider = (PolygonCollider2D)Get(breath, "breathCollider");
        player.position = boss.transform.position + Vector3.left * 12f;
        Physics2D.SyncTransforms();
        Call(boss, "FacePlayer");
        Call(breath, "LockAim");
        var warning = (LineRenderer)Get(breath, "warning");
        Assert.IsTrue(warning.enabled);
        Assert.IsFalse(collider.enabled, "The warning must not damage.");
        Quaternion aim = breath.transform.rotation;
        Vector2[] outline = collider.GetPath(0);
        Assert.AreEqual(outline.Length, warning.positionCount);
        for (int i = 0; i < outline.Length; i++)
            Assert.Less(Vector2.Distance(outline[i], warning.GetPosition(i)), 0.001f);

        player.position = boss.transform.position + Vector3.right * 12f;
        Physics2D.SyncTransforms();
        yield return null;
        Call(breath, "ActivateBreath");
        Assert.Less(Quaternion.Angle(aim, breath.transform.rotation), 0.01f, "Aim must not follow the player.");
        Assert.IsTrue(collider.enabled);
        Assert.IsFalse(warning.enabled);

        Call(breath, "LockAim");
        Call(boss, "CancelAttacks");
        Assert.IsFalse(warning.enabled, "Cancelling must clear a pending warning.");
    }

    [Test]
    public void RecenterAndRetryRestoreAutomaticFraming()
    {
        var zoom = Camera.main.GetComponent(Script("CameraZoom"));
        var arena = Get(zoom, "Arena");
        Assert.IsNotNull(arena);

        Set(arena, "ManualZoom", true);
        Call(zoom, "ResetFraming");
        Assert.IsFalse((bool)Get(arena, "ManualZoom"));

        Set(arena, "ManualZoom", true);
        Call(boss, "ResetEncounter");
        Assert.IsFalse((bool)Get(arena, "ManualZoom"));
    }

    [UnityTest]
    public IEnumerator HazardTicksDoNotShareTheImpactSource()
    {
        yield return null;
        var sound = boss.GetComponent(Script("ChronovarSound"));
        Assert.IsNotNull(Get(sound, "ticker"));
        Assert.AreNotSame(Get(sound, "body"), Get(sound, "ticker"));
    }
}
