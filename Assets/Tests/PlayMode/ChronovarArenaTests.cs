using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// These tests keep the player Rigidbody2D dynamic so arena boundaries and
// timed hazards are exercised through Unity's normal physics simulation.
public class ChronovarArenaTests
{
    private MonoBehaviour boss;
    private MonoBehaviour machine;
    private MonoBehaviour player;
    private Rigidbody2D playerBody;
    private Collider2D playerCollider;
    private Camera camera;
    private Component cameraFollow;
    private Component cameraZoom;
    private float originalAspect;

    private static Type Script(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }
    private static object Get(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field != null) return field.GetValue(target);
        return target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(target, null);
    }
    private static void Set(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(target, value);
    }
    private static object Call(object target, string name, params object[] args)
    {
        return target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(target, args);
    }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
        boss = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
        Assert.IsNotNull(boss);
        machine = (MonoBehaviour)Get(boss, "stateMachine");
        player = (MonoBehaviour)((Transform)Get(boss, "player")).GetComponent(Script("PlayerSuperclass"));
        playerBody = player.GetComponent<Rigidbody2D>();
        playerCollider = player.GetComponent<Collider2D>();
        Assert.IsNotNull(playerBody);
        Assert.IsNotNull(playerCollider);

        // Tests drive individual encounter routines. Keep Chronovar's state
        // machine from scheduling unrelated attacks while leaving its rigidbody
        // and colliders available to the dive routine's real movement.
        boss.enabled = false;
        machine.enabled = false;
        Call(boss, "CancelAttacks");
        player.enabled = false;

        camera = Camera.main;
        Assert.IsNotNull(camera);
        originalAspect = camera.aspect;
        camera.aspect = 4f / 3f;
        cameraFollow = camera.GetComponent(Script("CameraFollow"));
        cameraZoom = camera.GetComponent(Script("CameraZoom"));
        Assert.IsNotNull(cameraFollow);
        Assert.IsNotNull(cameraZoom);
        yield return new WaitForFixedUpdate();
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        if (camera != null) camera.aspect = originalAspect;
        if (boss != null) Call(boss, "CancelAttacks");
        yield return null;
    }

    [UnityTest]
    public IEnumerator PlayerCanWalkOnPhysicsToBothArenaEdgesAndCameraKeepsThePlayerVisibleAtFourByThreeMinimumZoom()
    {
        var arena = (Bounds)Get(cameraZoom, "ArenaBounds");
        Assert.IsTrue((bool)Get(cameraZoom, "IsLevelFiveArena"));
        boss.GetComponent<Rigidbody2D>().simulated = false;
        camera.orthographicSize = 6f;
        Set(cameraZoom, "TargetZoom", 6f);
        var followTarget = (Transform)Get(cameraFollow, "Target");
        Assert.AreSame(player.transform, followTarget);
        yield return SettlePlayerOnCurrentGround();

        foreach (float direction in new[] { -1f, 1f })
        {
            float wall = direction < 0f ? arena.min.x : arena.max.x;
            float targetX = wall - direction * playerCollider.bounds.extents.x;
            Vector2 position = playerBody.position;
            position.x = targetX - direction * 4f - (playerCollider.bounds.center.x - playerBody.position.x);
            playerBody.position = position;
            playerBody.velocity = Vector2.zero;
            Physics2D.SyncTransforms();
            // Continue driving into the wall well past the time needed to reach it.
            for (int tick = 0; tick < Mathf.CeilToInt(1.35f / Time.fixedDeltaTime); tick++)
            {
                playerBody.velocity = new Vector2(direction * 5f, playerBody.velocity.y);
                yield return new WaitForFixedUpdate();
            }
            playerBody.velocity = Vector2.zero;
            Assert.LessOrEqual(Mathf.Abs(playerCollider.bounds.center.x - targetX), 0.1f,
                "The physical arena wall should stop the player at its edge.");

            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.AreEqual(6f, camera.orthographicSize, 0.15f, "4:3 framing should retain the Level 5 minimum zoom.");
            Vector3 screen = camera.WorldToViewportPoint(playerCollider.bounds.center);
            Assert.That(screen.x, Is.InRange(0.03f, 0.97f),
                "The player should remain visible at either walkable edge.");
        }
    }

    [UnityTest]
    public IEnumerator StationaryDynamicPlayerDoesNotMoveWhileChronovarApproachesDiveWarning()
    {
        Phase(2);
        yield return SettlePlayerOnCurrentGround();
        Set(player, "isImmune", false);
        Set(player, "health", 100f);
        Vector2 start = playerBody.position;
        Assert.AreNotEqual(RigidbodyType2D.Static, playerBody.bodyType);
        Assert.AreNotEqual(RigidbodyType2D.Kinematic, playerBody.bodyType);
        playerBody.velocity = Vector2.zero;
        Physics2D.SyncTransforms();

        Vector2 ground = (Vector2)Call(boss, "GetGroundPoint", player.transform.position.x);
        boss.transform.position = new Vector3(start.x + 8f, ground.y + 4.4f, boss.transform.position.z);
        Physics2D.SyncTransforms();

        Coroutine dive = boss.StartCoroutine((IEnumerator)Call(boss, "DiveBombRoutine"));
        float deadline = Time.time + 8f;
        while (GameObject.Find("Lava Warning") == null && Time.time < deadline)
            yield return null;

        Assert.IsNotNull(GameObject.Find("Lava Warning"), "Chronovar should finish its hover approach and start the warning.");
        Assert.That(Vector2.Distance(playerBody.position, start), Is.LessThan(0.12f),
            "The boss must not shove a stationary, unrestrained player during its hover approach.");
        Assert.AreEqual(100f, Get(player, "health"));
        boss.StopCoroutine(dive);
        Call(boss, "CancelAttacks");
    }

    [UnityTest]
    public IEnumerator LavaOnlyDamagesAtTheEndOfWarningAndFallClocks()
    {
        Set(machine, "phase", 3);
        yield return SettlePlayerOnCurrentGround();
        Set(player, "isImmune", false);
        Set(player, "health", 100f);
        playerBody.velocity = Vector2.zero;

        Coroutine attack = boss.StartCoroutine((IEnumerator)Call(boss, "Phase3Attack1Routine"));
        float deadline = Time.time + 3f;
        while (GameObject.Find("Lava Warning") == null && Time.time < deadline)
            yield return null;
        GameObject marker = GameObject.Find("Lava Warning");
        Assert.IsNotNull(marker, "A ground warning should precede the lava projectile.");
        float warningStarted = Time.time;

        while (Time.time - warningStarted < 0.72f) yield return null;
        Assert.AreEqual(100f, Get(player, "health"), "The default 0.8 second warning must not damage early.");

        MonoBehaviour projectile = null;
        deadline = Time.time + 1f;
        while (projectile == null && Time.time < deadline)
        {
            projectile = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("LAVA"));
            if (projectile == null) yield return null;
        }
        Assert.IsNotNull(projectile, "The projectile should spawn after the warning clock expires.");
        Assert.IsFalse((bool)Get(projectile, "IsResolved"));
        Assert.AreEqual(100f, Get(player, "health"), "Spawning the projectile must not apply impact damage.");

        float impactDeadline = Time.time + 1.1f;
        while (!(bool)Get(projectile, "IsResolved") && Time.time < impactDeadline)
        {
            Assert.AreEqual(100f, Get(player, "health"), "No damage while the projectile is falling.");
            yield return null;
        }
        Assert.GreaterOrEqual(Time.time - warningStarted, 1.58f);
        Assert.IsTrue((bool)Get(projectile, "IsResolved"), "The 0.8 second fall should resolve at ground impact.");
        Assert.AreEqual(75f, Get(player, "health"));
        yield return attack;
    }

    private void Phase(int number)
    {
        Call(machine, "ChangeState", Get(machine, "phase" + number + "State"));
    }

    private IEnumerator SettlePlayerOnCurrentGround()
    {
        playerBody.velocity = Vector2.zero;
        LayerMask mask = (LayerMask)Get(player, "whatIsGround");
        float timeout = 2f;
        while (timeout > 0f)
        {
            if (playerCollider.IsTouchingLayers(mask) && Mathf.Abs(playerBody.velocity.y) < 0.01f)
                yield break;
            timeout -= Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }
        Assert.Fail("Player should settle on the LV5 arena floor before testing impacts.");
    }
}
