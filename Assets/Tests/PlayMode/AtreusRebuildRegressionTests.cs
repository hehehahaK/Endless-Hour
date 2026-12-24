using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// Drives Atreus5's movement and dodge art with explicit input, since legacy Input cannot be faked.
public class AtreusRebuildRegressionTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const float Step = 0.02f;

    private GameObject host;
    private MonoBehaviour atreus;
    private Rigidbody2D rb;
    private BoxCollider2D body;

    private void Set(string name, object value) => Field(name).SetValue(atreus, value);
    private object Get(string name) => Field(name).GetValue(atreus);
    private FieldInfo Field(string name)
    {
        for (Type type = atreus.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, Any | BindingFlags.DeclaredOnly);
            if (field != null) return field;
        }
        Assert.Fail("Missing field " + name);
        return null;
    }
    private object Call(string name, params object[] args) => atreus.GetType().GetMethod(name, Any).Invoke(atreus, args);
    private void Move(float input, bool pressed = false, bool held = false) => Call("Move", input, pressed, held, Step);

    [SetUp]
    public void SetUp()
    {
        Time.timeScale = 1f;
        host = new GameObject("Atreus5 Rebuild Host");
        host.transform.localScale = new Vector3(1.5f, 1.47f, 1f);
        host.AddComponent<SpriteRenderer>();
        rb = host.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        body = host.AddComponent<BoxCollider2D>();
        body.offset = new Vector2(0.3f, 1.31f);
        body.size = new Vector2(2f, 2.62f);
        atreus = (MonoBehaviour)host.AddComponent(Type.GetType("Atreus5, Assembly-CSharp", true));
        Set("rb", rb);
        Set("sr", host.GetComponent<SpriteRenderer>());
        Set("authoredScale", host.transform.localScale);
        Set("moveSpeed", 6f);
        Set("jumpHeight", 8f);
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        UnityEngine.Object.DestroyImmediate(host);
    }

    [Test]
    public void BodyIsSizedInWorldUnitsOverTheFeet()
    {
        float feet = body.bounds.min.y;
        Call("ConfigureBodyCollider");
        Assert.AreEqual(2.546f, body.bounds.size.x, 0.005f);
        Assert.AreEqual(3.85f, body.bounds.size.y, 0.005f);
        Assert.AreEqual(host.transform.position.x, body.bounds.center.x, 0.001f);
        Assert.AreEqual(feet, body.bounds.min.y, 0.001f);
    }

    [Test]
    public void GroundRunAcceleratesReversesQuicklyAndBrakes()
    {
        Set("grounded", true);
        Move(1f);
        Assert.That(rb.velocity.x, Is.GreaterThan(0f).And.LessThan(6f));
        for (int i = 0; i < 10; i++) Move(1f);
        Assert.AreEqual(6f, rb.velocity.x, 0.001f);

        Move(-1f);
        Assert.AreEqual(6f - 180f * Step, rb.velocity.x, 0.001f);
        Assert.Less(host.transform.localScale.x, 0f);
        for (int i = 0; i < 10; i++) Move(0f);
        Assert.AreEqual(0f, rb.velocity.x, 0.001f);
    }

    [Test]
    public void CoyoteJumpIsVariableHeightAndCannotBeRepeated()
    {
        Set("grounded", true);
        Move(0f);
        Set("grounded", false);
        Move(0f, true, true);
        Assert.AreEqual(8f, rb.velocity.y, 0.001f);

        Move(0f);
        Assert.AreEqual(4f, rb.velocity.y, 0.001f, "early release cuts the rise");
        Move(0f, true, true);
        Assert.AreEqual(4f, rb.velocity.y, 0.001f, "no second jump in the air");
    }

    [Test]
    public void JumpPressedBeforeLandingOrDuringASwingIsBuffered()
    {
        Move(0f, true, true);
        Assert.AreEqual(0f, rb.velocity.y, 0.001f);
        Set("grounded", true);
        Set("isAttacking", true);
        Move(0f, false, true);
        Assert.AreEqual(0f, rb.velocity.y, 0.001f);
        Set("isAttacking", false);
        Move(0f, false, true);
        Assert.AreEqual(8f, rb.velocity.y, 0.001f);
    }

    [Test]
    public void DodgeHoldsThePaintingAndReleasesThePose()
    {
        var sr = host.GetComponent<SpriteRenderer>();
        var texture = new Texture2D(4, 4);
        Sprite live = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), Vector2.zero);
        Sprite painting = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), Vector2.zero);
        try
        {
            sr.sprite = live;
            Set("dodgeArt", painting);
            Call("TryDodge");
            Call("LateUpdate");
            Assert.AreSame(painting, sr.sprite);

            Set("dodgeEnd", Time.time + (float)Get("dodgeDuration") * 0.47f);
            Call("LateUpdate");
            Assert.AreSame(painting, sr.sprite);
            Assert.AreSame(live, atreus.GetType().GetProperty("PoseSprite").GetValue(atreus, null));

            Set("dodgeEnd", -1f);
            Call("LateUpdate");
            Assert.AreSame(live, sr.sprite);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(live);
            UnityEngine.Object.DestroyImmediate(painting);
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
