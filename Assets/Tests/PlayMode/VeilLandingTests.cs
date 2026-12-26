using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

// Landing dust, squash and contact shadow where the floor runs out. Most tests hand CharacterVisuals
// one frame of ground check and speed at a time. The last drops the real player onto a real bridge.
public class VeilLandingTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const int GroundLayer = 7;
    private const float Lip = 3f; // the staged floor ends this far to either side of Origin
    private static readonly Vector3 Origin = new Vector3(-500f, 500f, 0f); // clear of any loaded arena

    private readonly List<GameObject> spawned = new List<GameObject>();
    private MonoBehaviour player, visuals;
    private Rigidbody2D body;
    private ParticleSystem dust;
    private SpriteRenderer shadow;
    private BoxCollider2D ledge;

    private static Type Script(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    private static object Get(object target, string name) => target.GetType().GetField(name, Any).GetValue(target);
    private static void Set(object target, string name, object value) =>
        target.GetType().GetField(name, Any).SetValue(target, value);
    private static object Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, Any).Invoke(target, args);

    private float Squash
    {
        get
        {
            var block = new MaterialPropertyBlock();
            visuals.GetComponent<SpriteRenderer>().GetPropertyBlock(block);
            return block.GetVector("_VisualPose").x;
        }
    }

    private GameObject Spawn(string name)
    {
        var go = new GameObject(name);
        spawned.Add(go);
        return go;
    }

    private BoxCollider2D Tile(float centre)
    {
        GameObject tile = Spawn("Floor tile");
        tile.layer = GroundLayer;
        tile.transform.position = Origin + new Vector3(centre, -.5f, 0f);
        var box = tile.AddComponent<BoxCollider2D>();
        box.size = new Vector2(2f * Lip, 1f);
        return box;
    }

    private void Watch(Component actor)
    {
        player = (MonoBehaviour)actor.GetComponent(Script("Atreus5"));
        visuals = (MonoBehaviour)actor.GetComponent(Script("CharacterVisuals"));
        body = actor.GetComponent<Rigidbody2D>();
        dust = (ParticleSystem)Get(visuals, "dust");
        shadow = (SpriteRenderer)Get(visuals, "shadow");
        Set(visuals, "breathing", 0f); // leaves only the landing in the pose
    }

    private void Stage()
    {
        Time.timeScale = 1f;
        ledge = Tile(0f);

        GameObject effects = Spawn("Foot effects");
        ParticleSystem.EmissionModule emission = effects.AddComponent<ParticleSystem>().emission;
        emission.enabled = false;
        new GameObject("Contact shadow", typeof(SpriteRenderer)).transform.SetParent(effects.transform, false);

        GameObject host = Spawn("Veil landing host");
        host.SetActive(false); // Awake clones the effects, so they are assigned first
        host.AddComponent<SpriteRenderer>();
        var rb = host.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        var atreus = (Behaviour)host.AddComponent(Script("Atreus5"));
        atreus.enabled = false; // the tests decide what its ground check reports
        Set(atreus, "rb", rb);
        Set(atreus, "whatIsGround", (LayerMask)(1 << GroundLayer));
        Set(host.AddComponent(Script("CharacterVisuals")), "footEffects", effects.GetComponent<ParticleSystem>());
        host.SetActive(true);
        Watch(host.transform);
        Physics2D.SyncTransforms();
    }

    // One rendered frame: what physics and the ground check left behind, then the visuals' own LateUpdate.
    private void Frame(float x, float speed, bool grounded)
    {
        player.transform.position = Origin + Vector3.right * x;
        body.velocity = Vector2.up * speed;
        Set(player, "grounded", grounded);
        Call(visuals, "LateUpdate");
    }

    // Always lets one frame pass. Bounded, so a lost landing fails its assertion instead of hanging.
    private static IEnumerator Until(Func<bool> done)
    {
        float deadline = Time.time + 3f;
        do yield return null; while (!done() && Time.time < deadline);
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        Time.captureDeltaTime = 0f;
        foreach (GameObject go in spawned)
            if (go != null) Object.DestroyImmediate(go);
        spawned.Clear();
    }

    [Test]
    public void LateSupportLandsWithTheSpeedOfTheFall()
    {
        Stage();
        foreach (float side in new[] { -1f, 1f })
        {
            dust.Clear();
            Frame(side * (Lip + .9f), 0f, false); // a new fall starts slow, which ends the previous landing
            Frame(side * (Lip + .9f), -8f, false);
            Frame(side * (Lip + .9f), 0f, false); // the body box rests on the lip, the ground check is still past it
            Frame(side * (Lip + .5f), 0f, false);
            Assert.AreEqual(0, dust.particleCount, "Nothing is under the feet yet.");

            Frame(side * (Lip + .1f), 0f, true);
            Assert.AreEqual(5, dust.particleCount, "The hard landing was lost while support was late.");
            Assert.AreEqual(-(float)Get(visuals, "land"), Squash, .0001f, "It must squash by the speed of the fall.");
        }
    }

    [Test]
    public void OneFallLandsOnceWhileSupportFlickers()
    {
        Stage();
        Frame(Lip - .1f, -8f, false);
        Frame(Lip - .1f, -8f, true);
        Assert.AreEqual(5, dust.particleCount);

        // Drifting off the lip, one more physics step reports the old speed before the contact stops it.
        Frame(Lip + .3f, -8.2f, false);
        Frame(Lip + .3f, 0f, false);
        Frame(Lip + .1f, 0f, true);
        Frame(Lip + .3f, 0f, false);
        Frame(Lip + .1f, 0f, true);
        Assert.AreEqual(5, dust.particleCount, "Flickering support must not replay the landing.");

        Frame(Lip + .3f, -1f, false);
        Frame(Lip + .3f, -7f, false);
        Frame(0f, -7f, true);
        Assert.AreEqual(10, dust.particleCount, "The next fall must land again.");
    }

    [Test]
    public void ALandingIsNotAlsoAFootstepAndStepsStayOnTheLedge()
    {
        Stage();
        Frame(Lip + .1f, -8f, false);
        Frame(Lip + .1f, 0f, true);
        body.velocity = Vector2.right * 5f;
        Call(visuals, "Footstep");
        Assert.AreEqual(5, dust.particleCount, "The foot that lands must not puff twice.");

        Set(visuals, "nextStep", 0f);
        Call(visuals, "Footstep");
        Assert.AreEqual(6, dust.particleCount, "The next step still puffs.");
        Assert.Less(dust.transform.position.x, Origin.x + Lip, "A step past the lip must not puff over the drop.");
    }

    [Test]
    public void AFallStoppedByADodgeOrAJumpNeverLands()
    {
        Stage();
        Frame(Lip + .3f, -8f, false);
        Set(player, "dodgeEnd", Time.time + 1f);
        Frame(Lip + .3f, 0f, false);
        Set(player, "dodgeEnd", -1f);
        Frame(Lip + .1f, 0f, true);
        Assert.AreEqual(0, dust.particleCount, "The dodge ended this fall, not the floor.");

        Frame(Lip + .3f, -8f, false);
        Frame(Lip + .3f, 8f, false);
        Frame(Lip + .1f, 0f, true);
        Assert.AreEqual(0, dust.particleCount, "The jump ended this fall, not the floor.");
    }

    [UnityTest]
    public IEnumerator AFallThatEndedLongAgoNeverLands()
    {
        Stage();
        Frame(Lip + .9f, -8f, false);
        Frame(Lip + .9f, 0f, false);
        yield return new WaitForSeconds(.4f);
        Frame(Lip + .1f, 0f, true);
        Assert.IsTrue(shadow.enabled);
        Assert.AreEqual(0, dust.particleCount, "Stepping onto the ledge much later is not a landing.");
    }

    [Test]
    public void DustAndShadowSlideToTheLipAndStayOnTheLedge()
    {
        Stage();
        float stance = (float)Get(visuals, "footHalfWidth");
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < 24; i++) // from open floor to .15 past the lip
            {
                float x = 2f + i * .05f;
                Frame(side * x, 0f, true);
                Assert.IsTrue(shadow.enabled, "The ground check still holds at " + side * x);
                // Under the body, then stopped short of the edge. Neither may jump on the way.
                Assert.AreEqual(Mathf.Min(x, Lip - stance), (dust.transform.position.x - Origin.x) * side, .001f,
                    "Drawn off the feet at " + side * x);
                Assert.AreEqual(Origin.y + .05f, dust.transform.position.y, .001f);
            }

        Tile(2f * Lip);
        Frame(Lip + .1f, 0f, true);
        Assert.AreEqual(Origin.x + Lip + .1f, dust.transform.position.x, .001f, "A seam between tiles is not a lip.");
    }

    [Test]
    public void SupportStillNeedsTheGroundCheckAndFloorWithinTheStance()
    {
        Stage();
        Frame(0f, 0f, true);
        Assert.IsTrue(shadow.enabled);
        Frame(0f, 0f, false);
        Assert.IsFalse(shadow.enabled, "The player's ground check still decides.");
        Frame(0f, 4f, true);
        Assert.IsFalse(shadow.enabled, "A rising body has left the floor.");
        Frame(Lip + .9f, 0f, true);
        Assert.IsFalse(shadow.enabled, "The stance does not reach this far.");
    }

    [Test]
    public void AFrameAtTheLipAllocatesNothing()
    {
        Stage();
        Frame(Lip + .1f, 0f, true);
        Assert.IsTrue(shadow.enabled, "Precondition: this is the ledge path.");
        var lateUpdate = (Action)Delegate.CreateDelegate(typeof(Action), visuals,
            visuals.GetType().GetMethod("LateUpdate", Any));
        lateUpdate();
        Assert.That(() => lateUpdate(), Is.Not.AllocatingGCMemory());
    }

    // Lets the player go above one end of the bridge, with the body's centre that far past its lip.
    private void Drop(float side, float past)
    {
        Bounds bridge = ledge.bounds;
        player.transform.position = new Vector3(bridge.center.x + side * (bridge.extents.x + past), bridge.max.y + 1.5f, 0f);
        Physics2D.SyncTransforms();
        body.velocity = Vector2.zero;
        body.WakeUp();
    }

    private IEnumerator CheckLandedOnce(string how)
    {
        Bounds bridge = ledge.bounds;
        Assert.IsTrue(shadow.enabled, how + " left no contact shadow.");
        Assert.GreaterOrEqual(dust.particleCount, 2, how + " raised no dust.");
        Assert.Less(Squash, -.005f, how + " did not squash.");
        Assert.That(dust.transform.position.x, Is.InRange(bridge.min.x, bridge.max.x), how + " was drawn over the drop.");
        Assert.AreEqual(bridge.max.y + .05f, dust.transform.position.y, .01f, how + " was drawn off the surface.");

        float landed = (float)Get(visuals, "started");
        yield return new WaitForSeconds(.3f);
        Assert.AreEqual(landed, (float)Get(visuals, "started"), how + " played twice.");
    }

    [UnityTest]
    public IEnumerator RealFallsOntoABridgeLipLandOnTheBridge()
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return Until(() => GameObject.Find("Fractured bridge 0") != null);
        var boss = (MonoBehaviour)Object.FindObjectOfType(Script("Chronovar"));
        Assert.IsNotNull(boss);
        boss.enabled = false;
        ((MonoBehaviour)boss.GetComponent(Script("ChronovarStateMachine"))).enabled = false;
        Call(boss, "CancelAttacks");
        Watch((Component)Object.FindObjectOfType(Script("Atreus5")));
        ledge = GameObject.Find("Fractured bridge 0").GetComponent<BoxCollider2D>();
        Time.captureDeltaTime = 1f / 60f;

        foreach (float side in new[] { -1f, 1f })
        {
            // The ground check reaches back to the bridge. The centre line does not.
            Drop(side, .15f);
            yield return Until(() => shadow.enabled);
            yield return CheckLandedOnce("A landing just past the lip, side " + side + ",");

            // Only the body box catches the bridge, and the feet follow at a run.
            Drop(side, .8f);
            yield return Until(() => body.velocity.y < -2f);
            yield return Until(() => body.velocity.y > -.5f);
            Assert.IsFalse((bool)Get(player, "grounded"), "Precondition: the fall ends before the ground check.");
            Assert.AreEqual(0, dust.particleCount, "Precondition: the landing has not shown yet.");
            body.velocity = Vector2.left * (side * 8f);
            yield return Until(() => shadow.enabled);
            yield return CheckLandedOnce("A late landing, side " + side + ",");
        }
    }
}
