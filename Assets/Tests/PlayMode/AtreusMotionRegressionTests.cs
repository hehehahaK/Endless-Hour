using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class AtreusMotionRegressionTests
{
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static Type RequireType(string typeName)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type type = assembly.GetType(typeName);
            if (type != null) return type;
        }
        Assert.Fail($"Type '{typeName}' not found in loaded assemblies.");
        return null;
    }

    private static object GetMember(object target, string name)
    {
        Type type = target.GetType();
        while (type != null)
        {
            FieldInfo field = type.GetField(name, AnyInstance | BindingFlags.DeclaredOnly);
            if (field != null) return field.GetValue(target);
            PropertyInfo prop = type.GetProperty(name, AnyInstance | BindingFlags.DeclaredOnly);
            if (prop != null) return prop.GetValue(target);
            type = type.BaseType;
        }
        Assert.Fail($"Member '{name}' not found on '{target.GetType().Name}'.");
        return null;
    }

    private static void SetField(object target, string name, object value)
    {
        Type type = target.GetType();
        while (type != null)
        {
            FieldInfo field = type.GetField(name, AnyInstance | BindingFlags.DeclaredOnly);
            if (field != null)
            {
                field.SetValue(target, value);
                return;
            }
            type = type.BaseType;
        }
        Assert.Fail($"Field '{name}' not found on '{target.GetType().Name}'.");
    }

    private static object InvokeMethod(object target, string name, params object[] args)
    {
        Type type = target.GetType();
        while (type != null)
        {
            MethodInfo method = type.GetMethod(name, AnyInstance | BindingFlags.DeclaredOnly);
            if (method != null) return method.Invoke(target, args);
            type = type.BaseType;
        }
        Assert.Fail($"Method '{name}' not found on '{target.GetType().Name}'.");
        return null;
    }

    private GameObject CreatePlayer(out Component atreus, out BoxCollider2D body, out Rigidbody2D rb, out BoxCollider2D weapon)
    {
        GameObject root = new GameObject("MC");
        root.transform.position = new Vector3(116.1f, -5.5f, 0f);
        root.transform.localScale = new Vector3(1.500762f, 1.470078f, 0f);

        root.AddComponent<SpriteRenderer>();
        rb = root.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;

        body = root.AddComponent<BoxCollider2D>();
        body.isTrigger = false;
        body.offset = new Vector2(0.32447046f, 1.31f);
        body.size = new Vector2(1.9702855f, 2.62f);

        GameObject groundCheck = new GameObject("groundCheck");
        groundCheck.transform.SetParent(root.transform, false);

        GameObject hitbox = new GameObject("hitbox6");
        hitbox.transform.SetParent(root.transform, false);
        hitbox.transform.localPosition = new Vector3(1.71f, 1.42f, 0f);
        weapon = hitbox.AddComponent<BoxCollider2D>();
        weapon.isTrigger = true;
        weapon.offset = new Vector2(-0.35835266f, -0.15371293f);
        weapon.size = new Vector2(2.0453892f, 1.4796292f);

        Type atreusType = RequireType("Atreus5");
        atreus = root.AddComponent(atreusType);
        SetField(atreus, "groundCheck", groundCheck.transform);
        SetField(atreus, "rb", rb);
        SetField(atreus, "authoredScale", root.transform.localScale);
        return root;
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
    }

    [Test]
    public void SolidCollider_CenteredAtIdleVisibleWidth_AndPreservesFeetAcrossFacingFlips()
    {
        GameObject root = CreatePlayer(out Component atreus, out BoxCollider2D body, out _, out BoxCollider2D weapon);
        try
        {
            Vector3 weaponLocalPos = weapon.transform.localPosition;
            Vector2 weaponOffset = weapon.offset;
            Vector2 weaponSize = weapon.size;
            float feetBefore = body.bounds.min.y;

            InvokeMethod(atreus, "ConfigureBodyCollider");

            Assert.That(body.offset.x, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(body.bounds.size.x, Is.EqualTo(2.546f).Within(0.002f));
            Assert.That(body.bounds.min.y, Is.EqualTo(feetBefore).Within(0.001f));
            Assert.That(body.bounds.center.x, Is.EqualTo(root.transform.position.x).Within(0.001f));

            InvokeMethod(atreus, "SetFacing", -1f);
            Physics2D.SyncTransforms();
            Assert.That(body.bounds.center.x, Is.EqualTo(root.transform.position.x).Within(0.001f));
            Assert.That(body.bounds.min.y, Is.EqualTo(feetBefore).Within(0.001f));

            InvokeMethod(atreus, "SetFacing", 1f);
            Physics2D.SyncTransforms();
            Assert.That(body.bounds.center.x, Is.EqualTo(root.transform.position.x).Within(0.001f));
            Assert.That(body.bounds.min.y, Is.EqualTo(feetBefore).Within(0.001f));

            Assert.That(weapon.transform.localPosition, Is.EqualTo(weaponLocalPos));
            Assert.That(weapon.offset, Is.EqualTo(weaponOffset));
            Assert.That(weapon.size, Is.EqualTo(weaponSize));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void HeldShiftSprint_PreservedThroughHitStop6_ButDisarmedOnMenuAndFocusLoss()
    {
        GameObject root = CreatePlayer(out Component atreus, out _, out _, out _);
        GameObject hitStopGo = new GameObject("HitStop6");
        try
        {
            Type hitStopType = RequireType("HitStop6");
            hitStopGo.AddComponent(hitStopType);
            MethodInfo execute = hitStopType.GetMethod("Execute");
            MethodInfo cancelFor = hitStopType.GetMethod("CancelFor");

            InvokeMethod(atreus, "UpdateShift", true, 0f, false, false);
            InvokeMethod(atreus, "UpdateShift", true, 0.30f, false, false);
            Assert.That((bool)GetMember(atreus, "sprinting"), Is.True);

            execute.Invoke(null, new object[] { 1f, 0f });
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            InvokeMethod(atreus, "PauseShift");

            Assert.That((bool)GetMember(atreus, "sprinting"), Is.True);
            Assert.That((bool)GetMember(atreus, "shiftLocked"), Is.False);
            Assert.That((bool)GetMember(atreus, "shiftDodgeArmed"), Is.False);
            Assert.That((bool)GetMember(atreus, "shiftPreservedThroughHitStop"), Is.True);

            cancelFor.Invoke(null, new object[] { root });
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            // Still held on the first resumed frame, which blocks dodges but not sprint.
            InvokeMethod(atreus, "UpdateShift", true, 0.01f, false, true);
            Assert.That((bool)GetMember(atreus, "sprinting"), Is.True);
            Assert.That((bool)GetMember(atreus, "shiftLocked"), Is.False);

            InvokeMethod(atreus, "UpdateShift", false, 0.01f, false, false);
            Assert.That((bool)GetMember(atreus, "sprinting"), Is.False);
            Assert.That((bool)GetMember(atreus, "IsDodging"), Is.False);

            // Non-HitStop pause menu must disarm Shift.
            Time.timeScale = 0f;
            SetField(atreus, "shiftLocked", false);
            SetField(atreus, "sprinting", true);
            InvokeMethod(atreus, "PauseShift");
            Assert.That((bool)GetMember(atreus, "sprinting"), Is.False);
            Assert.That((bool)GetMember(atreus, "shiftLocked"), Is.True);

            // Focus loss must disarm Shift.
            SetField(atreus, "shiftLocked", false);
            SetField(atreus, "sprinting", true);
            InvokeMethod(atreus, "OnApplicationFocus", false);
            Assert.That((bool)GetMember(atreus, "sprinting"), Is.False);
            Assert.That((bool)GetMember(atreus, "shiftLocked"), Is.True);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(hitStopGo);
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void ShiftTap_BeforeSprintWindow_TriggersDodge_AndDisarmsDuringHitStop()
    {
        GameObject root = CreatePlayer(out Component atreus, out _, out _, out _);
        GameObject hitStopGo = new GameObject("HitStop6");
        try
        {
            InvokeMethod(atreus, "UpdateShift", true, 0f, false, false);
            InvokeMethod(atreus, "UpdateShift", false, 0.05f, false, false);
            Assert.That((bool)GetMember(atreus, "IsDodging"), Is.True);

            // Non-sprinting tap hold hit by HitStop6 must be locked so no phantom dodge fires.
            Type hitStopType = RequireType("HitStop6");
            Component hitStop = hitStopGo.AddComponent(hitStopType);
            SetField(hitStop, "ownsPause", true);
            Time.timeScale = 0f;

            SetField(atreus, "shiftLocked", false);
            SetField(atreus, "shiftWasHeld", true);
            SetField(atreus, "shiftHeldFor", 0.05f);
            SetField(atreus, "shiftDodgeArmed", true);
            SetField(atreus, "sprinting", false);

            InvokeMethod(atreus, "PauseShift");

            Assert.That((bool)GetMember(atreus, "shiftLocked"), Is.True);
            Assert.That((bool)GetMember(atreus, "shiftDodgeArmed"), Is.False);
            Assert.That((bool)GetMember(atreus, "sprinting"), Is.False);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(hitStopGo);
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void AirborneAttack_PreservesHorizontalMomentum_GroundedAttackStops()
    {
        GameObject root = CreatePlayer(out Component atreus, out _, out Rigidbody2D rb, out _);
        try
        {
            SetField(atreus, "isAttacking", true);
            SetField(atreus, "grounded", false);
            rb.velocity = new Vector2(6f, 3f);

            InvokeMethod(atreus, "HandleMovement");
            Assert.That(rb.velocity.x, Is.EqualTo(6f).Within(0.001f));

            SetField(atreus, "grounded", true);
            InvokeMethod(atreus, "HandleMovement");
            Assert.That(rb.velocity.x, Is.EqualTo(0f).Within(0.001f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
