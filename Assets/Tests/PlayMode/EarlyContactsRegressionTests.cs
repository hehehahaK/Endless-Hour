using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class EarlyContactsRegressionTests
{
    private readonly List<GameObject> spawned = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < spawned.Count; i++)
        {
            if (spawned[i] != null) UnityEngine.Object.DestroyImmediate(spawned[i]);
        }
        spawned.Clear();
    }

    private GameObject Spawn(string name, Vector3 pos)
    {
        GameObject go = new GameObject(name);
        go.transform.position = pos;
        spawned.Add(go);
        return go;
    }

    private static Type FindType(string typeName)
    {
        foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = asm.GetType(typeName);
            if (t != null) return t;
        }
        Assert.Fail("Could not locate runtime type: " + typeName);
        return null;
    }

    private static void SetField(object target, string name, object value)
    {
        FieldInfo f = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(f, "Missing field " + name + " on " + target.GetType().Name);
        f.SetValue(target, value);
    }

    private static T GetField<T>(object target, string name)
    {
        FieldInfo f = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(f, "Missing field " + name + " on " + target.GetType().Name);
        return (T)f.GetValue(target);
    }

    private static void InvokeMethod(object target, string name, params object[] args)
    {
        MethodInfo m = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(m, "Missing method " + name + " on " + target.GetType().Name);
        m.Invoke(target, args);
    }

    private static void SetAttackSequence(Component player, int value)
    {
        PropertyInfo prop = player.GetType().GetProperty("AttackSequence", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (prop != null && prop.GetSetMethod(true) != null)
        {
            prop.GetSetMethod(true).Invoke(player, new object[] { value });
            return;
        }

        FieldInfo backing;
        Type t = player.GetType();
        while (t != null)
        {
            backing = t.GetField("<AttackSequence>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            if (backing != null)
            {
                backing.SetValue(player, value);
                return;
            }
            t = t.BaseType;
        }
    }

    private Component CreatePlayer(Vector3 pos, bool facingLeft)
    {
        Type playerType = FindType("PlayerSuperclass");
        GameObject playerGo = Spawn("Player", pos);
        playerGo.tag = "Player";
        SpriteRenderer sr = playerGo.AddComponent<SpriteRenderer>();
        sr.flipX = facingLeft;
        playerGo.AddComponent<BoxCollider2D>();
        Component player = playerGo.AddComponent(playerType);
        SetField(player, "sr", sr);
        SetField(player, "AttackDamage", 1);
        SetField(player, "isAttacking", false);
        return player;
    }

    [Test]
    public void SoldierAI_BodyContactIgnored_AndForwardAttackHitsOncePerSwing()
    {
        Type soldierType = FindType("SoldierAI");
        Component player = CreatePlayer(Vector3.zero, false);
        Collider2D playerCol = player.GetComponent<Collider2D>();

        GameObject soldierGo = Spawn("Soldier", new Vector3(1f, 0f, 0f));
        soldierGo.AddComponent<BoxCollider2D>().isTrigger = true;
        Component soldier = soldierGo.AddComponent(soldierType);
        SetField(soldier, "maxHealth", 3);
        SetField(soldier, "currentHealth", 3);

        // Passive body contact must not damage or kill.
        InvokeMethod(soldier, "OnTriggerEnter2D", playerCol);
        Assert.AreEqual(3, GetField<int>(soldier, "currentHealth"));

        // Attacking away from soldier must not damage.
        player.GetComponent<SpriteRenderer>().flipX = true;
        SetField(player, "isAttacking", true);
        SetAttackSequence(player, 1);
        InvokeMethod(soldier, "OnTriggerStay2D", playerCol);
        Assert.AreEqual(3, GetField<int>(soldier, "currentHealth"));

        // Forward active swing damages exactly once even across multiple stay frames.
        player.GetComponent<SpriteRenderer>().flipX = false;
        InvokeMethod(soldier, "OnTriggerStay2D", playerCol);
        InvokeMethod(soldier, "OnTriggerStay2D", playerCol);
        Assert.AreEqual(2, GetField<int>(soldier, "currentHealth"));

        // Next swing damages again once.
        SetAttackSequence(player, 2);
        InvokeMethod(soldier, "OnTriggerStay2D", playerCol);
        Assert.AreEqual(1, GetField<int>(soldier, "currentHealth"));
    }

    [Test]
    public void Napoleon_BodyContactIgnored_AndForwardAttackHitsOncePerSwing()
    {
        Type napoleonType = FindType("NapoleonController");
        Component player = CreatePlayer(Vector3.zero, false);
        SetField(player, "AttackDamage", 5);
        Collider2D playerCol = player.GetComponent<Collider2D>();

        GameObject napGo = Spawn("Napoleon", new Vector3(1f, 0f, 0f));
        napGo.AddComponent<SpriteRenderer>();
        napGo.AddComponent<BoxCollider2D>().isTrigger = true;
        Component nap = napGo.AddComponent(napoleonType);
        SetField(nap, "maxHealth", 3);
        SetField(nap, "currentHealth", 3);
        SetField(nap, "spriteRenderer", napGo.GetComponent<SpriteRenderer>());

        // Body contact must not damage.
        InvokeMethod(nap, "OnTriggerEnter2D", playerCol);
        Assert.AreEqual(3, GetField<int>(nap, "currentHealth"));

        // Forward attack preserves 1 damage per hit and hits once per swing.
        SetField(player, "isAttacking", true);
        SetAttackSequence(player, 1);
        InvokeMethod(nap, "OnTriggerStay2D", playerCol);
        InvokeMethod(nap, "OnTriggerStay2D", playerCol);
        Assert.AreEqual(2, GetField<int>(nap, "currentHealth"));

        SetAttackSequence(player, 2);
        InvokeMethod(nap, "OnTriggerStay2D", playerCol);
        Assert.AreEqual(1, GetField<int>(nap, "currentHealth"));
    }

    [Test]
    public void SwordHitbox_HitsHannibalOncePerSwing()
    {
        Type swordType = FindType("SwordHitbox");
        Type hannibalType = FindType("HannibalScript");
        Component player = CreatePlayer(Vector3.zero, false);

        GameObject swordGo = Spawn("Sword", Vector3.zero);
        Component sword = swordGo.AddComponent(swordType);
        SetField(sword, "player", player);

        GameObject hGo = Spawn("Hannibal", new Vector3(1f, 0f, 0f));
        Collider2D hCol = hGo.AddComponent<BoxCollider2D>();
        hGo.AddComponent<SpriteRenderer>();
        hGo.AddComponent<Rigidbody2D>();
        Component hannibal = hGo.AddComponent(hannibalType);
        SetField(hannibal, "maxHealth", 5);
        SetField(hannibal, "currentHealth", 5);

        SetField(player, "isAttacking", true);
        SetAttackSequence(player, 1);
        InvokeMethod(sword, "OnTriggerStay2D", hCol);
        InvokeMethod(sword, "OnTriggerStay2D", hCol);
        Assert.AreEqual(4, GetField<int>(hannibal, "currentHealth"));

        SetAttackSequence(player, 2);
        InvokeMethod(sword, "OnTriggerStay2D", hCol);
        Assert.AreEqual(3, GetField<int>(hannibal, "currentHealth"));
    }

    [Test]
    public void Arrow_HasPositiveLifetimeDefault()
    {
        Type arrowType = FindType("arrow");
        GameObject arrowGo = Spawn("Arrow", Vector3.zero);
        arrowGo.AddComponent<Rigidbody2D>();
        Component arrow = arrowGo.AddComponent(arrowType);
        float lifetime = GetField<float>(arrow, "lifetime");
        Assert.Greater(lifetime, 0f);
    }

    [Test]
    public void Lvl3Player_RequiresDaggersAndForwardFacingForGuardHit()
    {
        Type lv3Type = FindType("lvl3playercontroller");
        Type guardType = FindType("royalguard");

        GameObject pGo = Spawn("Lv3Player", Vector3.zero);
        pGo.tag = "Player";
        SpriteRenderer sr = pGo.AddComponent<SpriteRenderer>();
        pGo.AddComponent<Rigidbody2D>();
        Component player = pGo.AddComponent(lv3Type);
        SetField(player, "sr", sr);
        SetField(player, "AttackDamage", 1);
        SetField(player, "isAttacking", true);

        GameObject gGo = Spawn("Guard", new Vector3(1f, 0f, 0f));
        Collider2D gCol = gGo.AddComponent<BoxCollider2D>();
        gGo.AddComponent<SpriteRenderer>();
        gGo.AddComponent<Rigidbody2D>();
        Component guard = gGo.AddComponent(guardType);
        SetField(guard, "maxHealth", 3);
        SetField(guard, "currentHealth", 3);

        // No daggers -> no damage.
        SetField(player, "hasDaggers", false);
        sr.flipX = false;
        InvokeMethod(player, "OnTriggerStay2D", gCol);
        Assert.AreEqual(3, GetField<int>(guard, "currentHealth"));

        // Facing away -> no damage.
        SetField(player, "hasDaggers", true);
        sr.flipX = true;
        InvokeMethod(player, "OnTriggerStay2D", gCol);
        Assert.AreEqual(3, GetField<int>(guard, "currentHealth"));

        // Equipped daggers + forward facing -> hits once per swing.
        sr.flipX = false;
        InvokeMethod(player, "OnTriggerStay2D", gCol);
        InvokeMethod(player, "OnTriggerStay2D", gCol);
        Assert.AreEqual(2, GetField<int>(guard, "currentHealth"));
    }
}
