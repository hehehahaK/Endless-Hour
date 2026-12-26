using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Reflection keeps the legacy Assembly-CSharp scripts intact: an asmdef cannot
// reference that predefined assembly. These tests exercise the real build scene.
public class Level5CombatTests
{
    private MonoBehaviour boss;
    private MonoBehaviour machine;
    private MonoBehaviour player;
    private float fixedStep;
    private GameObject campaignInventory;

    private static Type Script(string name) { return Type.GetType(name + ", Assembly-CSharp", true); }
    private static object Get(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name);
        return field != null ? field.GetValue(target) : target.GetType().GetProperty(name).GetValue(target, null);
    }
    private static void Set(object target, string name, object value) { target.GetType().GetField(name).SetValue(target, value); }
    private static object Call(object target, string name, params object[] args)
    {
        return target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(target, args);
    }
    [Test]
    public void SpeedPickupRefreshesDurationWithoutStacking()
    {
        float speed = (float)Get(player, "moveSpeed");
        Call(player, "speedBoost", 2);
        Set(player, "speedBoostTime", 9f);
        Call(player, "speedBoost", 2);
        Assert.AreEqual(0f, Get(player, "speedBoostTime"));
        Assert.AreEqual(speed + 2f, Get(player, "moveSpeed"));
    }

    [Test]
    public void PermanentUpgradeSurvivesTemporaryBonusExpiry()
    {
        int baseline = (int)Get(player, "normalAttackDamage");
        Set(player, "AttackDamage", baseline);
        Call(player, "AttackBoost", 3);
        Call(player, "SpecialBoost", 2);
        Assert.AreEqual(baseline + 5, Get(player, "AttackDamage"));
        Set(player, "BoostTime", Get(player, "BoostDuration"));
        Call(player, "HandleBoosts");
        Assert.AreEqual(baseline + 2, Get(player, "AttackDamage"));
    }

    [Test]
    public void InvalidHealthChangesDoNotGrantImmunityOrChangeHealth()
    {
        Set(player, "health", 50f);
        Set(player, "isImmune", false);
        Call(player, "TakeDamage", -10);
        Call(player, "TakeDamage", 0);
        Assert.IsFalse((bool)Get(player, "isImmune"));
        Assert.AreEqual(50f, Get(player, "health"));
        Call(player, "Heal", -10);
        Assert.AreEqual(50f, Get(player, "health"));
    }

    [Test]
    public void HiddenInventoryStacksExistingItemsAndRejectsOverflow()
    {
        var panel = new GameObject("Closed inventory");
        panel.SetActive(false);
        var item = ScriptableObject.CreateInstance(Script("Item"));
        var other = ScriptableObject.CreateInstance(Script("Item"));
        try
        {
            var manager = panel.AddComponent(Script("InventoryManager"));
            var slot = panel.AddComponent(Script("InventorySlot"));
            var slots = Array.CreateInstance(slot.GetType(), 1);
            slots.SetValue(slot, 0);
            Set(manager, "slots", slots);
            var child = new GameObject("Stack", typeof(UnityEngine.UI.Image));
            child.transform.SetParent(panel.transform);
            var stack = child.AddComponent(Script("InventoryItem"));
            Set(stack, "image", child.GetComponent<UnityEngine.UI.Image>());
            Set(stack, "item", item);
            Set(manager, "inventoryItemPrefab", child);

            Assert.IsTrue((bool)Call(manager, "TryAddItem", item));
            Assert.AreEqual(2, Get(stack, "stackCount"));
            Assert.IsFalse((bool)Call(manager, "TryAddItem", other));
            Assert.AreEqual(1, panel.transform.childCount);
        }
        finally
        {
            UnityEngine.Object.Destroy(panel);
            UnityEngine.Object.Destroy(item);
            UnityEngine.Object.Destroy(other);
        }
    }

    private void SetBossHealth(float ratio) { Set(boss, "currentHealth", Mathf.RoundToInt((int)Get(boss, "maxHealth") * ratio)); }
    private void Phase(int number) { Call(machine, "ChangeState", Get(machine, "phase" + number + "State")); }
    private Coroutine Attack(string name) { return boss.StartCoroutine((IEnumerator)Call(boss, name)); }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        fixedStep = Time.fixedDeltaTime;
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
        boss = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
        Assert.IsNotNull(boss);
        machine = (MonoBehaviour)Get(boss, "stateMachine");
        player = (MonoBehaviour)((Transform)Get(boss, "player")).GetComponent(Script("PlayerSuperclass"));
        boss.enabled = false;
        machine.enabled = false;
        player.enabled = false;
        // Disable auto scene progression during lethal-damage tests only.
        foreach (MonoBehaviour exit in UnityEngine.Object.FindObjectsOfType(Script("changeScene"))) exit.enabled = false;
        Call(boss, "CancelAttacks");
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = fixedStep;
        Time.captureDeltaTime = 0f;
        if (boss != null) Call(boss, "CancelAttacks");
        // Level 1 persists its own canvas instead of the standalone fight's Fullinv prefab.
        if (campaignInventory != null) UnityEngine.Object.Destroy(campaignInventory);
        yield return null;
    }

    [Test]
    public void SceneHasCombatDependenciesAndCorrectAnimatorParameters()
    {
        Assert.IsNotNull(Get(boss, "fireBreath"));
        Assert.AreEqual(Get(boss, "player"), Get(Get(boss, "fireBreath"), "player"));
        var lava = (GameObject)Get(boss, "lavaProjectilePrefab");
        Assert.IsNotNull(lava.GetComponent<Rigidbody2D>());
        Assert.IsNotNull(player.GetComponentInChildren(Script("attackhitbox6")));
        Assert.IsNotNull(Get(player, "groundCheck"));
        Assert.AreEqual(RigidbodyType2D.Kinematic, boss.GetComponent<Rigidbody2D>().bodyType);
        Assert.AreEqual("LV5SceneFight", player.gameObject.scene.name, "LV5 player must not become persistent.");
        Assert.IsNull(boss.GetComponent<SpriteRenderer>(), "Visuals must not live on the physics root.");
        Assert.IsNull(boss.GetComponent<Animator>(), "Animator must not live on the physics root.");
        Assert.IsNotNull(boss.transform.Find("Visual").GetComponent(Script("ChronovarVisualStabilizer")));
        Assert.IsFalse(Array.Exists(boss.GetComponentInChildren<Animator>().parameters, p => p.type == AnimatorControllerParameterType.Trigger), "Chronovar attacks use direct state playback; legacy triggers should not remain.");
        Assert.IsTrue(Array.Exists(player.GetComponent<Animator>().parameters, p => p.name == "isAttacking" && p.type == AnimatorControllerParameterType.Bool));
        Assert.IsNotNull(boss.GetComponent(Script("ChronovarBossHealthUI")));
        Assert.AreEqual(0.35f, Get(player, "attackDuration"));
    }

    [Test]
    public void PersistentInventoryUsesItsDedicatedRoot()
    {
        var inventory = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("InventoryController"));
        Assert.IsNotNull(inventory);
        Assert.AreEqual("Fullinv", inventory.transform.root.name);
        Assert.AreNotEqual(inventory.gameObject, inventory.transform.root.gameObject);
        Assert.AreEqual("DontDestroyOnLoad", inventory.transform.root.gameObject.scene.name);
        Assert.IsNotNull(EventSystem.current);
        Assert.AreEqual(inventory.transform.root, EventSystem.current.transform.root);
    }

    [UnityTest]
    public IEnumerator DuplicateEventSystemCleanupPreservesUnrelatedSceneObjects()
    {
        var inventory = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("InventoryController"));
        var host = new GameObject("Shared input host");
        host.SetActive(false);
        var child = new GameObject("Unrelated scene content");
        child.transform.SetParent(host.transform);
        host.AddComponent<EventSystem>().enabled = false;
        host.AddComponent<StandaloneInputModule>().enabled = false;
        host.SetActive(true);
        Call(inventory, "EnsureSingleEventSystem");
        yield return null;
        Assert.IsTrue(host != null, "Removing duplicate input must preserve its host.");
        Assert.IsTrue(child != null, "Removing duplicate input must preserve scene children.");
        Assert.IsNull(host.GetComponent<EventSystem>());
        Assert.IsNull(host.GetComponent<BaseInputModule>());
        Assert.AreEqual(inventory.transform.root, EventSystem.current.transform.root);
        UnityEngine.Object.Destroy(host);
    }

    [Test]
    public void FacingPreservesPlayerScaleAndMirrorsCombatSockets()
    {
        Vector3 authoredScale = player.transform.localScale;
        Transform sword = player.GetComponentInChildren(Script("attackhitbox6")).transform;

        Call(player, "SetFacing", -1f);
        Assert.AreEqual(Mathf.Abs(authoredScale.x), Mathf.Abs(player.transform.localScale.x), 0.001f);
        Assert.AreEqual(authoredScale.y, player.transform.localScale.y, 0.001f);
        Assert.Less(sword.position.x, player.transform.position.x);

        Call(player, "SetFacing", 1f);
        Assert.AreEqual(Mathf.Abs(authoredScale.x), player.transform.localScale.x, 0.001f);
        Assert.Greater(sword.position.x, player.transform.position.x);

        Transform fireSpawn = (Transform)Get(boss, "fireSpawnPoint");
        player.transform.position = boss.transform.position + Vector3.left * 10f;
        Call(boss, "FacePlayer");
        Assert.Less(fireSpawn.localPosition.x, 0f);
        player.transform.position = boss.transform.position + Vector3.right * 10f;
        Call(boss, "FacePlayer");
        Assert.Greater(fireSpawn.localPosition.x, 0f);
    }

    [Test]
    public void DamageCannotHealOrReduceHealthBelowZero()
    {
        int health = (int)Get(boss, "currentHealth");
        Call(boss, "TakeDamage", -20);
        Assert.AreEqual(health, Get(boss, "currentHealth"));
        Call(boss, "TakeDamage", 10000);
        Assert.AreEqual(0, Get(boss, "currentHealth"));
        Assert.AreEqual(true, Get(boss, "isDead"));
        Assert.IsFalse(boss.GetComponent<Rigidbody2D>().simulated);
    }

    [Test]
    public void HealthThresholdsAdvanceWithoutRegressing()
    {
        SetBossHealth(0.6f);
        Call(boss, "Update");
        Assert.AreEqual(2, Get(machine, "phase"));
        Assert.AreEqual(0f, boss.GetComponent<Rigidbody2D>().gravityScale);
        SetBossHealth(0.3f);
        Call(boss, "Update");
        Assert.AreEqual(3, Get(machine, "phase"));
        Assert.AreEqual(false, Get(boss, "isFlying"));
        SetBossHealth(0.9f);
        Call(boss, "Update");
        Assert.AreEqual(3, Get(machine, "phase"));
    }

    [Test]
    public void OneBossHealthBarTracksDamageAcrossPhases()
    {
        MonoBehaviour ui = boss.GetComponent(Script("ChronovarBossHealthUI")) as MonoBehaviour;
        Assert.IsNotNull(ui);
        Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType(Script("ChronovarBossHealthUI")).Length);
        Assert.AreEqual(1f, Get(ui, "HealthRatio"));

        int max = (int)Get(boss, "maxHealth");
        Call(boss, "TakeDamage", max / 4);
        Assert.AreEqual(max - max / 4, Get(boss, "currentHealth"));
        Assert.AreEqual(0.75f, Get(ui, "HealthRatio"));
        RectTransform fill = ui.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "Health Fill");
        Assert.AreEqual(0.75f, fill.anchorMax.x, 0.001f);

        SetBossHealth(0.3f);
        Call(boss, "Update");
        Call(ui, "Refresh");
        Assert.AreEqual(3, Get(machine, "phase"));
        Assert.AreEqual(0.3f, Get(ui, "HealthRatio"));
        Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType(Script("ChronovarBossHealthUI")).Length);
    }

    [UnityTest]
    public IEnumerator IdleBreathingKeepsFeetPlanted()
    {
        Animator animator = boss.GetComponentInChildren<Animator>();
        Transform visual = boss.transform.Find("Visual");
        animator.Play("ChronovarIdle", 0, 0f);
        animator.Update(0f);
        Call(visual.GetComponent(Script("ChronovarVisualStabilizer")), "ApplyCurrentSprite");
        float minScale = float.MaxValue;
        float maxScale = float.MinValue;
        float minPosition = float.MaxValue;
        float maxPosition = float.MinValue;
        float deadline = Time.time + 1.6f;
        while (Time.time < deadline)
        {
            minScale = Mathf.Min(minScale, visual.localScale.y);
            maxScale = Mathf.Max(maxScale, visual.localScale.y);
            var renderer = visual.GetComponent<SpriteRenderer>();
            float feet = renderer.sprite.vertices.Min(v => v.y) * visual.localScale.y + visual.localPosition.y;
            minPosition = Mathf.Min(minPosition, feet);
            maxPosition = Mathf.Max(maxPosition, feet);
            yield return null;
        }
        Assert.Greater(maxScale - minScale, 0.05f);
        Assert.Less(maxPosition - minPosition, 0.02f, "Breathing must not lift the feet.");
    }

    [UnityTest]
    public IEnumerator PlayerAttackCooldownRejectsRapidRepeatRequests()
    {
        player.enabled = true;
        Call(player, "Attack");
        Assert.AreEqual(true, Get(player, "isAttacking"));
        yield return new WaitForSeconds(0.4f);
        Assert.AreEqual(false, Get(player, "isAttacking"));

        Call(player, "Attack");
        Assert.AreEqual(false, Get(player, "isAttacking"), "A second request inside the cooldown must be rejected.");
        yield return new WaitForSeconds(0.3f);
        Call(player, "Attack");
        Assert.AreEqual(true, Get(player, "isAttacking"));
        yield return new WaitForSeconds(0.4f);
    }

    [Test]
    public void FlightOutlastsNonstopSwingsLongEnoughToDive()
    {
        // At 100 health a player who only mashed attack ended phase 2 before the dive.
        float flightHealth = (int)Get(boss, "maxHealth") * ((float)Get(boss, "phase2Threshold") - (float)Get(boss, "phase3Threshold"));
        float flight = flightHealth / (int)Get(player, "AttackDamage") * (float)Get(player, "level5AttackInterval");
        var phaseTwo = Get(machine, "phase2State");
        float cooldown = (float)phaseTwo.GetType().GetField("attackCooldown", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(phaseTwo);
        float breath = ((Animator)Get(boss, "anim")).runtimeAnimatorController.animationClips
            .First(clip => clip.name == "chronovarFlyAttack").length;
        Assert.Greater(flight, cooldown * 2f + breath);
    }

    [Test]
    public void LargeHitCanSkipDirectlyToPhaseThree()
    {
        SetBossHealth(0.3f);
        Call(boss, "Update");
        Assert.AreEqual(3, Get(machine, "phase"));
        Assert.AreEqual(1f, boss.GetComponent<Rigidbody2D>().gravityScale);
    }

    [UnityTest]
    public IEnumerator TransitionCancelsBreathAndOldAttackCompletion()
    {
        Phase(2);
        Attack("FireBreathRoutine");
        var breath = (MonoBehaviour)Get(boss, "fireBreath");
        yield return new WaitForSeconds(0.4f);
        Assert.IsTrue(((Collider2D)Get(breath, "breathCollider")).enabled);
        Phase(3);
        Assert.IsFalse(((Collider2D)Get(breath, "breathCollider")).enabled);
        yield return new WaitForSeconds(1.4f);
        Assert.AreEqual(3, Get(machine, "phase"));
        Assert.AreEqual(false, Get(boss, "isFlying"));
        Assert.AreEqual(1f, boss.GetComponent<Rigidbody2D>().gravityScale);
    }

    [UnityTest]
    public IEnumerator LandingRetainsDownwardVelocityDuringUpdateAndFinishes()
    {
        boss.enabled = true;
        boss.transform.position += Vector3.up * 15f;
        Physics2D.SyncTransforms();
        Attack("LandRoutine");
        Call(boss, "Update");
        Assert.Less(boss.GetComponent<Rigidbody2D>().velocity.y, 0f);
        yield return new WaitForSeconds(4.2f);
        Assert.AreEqual(false, Get(boss, "isLanding"));
        Assert.AreEqual(false, Get(boss, "isAttacking"));
        Assert.AreEqual(true, Call(boss, "CheckGrounded"), "Landing must finish on the floor, not just time out.");
    }

    [UnityTest]
    public IEnumerator TailDealsDamageAtMeleeRangeWithoutBodyContact()
    {
        player.transform.position = boss.transform.position + Vector3.left * 7f;
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        boss.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
        Set(player, "isImmune", false);
        Set(player, "health", 100f);
        yield return Attack("Phase1TailRoutine");
        Assert.AreEqual(90f, Get(player, "health"));
        Assert.AreEqual(false, Get(boss, "isAttacking"));
    }

    [UnityTest]
    public IEnumerator BiteIsAnAvailableFrameTimedPhaseOneAttack()
    {
        Assert.AreEqual(3, Get(Get(machine, "phase1State"), "NumberOfAttacks"));
        player.transform.position = boss.transform.position + Vector3.left * 4f;
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        Set(player, "isImmune", false);
        Set(player, "health", 100f);
        yield return Attack("Phase1BiteRoutine");
        Assert.AreEqual(90f, Get(player, "health"));
        Assert.AreEqual(false, Get(boss, "isAttacking"));
    }

    [UnityTest]
    public IEnumerator TailHitAreaRejectsAPlayerOutsideItsVisibleReach()
    {
        player.transform.position = boss.transform.position + Vector3.left * 20f;
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        Set(player, "isImmune", false);
        Set(player, "health", 100f);
        yield return Attack("Phase1TailRoutine");
        Assert.AreEqual(100f, Get(player, "health"));
    }

    [UnityTest]
    public IEnumerator DeathCancelsAnAttackBeforeItCanHit()
    {
        player.transform.position = boss.transform.position + Vector3.left * 7f;
        Set(player, "isImmune", false);
        Set(player, "health", 100f);
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        Physics2D.SyncTransforms();
        Attack("Phase1TailRoutine");
        Assert.AreEqual(true, Get(boss, "isAttacking"));
        Call(boss, "TakeDamage", 10000);
        Assert.AreEqual(false, Get(boss, "isAttacking"));
        yield return new WaitForSeconds(1.1f);
        Assert.AreEqual(100f, Get(player, "health"));
    }

    [Test]
    public void PhaseOneClosesGapsWithLungeAndVariesCloseAttacks()
    {
        var phase = Get(machine, "phase1State");
        int last = (int)Call(phase, "ChooseAttack", 9f);
        Assert.AreEqual(1, last, "Only the lunge covers a nine-unit gap.");
        for (int i = 0; i < 3; i++)
        {
            int attack = (int)Call(phase, "ChooseAttack", 5f);
            Assert.That(attack, Is.EqualTo(0).Or.EqualTo(2), "A close attack must be a sweep or bite.");
            Assert.AreNotEqual(last, attack, "Repeated attack at close range.");
            last = attack;
        }
    }

    [UnityTest]
    public IEnumerator PhaseThreePursuesDistantPlayerDuringCooldown()
    {
        Phase(3);
        float deadline = Time.realtimeSinceStartup + 5f;
        while ((bool)Get(boss, "isAttacking") && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.IsFalse((bool)Get(boss, "isAttacking"), "Phase three entry did not finish.");

        player.transform.position = boss.transform.position + Vector3.left * 15f;
        var body = boss.GetComponent<Rigidbody2D>();
        body.velocity = Vector2.zero;
        Call(Get(machine, "phase3State"), "UpdateState");
        Assert.Less(body.velocity.x, 0f, "Chronovar should pursue the player before the next attack.");
        Assert.IsFalse((bool)Get(boss, "isAttacking"));
    }

    [Test]
    public void SweepTrailMirrorsAndReachesBothEdgesOnlyDuringTheStrike()
    {
        var renderer = (SpriteRenderer)Get(boss, "spriteRenderer");
        var anim = (Animator)Get(boss, "anim");
        var visual = renderer.GetComponent(Script("ChronovarVisualStabilizer"));
        float reach = (float)Get(boss, "TailReach");
        Set(boss, "isAttacking", true);
        foreach (bool right in new[] { true, false })
        {
            renderer.flipX = right;
            anim.Play("chronoSweep", 0, 0.55f);
            anim.Update(0f);
            Call(visual, "LateUpdate");
            var trail = boss.transform.Find("Chronovar strike").GetComponent<LineRenderer>();
            Assert.IsTrue(trail.enabled);
            float direction = right ? 1f : -1f;
            Assert.AreEqual(boss.transform.position.x - direction * reach, trail.GetPosition(0).x, 0.01f);
            Assert.AreEqual(boss.transform.position.x + direction * reach, trail.GetPosition(trail.positionCount - 1).x, 0.01f);
            anim.Play("chronoSweep", 0, 0.9f);
            anim.Update(0f);
            Call(visual, "LateUpdate");
            Assert.IsFalse(trail.enabled);
        }
    }

    [Test]
    public void DistantPlayerDoesNotTriggerStationaryMeleeAttacks()
    {
        player.transform.position = boss.transform.position + Vector3.left * 50f;
        var phase = Get(machine, "phase1State");
        phase.GetType().GetField("attackTimer", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(phase, 0f);
        Call(phase, "UpdateState");
        Assert.AreEqual(false, Get(boss, "isAttacking"));
        float speed = (float)Get(boss, "moveSpeed");
        Assert.Less(boss.GetComponent<Rigidbody2D>().velocity.x, -speed);
        player.transform.position = boss.transform.position + Vector3.left * 9f;
        Call(boss, "GroundMove");
        Assert.AreEqual(-speed, boss.GetComponent<Rigidbody2D>().velocity.x, 0.01f);
    }

    [UnityTest]
    public IEnumerator DiveBombFinishesAndDealsImpactDamage()
    {
        Phase(2);
        player.transform.position = boss.transform.position + Vector3.left * 5f;
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        Physics2D.SyncTransforms();
        Set(player, "isImmune", false);
        Set(player, "health", 100f);
        yield return Attack("DiveBombRoutine");
        Assert.AreEqual(65f, Get(player, "health"));
        Assert.AreEqual(false, Get(boss, "isAttacking"));
        Assert.AreEqual(false, Get(boss, "isLanding"));
    }

    private void FreezePlayerOnLavaTarget()
    {
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        // The scene spawns Atreus airborne. A frozen body never falls into the impact circle.
        Vector2 target = (Vector2)Call(boss, "GetGroundPoint", boss.transform.position.x - 5f);
        float footOffset = player.transform.position.y - player.GetComponent<Collider2D>().bounds.min.y;
        player.transform.position = target + Vector2.up * footOffset;
        Physics2D.SyncTransforms();
    }

    [UnityTest]
    public IEnumerator ConsecutiveLavaAttacksEachWarnAndDealDamage()
    {
        Set(machine, "phase", 3);
        FreezePlayerOnLavaTarget();
        Set(player, "isImmune", false);
        Set(player, "health", 100f);
        Set(boss, "lavaWarningDuration", 0.12f);
        Set(boss, "lavaSpawnHeight", 2f);
        Set(boss, "lavaFallSpeed", 25f);
        for (int cast = 1; cast <= 2; cast++)
        {
            Set(player, "isImmune", false);
            Coroutine attack = Attack("Phase3Attack1Routine");
            yield return null;
            Assert.IsNotNull(GameObject.Find("Lava Warning"), "Cast " + cast);
            yield return attack;
            Assert.AreEqual(100f - cast * (int)Get(boss, "lavaDamage"), Get(player, "health"));
            Assert.AreEqual(false, Get(boss, "isAttacking"));
            Assert.AreEqual(0, Get(boss, "ActiveHazardCount"));
        }
    }

    [UnityTest]
    public IEnumerator PlayerCanDodgeLockedLavaTarget()
    {
        Set(machine, "phase", 3);
        FreezePlayerOnLavaTarget();
        Set(player, "isImmune", false);
        Set(player, "health", 100f);
        Set(boss, "lavaWarningDuration", 0.2f);
        Set(boss, "lavaSpawnHeight", 2f);
        Set(boss, "lavaFallSpeed", 25f);
        Coroutine attack = Attack("Phase3Attack1Routine");
        yield return null;
        GameObject marker = GameObject.Find("Lava Warning");
        Assert.IsNotNull(marker);
        float lockedX = marker.transform.position.x;
        player.transform.position += Vector3.right * 12f;
        Physics2D.SyncTransforms();
        yield return attack;
        Assert.AreEqual(100f, Get(player, "health"));
        Assert.Greater(Mathf.Abs(player.transform.position.x - lockedX), 0.1f);
    }

    [UnityTest]
    public IEnumerator BossDeathCleansWarningsAndProjectiles()
    {
        Set(machine, "phase", 3);
        Set(boss, "lavaWarningDuration", 1f);
        Attack("Phase3Attack1Routine");
        yield return null;
        Assert.Greater((int)Get(boss, "ActiveHazardCount"), 0);
        Call(boss, "TakeDamage", 10000);
        yield return null;
        Assert.AreEqual(0, Get(boss, "ActiveHazardCount"));
        Assert.IsNull(GameObject.Find("Lava Warning"));
    }

    [Test]
    public void ActiveBossSpritesHaveOneImportScaleAndAttacksDoNotLoop()
    {
        Animator animator = boss.GetComponentInChildren<Animator>();
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            bool locomotion = clip.name == "ChronovarIdle" || clip.name == "ChronovarWalk" || clip.name == "chronovflyinh";
            Assert.AreEqual(locomotion, clip.isLooping, clip.name);
        }
        Assert.AreEqual(70f, Get(boss.GetComponentInChildren<SpriteRenderer>().sprite, "pixelsPerUnit"));

        foreach (AnimationClip clip in player.GetComponent<Animator>().runtimeAnimatorController.animationClips)
        {
            if (clip.name == "AtreusAttacks16" || clip.name == "Atreusairattack6")
                Assert.IsFalse(clip.isLooping, clip.name + " must fire its hit event only once per input.");
        }
    }

    private static readonly (string state, string sheet, bool airborne)[] Poses =
    {
        ("ChronovarIdle", "ChronovarIdle_Consistent", false),
        ("chronobite", "ChronovarBite_Consistent", false),
        ("ChronovarWalk", "ChronovarGround", false),
        ("chronovarlunge", "ChronovarLunge", false),
        ("chronovarRoar", "ChronovarRoar", false),
        ("chronoSweep", "ChronovarSweep", false),
        ("chronovflyinh", "ChronovarFlight", true),
        ("chronovarFlyAttack", "ChronovarFlight", true),
        ("chronoDiveBomb", "ChronovarDescent", true),
        ("chronoBOMB", "ChronovarDescent", false)
    };

    private static void CheckPoseRig(MonoBehaviour dragon)
    {
        Transform visual = dragon.transform.Find("Visual");
        Assert.IsNotNull(visual);
        var animator = visual.GetComponent<Animator>();
        var renderer = visual.GetComponent<SpriteRenderer>();
        var stabilizer = visual.GetComponent(Script("ChronovarVisualStabilizer"));
        Assert.IsNotNull(stabilizer);
        Assert.AreSame(animator, Get(dragon, "anim"));
        Assert.AreSame(renderer, Get(dragon, "spriteRenderer"));
        var body = dragon.GetComponent<BoxCollider2D>();
        float floor = body.offset.y - body.size.y * 0.5f;
        float hover = (float)Get(stabilizer, "flyingAnchorY");
        Assert.AreEqual(floor, (float)Get(stabilizer, "groundedAnchorY"), 0.001f);
        var scales = new Dictionary<string, Vector3>();

        foreach (var pose in Poses)
        {
            AnimationClip clip = animator.runtimeAnimatorController.animationClips.Single(c => c.name == pose.state);
            int samples = Mathf.Max(30, Mathf.CeilToInt(clip.length * clip.frameRate));
            for (int frame = 0; frame < samples; frame++)
            {
                animator.Play(pose.state, 0, (frame + 0.01f) / samples);
                animator.Update(0f);
                Call(stabilizer, "ApplyCurrentSprite");
                string context = $"{dragon.gameObject.scene.name} / {pose.state} sample {frame}";
                Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(pose.state), context);
                Assert.IsNotNull(renderer.sprite, context);
                Assert.AreEqual(pose.sheet, renderer.sprite.texture.name, context);
                Assert.AreEqual(70f, renderer.sprite.pixelsPerUnit, context);
                Assert.Greater(visual.lossyScale.y, 0f, context);
                Assert.AreEqual(visual.lossyScale.x, visual.lossyScale.y, 0.001f, context);
                // The bite and idle sheets share a reference body size. Wing tips,
                // tail swings and crouches must not set scale from their silhouettes.
                string family = pose.state == "chronobite" ? "ChronovarIdle_Consistent" : pose.sheet;
                if (!scales.ContainsKey(family)) scales.Add(family, visual.localScale);
                Assert.Less(Vector3.Distance(scales[family], visual.localScale), 0.001f, context);
                float anchor = visual.localPosition.y;
                if (pose.airborne)
                    Assert.AreEqual(hover, anchor, 0.15f, context);
                else if (pose.state == "ChronovarIdle" || pose.state == "chronobite")
                    Assert.AreEqual(floor, anchor + renderer.sprite.vertices.Min(v => v.y) * visual.localScale.y, 0.02f, context);
                else
                    Assert.AreEqual(floor, anchor, 0.02f, context);
            }
        }

        animator.Play("ChronovarIdle", 0, 0f);
        animator.Update(0f);
        Call(stabilizer, "ApplyCurrentSprite");
    }

    [Test]
    public void EachPoseKeepsItsAuthoredBodyScaleAndAnchor()
    {
        CheckPoseRig(boss);
    }

    [Test]
    public void FlightJawTracksTheHeadAndMirrorsOnEveryFrame()
    {
        var breath = (MonoBehaviour)Get(boss, "fireBreath");
        var animator = (Animator)Get(boss, "anim");
        var renderer = (SpriteRenderer)Get(boss, "spriteRenderer");
        var stabilizer = renderer.GetComponent(Script("ChronovarVisualStabilizer"));
        var checkedPoses = new HashSet<string>();
        foreach (string state in new[] { "chronovflyinh", "chronovarFlyAttack" })
        {
            var clip = animator.runtimeAnimatorController.animationClips.Single(c => c.name == state);
            int frames = Mathf.CeilToInt(clip.length * clip.frameRate);
            for (int i = 0; i < frames; i++)
            {
                animator.Play(state, 0, (i + 0.01f) / frames);
                animator.Update(0f);
                Call(stabilizer, "ApplyCurrentSprite");
                Sprite sprite = renderer.sprite;
                checkedPoses.Add(sprite.name);
                renderer.flipX = false;
                Call(breath, "AlignMouth");
                Vector2 left = renderer.transform.InverseTransformPoint(breath.transform.position);
                Vector2 pixel = left * sprite.pixelsPerUnit + sprite.pivot;
                Assert.Less(left.x, 0f, sprite.name);
                // The snout sits near the left edge, above the torso pivot.
                // Allow a few pixels either side of the painted jaw as it opens.
                Assert.That(pixel.x, Is.InRange(20f, 55f), sprite.name);
                Assert.That(pixel.y - sprite.pivot.y, Is.InRange(40f, 80f), sprite.name);
                renderer.flipX = true;
                Call(breath, "AlignMouth");
                Vector2 right = renderer.transform.InverseTransformPoint(breath.transform.position);
                Assert.AreEqual(-left.x, right.x, 0.001f, sprite.name);
                Assert.AreEqual(left.y, right.y, 0.001f, sprite.name);
            }
        }
        CollectionAssert.AreEquivalent(Enumerable.Range(0, 12).Select(i => $"ChronovarFlight_{i:00}"), checkedPoses);
    }

    [UnityTest]
    public IEnumerator ChronovarIdleSourceFramesKeepStablePaintedBounds()
    {
        Animator animator = boss.GetComponentInChildren<Animator>();
        SpriteRenderer renderer = boss.GetComponentInChildren<SpriteRenderer>();
        float minWidth = float.MaxValue;
        float maxWidth = 0f;
        float minHeight = float.MaxValue;
        float maxHeight = 0f;

        for (int frame = 0; frame < 12; frame++)
        {
            animator.Play("ChronovarIdle", 0, (frame + 0.01f) / 12f);
            animator.Update(0f);
            Assert.AreEqual("ChronovarIdle_Consistent", renderer.sprite.texture.name);
            Vector2[] vertices = renderer.sprite.vertices;
            float width = vertices.Max(v => v.x) - vertices.Min(v => v.x);
            float height = vertices.Max(v => v.y) - vertices.Min(v => v.y);
            minWidth = Mathf.Min(minWidth, width);
            maxWidth = Mathf.Max(maxWidth, width);
            minHeight = Mathf.Min(minHeight, height);
            maxHeight = Mathf.Max(maxHeight, height);
        }

        Assert.LessOrEqual(maxWidth / minWidth, 1.03f, "Idle width drifted by more than 3%.");
        Assert.LessOrEqual(maxHeight / minHeight, 1.03f, "Idle height drifted by more than 3%.");
        yield return null;
    }

    [UnityTest]
    public IEnumerator OnePlayerInputProducesOneAnimationDrivenBossHit()
    {
        var hitbox = player.GetComponentInChildren(Script("attackhitbox6"));
        Collider2D hitboxCollider = hitbox.GetComponent<Collider2D>();
        Collider2D bossCollider = boss.GetComponent<Collider2D>();
        boss.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        Vector3 hitboxOffset = hitboxCollider.bounds.center - player.transform.position;
        player.transform.position = bossCollider.bounds.center - hitboxOffset;
        Physics2D.SyncTransforms();

        int startHealth = (int)Get(boss, "currentHealth");
        int damage = (int)Get(player, "AttackDamage");
        player.enabled = true;
        Call(player, "Attack");

        float deadline = Time.realtimeSinceStartup + 2f;
        while ((int)Get(boss, "currentHealth") == startHealth && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.AreEqual(startHealth - damage, Get(boss, "currentHealth"), "The animation event should connect once.");

        deadline = Time.realtimeSinceStartup + 1.3f;
        while (Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(startHealth - damage, Get(boss, "currentHealth"), "A looping attack clip must not re-arm the same swing.");
    }

    [UnityTest]
    public IEnumerator PhaseThreeStateMachineSchedulesAnAttack()
    {
        boss.enabled = true;
        machine.enabled = true;
        var phase3 = Get(machine, "phase3State");
        Set(phase3, "attackCooldown", 0.05f);
        Set(boss, "lavaWarningDuration", 0.15f);
        Set(boss, "lavaVolleyWarningDuration", 0.15f);
        Set(boss, "lavaSpawnHeight", 1f);
        Set(boss, "lavaFallSpeed", 30f);
        // Clear any Loop 1 swings left by earlier tests so Phase 3 schedules lava
        // immediately instead of summoning a past self before its first cast.
        var loopMemory = Script("LoopMemory").GetMethod("Begin");
        loopMemory.Invoke(null, new object[] { 1 });
        loopMemory.Invoke(null, new object[] { 2 });
        Phase(3);
        float timeout = 5f;
        while (GameObject.Find("Lava Warning") == null && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        Assert.IsNotNull(GameObject.Find("Lava Warning"));
    }

    [Test]
    public void PlayerMeleeHitsBossOnlyOncePerEnabledSwing()
    {
        var hitbox = player.GetComponentInChildren(Script("attackhitbox6"));
        var collider = boss.GetComponent<Collider2D>();
        int health = (int)Get(boss, "currentHealth");
        int damage = (int)Get(player, "AttackDamage");
        Call(hitbox, "EnableDamage");
        Call(hitbox, "DealDamage", collider);
        Call(hitbox, "DealDamage", collider);
        Assert.AreEqual(health - damage, Get(boss, "currentHealth"));
        Assert.AreEqual(0f, Time.timeScale, "A successful melee hit must pause gameplay.");
        Call(hitbox, "EnableDamage");
        Call(hitbox, "DealDamage", collider);
        Assert.AreEqual(health - damage * 2, Get(boss, "currentHealth"));
    }

    [UnityTest]
    public IEnumerator OtherLevelFiveScenesCanAttackWithoutAnimatorErrors()
    {
        foreach (string scene in new[] { "LV5Scene1Final", "LV5SceneFight2" })
        {
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            var p = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Atreus5"));
            Assert.IsNotNull(p);
            if (scene == "LV5Scene1Final")
            {
                Assert.AreEqual(0f, Time.timeScale);
                yield return new WaitForSecondsRealtime(4.3f);
                Assert.AreEqual(1f, Time.timeScale);
            }
            Call(p, "Attack");
            Assert.IsTrue(p.GetComponent<Animator>().GetBool("isAttacking"));
            yield return new WaitForSeconds(0.45f);
            Assert.AreEqual(false, Get(p, "isAttacking"));
            Assert.AreEqual(scene, p.gameObject.scene.name);

            var otherBoss = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
            Assert.IsNotNull(otherBoss);
            Assert.IsNull(otherBoss.GetComponent<SpriteRenderer>());
            Assert.IsNull(otherBoss.GetComponent<Animator>());
            CheckPoseRig(otherBoss);
            var lava = (GameObject)Get(otherBoss, "lavaProjectilePrefab");
            Assert.IsTrue(lava.GetComponent<Collider2D>().isTrigger);
            Assert.AreEqual(RigidbodyType2D.Kinematic, lava.GetComponent<Rigidbody2D>().bodyType);
        }
    }

    [UnityTest]
    public IEnumerator PerfectDodgeSlowsAndPowersExactlyOneSwing()
    {
        player.enabled = true;
        Set(player,"isImmune",false);
        Call(player,"TryDodge");
        Call(player,"TakeDamage",10);
        Assert.AreEqual(100f, Get(player,"health"));
        Assert.AreEqual(.3f,Time.timeScale,.01f);
        Assert.IsTrue((bool)Get(player,"Empowered"));
        yield return new WaitForSecondsRealtime(.85f);
        Assert.AreEqual(1f,Time.timeScale);
        Assert.AreEqual(fixedStep,Time.fixedDeltaTime);
        Call(player,"Attack");
        Assert.IsTrue((bool)Get(player,"StrikeEmpowered"));
        Assert.AreEqual(Mathf.CeilToInt((int)Get(player,"AttackDamage")*2.5f), Get(player,"StrikeDamage"));
        yield return new WaitForSeconds(.75f);
        Call(player,"Attack");
        Assert.IsTrue((bool)Get(player,"isAttacking"));
        Assert.IsFalse((bool)Get(player,"StrikeEmpowered"));
    }

    private const string HeroArtPath = "Level5Art/Atreus-hero";
    private const string DodgeArtPath = "Level5Art/Atreus-dodge";

    private static Sprite RequiredArt(string path)
    {
        var art = Resources.Load<Sprite>(path);
        Assert.IsNotNull(art, "Missing sprite Resources/" + path + "; gameplay silently falls back to the live frame.");
        return art;
    }

    private static void AssertCinemaHeroSprite(GameObject shot, Sprite heroArt, string shotName)
    {
        Assert.IsNotNull(shot, shotName + " never started.");
        Assert.IsTrue(shot.GetComponentsInChildren<UnityEngine.UI.Image>(true)
            .Any(image => image.enabled && image.gameObject.activeInHierarchy && image.sprite == heroArt),
            shotName + " must show the painted hero, not the live gameplay frame.");
    }

    private static IEnumerator AssertCinemaShowsHero(string shotName, Sprite heroArt)
    {
        // Cinematics run at timeScale 0, so wait in real time.
        GameObject shot = null;
        float deadline = Time.realtimeSinceStartup + 3f;
        while ((shot = GameObject.Find(shotName)) == null && Time.realtimeSinceStartup < deadline) yield return null;
        AssertCinemaHeroSprite(shot, heroArt, shotName);
    }

    [UnityTest]
    public IEnumerator OpeningCinematicShowsPaintedHeroArt()
    {
        Sprite heroArt = RequiredArt(HeroArtPath);
        yield return SceneManager.LoadSceneAsync("LV5Scene1Final");
        yield return AssertCinemaShowsHero("HourCinema_0", heroArt);
    }

    [UnityTest]
    public IEnumerator DeathCinematicShowsPaintedHeroArt()
    {
        Sprite heroArt = RequiredArt(HeroArtPath);
        Set(player, "health", 1f);
        Set(player, "isImmune", false);
        Script("LevelFiveRun").GetMethod("Hit").Invoke(null, new object[] { player, 10, "Test taunt" });
        yield return AssertCinemaShowsHero("HourCinema_3", heroArt);
    }

    // Fixed frame steps: a 0.5s dodge spans 30 frames, so a hitch cannot end it between samples.
    private IEnumerator PrepareDodge()
    {
        Time.captureDeltaTime = 1f / 60f;
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        Set(player, "dodgeDuration", 0.5f);
        player.enabled = true;
        yield return null;
    }

    private IEnumerator AssertLiveSpriteReturns(Sprite art)
    {
        var sr = (SpriteRenderer)Get(player, "sr");
        float deadline = Time.realtimeSinceStartup + 3f;
        while (((bool)Get(player, "IsDodging") || (bool)Get(player, "isAttacking")) && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.IsFalse((bool)Get(player, "IsDodging"));
        Assert.IsFalse((bool)Get(player, "isAttacking"));
        yield return null;
        yield return null;
        Assert.IsTrue(player.GetComponent<Animator>().enabled);
        Assert.IsNotNull(sr.sprite);
        Assert.AreNotEqual(art, sr.sprite, "The live animation must return after the dodge.");
    }

    [UnityTest]
    public IEnumerator DodgeShowsDodgeArtThenHandsSpriteBackToAnimator()
    {
        Sprite art = RequiredArt(DodgeArtPath);
        var sr = (SpriteRenderer)Get(player, "sr");
        var animator = player.GetComponent<Animator>();
        yield return PrepareDodge();
        Assert.AreNotEqual(art, sr.sprite, "The dodge pose must not show before a dodge.");

        // TryDodge is what the F key calls; legacy Input cannot be simulated here.
        Call(player, "TryDodge");
        Assert.IsTrue((bool)Get(player, "IsDodging"));
        int frames = 0;
        float deadline = Time.realtimeSinceStartup + 3f;
        yield return null;
        // Sampled after Update, before the animator writes: this is the frame LateUpdate last presented.
        while ((bool)Get(player, "IsDodging") && Time.realtimeSinceStartup < deadline)
        {
            frames++;
            Assert.AreEqual(art, sr.sprite, "The animator overwrote the dodge pose mid-dodge.");
            Assert.IsTrue(animator.enabled, "The animator keeps running underneath the dodge pose.");
            Assert.AreNotEqual(art, Get(player, "PoseSprite"), "Echoes must record the live frame, not the dodge art.");
            yield return null;
        }
        Assert.Greater(frames, 0, "The dodge ended before a single frame was presented.");

        yield return AssertLiveSpriteReturns(art);
    }

    [UnityTest]
    public IEnumerator DisablingPlayerMidDodgeRestoresLiveSprite()
    {
        Sprite art = RequiredArt(DodgeArtPath);
        var sr = (SpriteRenderer)Get(player, "sr");
        yield return PrepareDodge();
        Call(player, "TryDodge");
        for (int i = 0; i < 10; i++) yield return null;
        Assert.AreEqual(art, sr.sprite, "Precondition: the dodge pose is showing.");
        // Death, scene exits and cinematics disable the player; its LateUpdate stops with it.
        player.enabled = false;
        Assert.AreNotEqual(art, sr.sprite);
        yield return null;
        Assert.IsTrue(player.GetComponent<Animator>().enabled);
        Assert.IsNotNull(sr.sprite);
        Assert.AreNotEqual(art, sr.sprite, "A disabled player must not freeze in the dodge pose.");
    }

    [UnityTest]
    public IEnumerator DodgeInterruptingAnAttackShowsDodgeArtThenRestoresLiveSprite()
    {
        Sprite art = RequiredArt(DodgeArtPath);
        var sr = (SpriteRenderer)Get(player, "sr");
        yield return PrepareDodge();
        Call(player, "Attack");
        yield return null;
        Assert.IsTrue((bool)Get(player, "isAttacking"));
        Call(player, "TryDodge");
        Assert.IsFalse((bool)Get(player, "isAttacking"), "The dodge must cancel the swing.");
        yield return null;
        Assert.AreEqual(art, sr.sprite);
        yield return AssertLiveSpriteReturns(art);
    }

    [UnityTest]
    public IEnumerator AttackInterruptingADodgeShowsLiveFrames()
    {
        Sprite art = RequiredArt(DodgeArtPath);
        var sr = (SpriteRenderer)Get(player, "sr");
        yield return PrepareDodge();
        Call(player, "TryDodge");
        for (int i = 0; i < 5; i++) yield return null;
        Assert.AreEqual(art, sr.sprite);
        Call(player, "Attack");
        Assert.IsTrue((bool)Get(player, "isAttacking"));
        yield return null;
        while ((bool)Get(player, "isAttacking"))
        {
            Assert.AreNotEqual(art, sr.sprite, "A swing must not be covered by dodge art.");
            yield return null;
        }
        yield return AssertLiveSpriteReturns(art);
    }

    [UnityTest]
    public IEnumerator SwingShowsTheSlashEffect()
    {
        var slash = (GameObject)Get(player, "slashVFX");
        Assert.IsTrue(slash != null);
        player.enabled = true;
        yield return null;
        Assert.IsFalse(slash.activeSelf, "No slash before a swing.");
        Call(player, "Attack");
        float deadline = Time.realtimeSinceStartup + 2f;
        while (!slash.activeSelf && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsTrue(slash.activeSelf, "The strike must show the slash effect.");
        yield return new WaitForSeconds(0.45f);
        Assert.IsFalse(slash.activeSelf, "The slash must not outlive the swing.");
    }

    [UnityTest]
    public IEnumerator FinalLoopShattersOnceThenReleasesTheBoss()
    {
        yield return SceneManager.LoadSceneAsync("LV5SceneFight2");
        yield return null;
        var dragon = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
        var actor = (MonoBehaviour)((Transform)Get(dragon,"player")).GetComponent(Script("Atreus5"));
        Set(actor,"health",500f);
        Set(actor,"maxHealth",500f);
        Set(dragon,"currentHealth",15);
        yield return null;
        yield return null;
        var shields = Script("ChronovarHourShatter").GetMethod("Shields");
        Assert.IsTrue((bool)shields.Invoke(null,new object[]{dragon}));
        var blade = actor.GetComponentInChildren(Script("attackhitbox6"));
        Call(blade,"EnableDamage");
        Call(blade,"DealDamage",dragon.GetComponent<Collider2D>());
        Assert.AreEqual(15,Get(dragon,"currentHealth"));
        float deadline = Time.realtimeSinceStartup + 9f;
        while ((bool)shields.Invoke(null,new object[]{dragon}) && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.IsFalse((bool)shields.Invoke(null,new object[]{dragon}));
        Assert.Less((float)Get(actor,"health"),500f);
        Assert.IsNotNull(GameObject.Find("Chronovar Echo"));
    }

    [UnityTest]
    public IEnumerator ReplayedSwordCanBeHitAndShattered()
    {
        var memory = Script("LoopMemory");
        memory.GetMethod("Begin").Invoke(null,new object[]{1});
        var sprite = player.GetComponent<SpriteRenderer>().sprite;
        memory.GetMethod("Record").Invoke(null,new object[]{Vector2.zero,1f,false,sprite});
        memory.GetMethod("Begin").Invoke(null,new object[]{2});
        var copy = (MonoBehaviour)Script("ChronovarPastSelf").GetMethod("Summon").Invoke(null,new object[]{boss,1,0f});
        Assert.IsNotNull(copy);
        var blade = player.GetComponentInChildren(Script("attackhitbox6")).GetComponent<Collider2D>();
        Assert.IsFalse(Physics2D.GetIgnoreCollision(copy.GetComponent<Collider2D>(), blade));
        Assert.IsTrue(Physics2D.GetIgnoreCollision(copy.GetComponent<Collider2D>(),player.GetComponent<Collider2D>()));
        yield return new WaitForSeconds(.56f);
        Assert.IsTrue(copy.GetComponentInChildren<LineRenderer>().enabled);
        for (int i=0;i<2;i++)
        {
            var sword = blade.GetComponent(Script("attackhitbox6"));
            Call(sword,"EnableDamage");
            Call(sword,"DealDamage",copy.GetComponent<Collider2D>());
        }
        yield return new WaitForSeconds(.4f);
        Assert.IsTrue(copy==null);
        memory.GetMethod("Begin").Invoke(null,new object[]{1});
    }

    [UnityTest]
    public IEnumerator OpeningAndFirstFightReachTheListener()
    {
        yield return SceneManager.LoadSceneAsync("LV5Scene1Final");
        yield return null;
        var dragon = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
        ((MonoBehaviour)Get(dragon, "stateMachine")).enabled = false;
        ((MonoBehaviour)dragon.GetComponent(Script("ChronovarSound"))).enabled = false;
        var score = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("HourScore"));
        var sources = score.GetComponents<AudioSource>();
        var samples = new float[2048];
        float[] peaks = new float[16];
        float[] sourcePeaks = new float[16];
        double start = Time.realtimeSinceStartupAsDouble;
        while (true)
        {
            int bin = (int)((Time.realtimeSinceStartupAsDouble - start) * 2);
            if (bin >= peaks.Length) break;
            AudioListener.GetOutputData(samples, 0);
            foreach (float value in samples) peaks[bin] = Mathf.Max(peaks[bin], Mathf.Abs(value));
            foreach (var source in sources)
            {
                if (!source.isPlaying) continue;
                source.GetOutputData(samples, 0);
                foreach (float value in samples) sourcePeaks[bin] = Mathf.Max(sourcePeaks[bin], Mathf.Abs(value));
            }
            yield return null;
        }
        Debug.Log("LV5 listener peaks " + string.Join(", ", peaks) + " source peaks " + string.Join(", ", sourcePeaks));
        Assert.IsTrue(sources.Any(v=>v.isPlaying && v.clip.name=="Juggernaut"));
        Assert.Greater(peaks.Take(2).Max(), .05f, "Opening music in the first second");
        Assert.Greater(peaks.Skip(4).Take(3).Max(), .01f, "Opening music before the transition");
        Assert.Greater(peaks.Skip(12).Max(), .035f, "First fight after the crossfade");
    }

    [UnityTest]
    public IEnumerator MusicFadesUseRealTimeAndReleaseOutgoingClips()
    {
        var go = new GameObject("Silent transition test");
        var score = go.AddComponent(Script("HourScore"));
        var a = AudioClip.Create("Silence A",44100,1,44100,false);
        var b = AudioClip.Create("Silence B",44100,1,44100,false);
        try
        {
            Time.timeScale = 0;
            Call(score,"Fade",a,.2f);
            yield return new WaitForSecondsRealtime(.3f);
            Call(score,"Fade",b,.8f);
            yield return new WaitForSecondsRealtime(.33f);
            var voices = go.GetComponents<AudioSource>();
            Assert.AreEqual(2, voices.Count(v=>v.clip && v.volume>0));
            yield return new WaitForSecondsRealtime(.65f);
            Assert.AreEqual(1,voices.Count(v=>v.clip));
            Assert.IsTrue(voices.Any(v=>v.clip==b && v.volume>0));
            Call(score,"Fade",null,.2f);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.IsFalse(voices.Any(v=>v.clip));
        }
        finally
        {
            Time.timeScale = 1;
            UnityEngine.Object.Destroy(go);
            UnityEngine.Object.Destroy(a);
            UnityEngine.Object.Destroy(b);
        }
    }

    [Test]
    public void RankRewardsCleanCountersAndPenalizesLostTime()
    {
        var rank = Script("LevelFiveRun").GetMethod("Rank");
        Assert.AreEqual("S", rank.Invoke(null, new object[]{0,3,170f}));
        Assert.AreEqual("A", rank.Invoke(null, new object[]{0,0,170f}));
        Assert.AreEqual("B", rank.Invoke(null, new object[]{2,3,170f}));
        Assert.AreEqual("C", rank.Invoke(null, new object[]{0,3,400f}));
    }

    [UnityTest]
    public IEnumerator BreakingBridgesAndDeathClockRestoreOnRetry()
    {
        var left = GameObject.Find("Fractured bridge 0").GetComponent<BoxCollider2D>();
        var right = GameObject.Find("Fractured bridge 1").GetComponent<BoxCollider2D>();
        Assert.IsTrue(left.enabled && right.enabled);
        Set(boss, "currentHealth", 20);
        yield return new WaitForSeconds(1.4f);
        Assert.IsFalse(left.enabled || right.enabled);
        Set(player, "health", 1f);
        Set(player, "isImmune", false);
        Script("LevelFiveRun").GetMethod("Hit").Invoke(null,new object[]{player,10,"Test taunt"});
        yield return null;
        Assert.AreEqual(0f,Time.timeScale);
        Assert.IsNotNull(GameObject.Find("HourCinema_3"));
        Assert.IsTrue(GameObject.Find("Inscription").GetComponent<UnityEngine.UI.Text>().text.Contains("Test taunt"));
        yield return new WaitForSecondsRealtime(1.6f);
        Assert.AreEqual(1f,Time.timeScale);
        Assert.IsTrue(left.enabled && right.enabled);
    }

    [UnityTest]
    public IEnumerator LevelFiveBossScenesProgressInBuildOrder()
    {
        const string key = "EndlessHour.LV5.Nightmare";
        int before = PlayerPrefs.GetInt(key,-1);
        try
        {
            PlayerPrefs.DeleteKey(key);
            yield return ProgressThroughLevelFive();
            Assert.AreEqual(1, PlayerPrefs.GetInt(key));
        }
        finally
        {
            if (before == -1) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetInt(key,before);
            PlayerPrefs.Save();
        }
    }

    private static readonly System.Text.RegularExpressions.Regex Spoiler =
        new System.Text.RegularExpressions.Regex(@"ATRIUM|LYRA|LEVEL\s*6|\bV\s*I\b");

    // Word boundaries keep the "VI" numeral check off ordinary words such as VICTORY or SURVIVE.
    private static void AssertNoSpoilers(IEnumerable<string> lines)
    {
        foreach (var line in lines)
            Assert.IsFalse(Spoiler.IsMatch(line.ToUpperInvariant()), line);
    }

    [Test]
    public void SpoilerFilterFlagsLevelSixWithoutFlaggingOrdinaryWords()
    {
        foreach (string leak in new[] { "Chapter VI", "V I", "level 6", "Lyra", "the Atrium" })
            Assert.IsTrue(Spoiler.IsMatch(leak.ToUpperInvariant()), leak);
        foreach (string safe in new[] { "VANQUISHED", "Victory", "SURVIVE", "V     /     THE GUARDIAN OF THE HOUR", "???" })
            Assert.IsFalse(Spoiler.IsMatch(safe.ToUpperInvariant()), safe);
    }

    private IEnumerator ProgressThroughLevelFive()
    {
        Sprite heroArt = RequiredArt(HeroArtPath);
        var inventoryInput = EventSystem.current;
        Assert.IsNotNull(inventoryInput);
        yield return SceneManager.LoadSceneAsync("LV5Scene1Final");
        yield return null;
        Assert.IsNotNull(Camera.main, "The first Level 5 scene must render when loaded directly.");
        yield return AssertCinemaShowsHero("HourCinema_0", heroArt);

        Assert.IsTrue(UnityEngine.Object.FindObjectsOfType<AudioSource>().Any(v=>v.clip && v.clip.name=="The Summoning" && v.isPlaying));
        yield return new WaitForSecondsRealtime(4.3f);
        int loop = 1;
        foreach (string expectedNext in new[] { "LV5SceneFight", "LV5SceneFight2", "LV6Scene1" })
        {
            var sceneBoss = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
            Assert.IsNotNull(sceneBoss, SceneManager.GetActiveScene().name + " needs a boss to drive progression.");
            var exit = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("changeScene"));
            Assert.IsNotNull(exit, SceneManager.GetActiveScene().name + " needs a boss-completion exit.");
            Assert.AreEqual(loop, Get(sceneBoss, "LoopNumber"));
            string cue = new[]{"Juggernaut", "Goliath", "Fate and Fortune"}[loop-1];
            var audio = UnityEngine.Object.FindObjectsOfType<AudioSource>().Single(v=>v.clip && v.clip.name==cue);
            Assert.AreEqual(AudioClipLoadType.Streaming,audio.clip.loadType);
            yield return new WaitForSecondsRealtime(.55f);
            Assert.IsTrue(audio.isPlaying && audio.volume>0 && audio.time>1, cue);
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<AudioListener>()
                .Count(listener => listener.isActiveAndEnabled), "Audio listener count in loop " + loop);
            foreach (string support in new[] { "ChronovarEffects", "ChronovarSound" })
                Assert.IsNotNull(sceneBoss.GetComponent(Script(support)), support + " in loop " + loop);
            Assert.IsNotNull(Camera.main.GetComponent(Script("ChronovarArena")), "ChronovarArena in loop " + loop);

            var labels = sceneBoss.GetComponentsInChildren<UnityEngine.UI.Text>(true);
            string[] titles = { "CHRONOVAR  ·  THE GUARDIAN", "CHRONOVAR  ·  THE REMEMBERING", "CHRONOVAR  ·  THE UNBOUND" };
            Assert.AreEqual(titles[loop - 1], labels.Single(t => t.name == "Boss Title").text, "Title in loop " + loop);
            Assert.IsFalse(labels.Single(t => t.name == "Final Words").enabled, "Finale text before the kill in loop " + loop);

            Call(sceneBoss, "TakeDamage", 10000);
            var message = labels.Single(t => t.name == "Rewind");
            Assert.AreEqual(loop < 3, message.enabled, "Only a repeating encounter should signal a rewind.");
            yield return null;
            Assert.AreEqual(loop == 3, labels.Single(t => t.name == "Final Words").enabled,
                "The finale text belongs to loop three only.");
            Assert.IsFalse(labels.Single(t => t.name == "Boss Title").enabled, "The intro must stay hidden after the kill.");
            loop++;

            float deadline = Time.realtimeSinceStartup + (loop == 2 ? 9f : loop == 3 ? 16f : 40f);
            bool interlude = false, sawScene = false, sawEnding = false, credits = false, interrupted = false;
            while (SceneManager.GetActiveScene().name != expectedNext && Time.realtimeSinceStartup < deadline)
            {
                if (expectedNext == "LV5SceneFight2" && !sawScene)
                {
                    var victory = GameObject.Find("HourCinema_1");
                    if (victory)
                    {
                        var captions = victory.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t=>t.text);
                        AssertNoSpoilers(captions);
                        CollectionAssert.Contains(captions, "VANQUISHED");
                        AssertCinemaHeroSprite(victory, heroArt, "HourCinema_1");
                        sawScene = true;
                    }
                }
                if (expectedNext == "LV6Scene1")
                {
                    if (!sawScene)
                    {
                        var finale = GameObject.Find("HourCinema_2");
                        if (finale)
                        {
                            AssertCinemaHeroSprite(finale, heroArt, "HourCinema_2");
                            sawScene = true;
                        }
                    }
                    if (sawEnding && GameObject.Find("End credits")) credits = true;
                    if (credits && !interrupted)
                    {
                        var panel = GameObject.Find("Hour inscription");
                        var text = panel.GetComponentsInChildren<UnityEngine.UI.Text>(true);
                        if (text.Any(t=>t.enabled && t.text=="You missed one."))
                        {
                            AssertNoSpoilers(text.Select(t=>t.text));
                            Assert.IsTrue(text.Any(t=>t.enabled && t.text=="???"));
                            interrupted = true;
                        }
                    }
                    var inscription = GameObject.Find("Inscription");
                    if (inscription && inscription.GetComponent<UnityEngine.UI.Text>().text.Contains("THE UNBROKEN HOUR")) sawEnding = true;
                }
                if (exit != null && exit.transform.Find("Between Hours/Night/Guardian") != null) interlude = true;
                yield return null;
            }
            Assert.AreEqual(expectedNext != "LV6Scene1", interlude);
            Assert.AreEqual(expectedNext != "LV5SceneFight", sawScene);
            Assert.AreEqual(expectedNext == "LV6Scene1", sawEnding);
            Assert.AreEqual(expectedNext == "LV6Scene1", interrupted);
            if(interrupted)
            {
                yield return null;
                Assert.IsNull(UnityEngine.Object.FindObjectOfType(Script("HourScore")));
            }
            Assert.AreEqual(expectedNext, SceneManager.GetActiveScene().name);
            Assert.IsTrue(inventoryInput != null && inventoryInput.isActiveAndEnabled, expectedNext);
            Assert.AreSame(inventoryInput, EventSystem.current, expectedNext);
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<EventSystem>()
                .Count(input => input.isActiveAndEnabled), expectedNext);
        }

        yield return null;
        var chapter = UnityEngine.Object.FindObjectOfType(Script("CorenBoss"));
        Assert.AreEqual("Atrium", Get(chapter, "room").ToString());
        Assert.AreEqual("Story", Get(chapter, "mode").ToString());
        Assert.IsNull(UnityEngine.Object.FindObjectOfType(Script("Atreus5")));
        var inventory = UnityEngine.Object.FindObjectOfType(Script("InventoryController"));
        Call(inventory, "ToggleInventory");
        Assert.IsFalse(((GameObject)Get(inventory, "inventoryUI")).activeInHierarchy);
    }

    private static object Arena()
    {
        return Get(Camera.main.GetComponent(Script("CameraZoom")), "ArenaBounds");
    }

    [UnityTest]
    public IEnumerator HoldingTowardAWallInTheAirStillFalls()
    {
        var body = player.GetComponent<Rigidbody2D>();
        var shape = player.GetComponent<Collider2D>();
        var arena = (Bounds)Arena();
        body.position = new Vector2(arena.min.x + shape.bounds.extents.x + 0.05f, body.position.y);
        body.velocity = Vector2.zero;
        Physics2D.SyncTransforms();
        yield return new WaitForSeconds(1.5f);
        float floor = shape.bounds.min.y, apex = 0f, started = Time.time;
        Set(player, "grounded", true);
        Call(player, "Move", -1f, true, true, Time.deltaTime);
        bool landed = false;
        while (!landed && Time.time < started + 4f)
        {
            yield return null;
            Set(player, "grounded", Call(player, "IsGroundSupported"));
            Call(player, "Move", -1f, false, true, Time.deltaTime);
            float height = shape.bounds.min.y - floor;
            apex = Mathf.Max(apex, height);
            landed = apex > 1f && height < 0.1f;
        }
        Assert.Greater(apex, 2.5f, "The wall must not cut the jump short.");
        Assert.IsTrue(landed, "Atreus must slide down instead of hanging on the wall.");
    }

    [Test]
    public void ChronovarGivesGroundOnlyToACorneredPlayer([Values(-1f, 1f)] float side)
    {
        var arena = (Bounds)Arena();
        var body = boss.GetComponent<Rigidbody2D>();
        float wall = side < 0f ? arena.min.x : arena.max.x;
        player.transform.position = new Vector3(wall - side * 1.4f, player.transform.position.y);
        boss.transform.position = new Vector3(player.transform.position.x - side * 5.9f, boss.transform.position.y);
        Call(boss, "GroundMove");
        Assert.Less(body.velocity.x * side, -1f, "He must back away from the wall.");
        Assert.AreEqual(side > 0f, boss.GetComponentInChildren<SpriteRenderer>().flipX, "He must keep facing Atreus.");

        player.transform.position = new Vector3(arena.center.x, player.transform.position.y);
        boss.transform.position = new Vector3(arena.center.x - side * 5.9f, boss.transform.position.y);
        Call(boss, "GroundMove");
        Assert.AreEqual(0f, body.velocity.x, 0.1f, "In the open he holds his melee distance.");
    }

    private MonoBehaviour Run() { return (MonoBehaviour)Get(boss, "run"); }
    private static bool Showing() { return (bool)Script("LevelFiveRun").GetProperty("Showing").GetValue(null); }

    [UnityTest]
    public IEnumerator PauseFreezesTheFightAndResumesAtTheSameSpeed()
    {
        Time.timeScale = 0.3f;
        Call(Run(), "Pause");
        Assert.AreEqual(0f, Time.timeScale);
        Assert.IsTrue(Showing(), "Attack, dodge and inventory input must be blocked.");
        var menu = GameObject.Find("Pause menu");
        Assert.IsNotNull(menu);
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.AreEqual(0f, Time.timeScale);
        Call(Run(), "Choose", KeyCode.Escape);
        Assert.AreEqual(0.3f, Time.timeScale, 0.001f);
        Assert.IsFalse(Showing());
        Assert.IsFalse(menu.activeInHierarchy);
    }

    [UnityTest]
    public IEnumerator RestartingNeedsASecondPressAndCanStartNightmare()
    {
        Assert.AreEqual(false, Script("LevelFiveRun").GetProperty("Nightmare").GetValue(null));
        Call(Run(), "Pause");
        Call(Run(), "Choose", KeyCode.Q);
        Call(Run(), "Choose", KeyCode.N);
        yield return null;
        Assert.AreEqual("LV5SceneFight", SceneManager.GetActiveScene().name, "Pressing two different keys must not confirm.");
        Assert.AreEqual(0f, Time.timeScale);
        Call(Run(), "Choose", KeyCode.N);
        yield return null;
        yield return null;
        Assert.AreEqual("LV5Scene1Final", SceneManager.GetActiveScene().name);
        Assert.AreEqual(true, Script("LevelFiveRun").GetProperty("Nightmare").GetValue(null));
        float deadline = Time.realtimeSinceStartup + 7f;
        while (Showing() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.AreEqual(1f, Time.timeScale);
        var fresh = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("Chronovar"));
        Assert.AreEqual(270, Get(fresh, "maxHealth"));
        Assert.AreEqual(Get(fresh, "attackDamage"), Get(Get(fresh, "fireBreath"), "damage"), "Breath rises with the other attacks.");
        var copy = Script("ChronovarPastSelf").GetMethod("Summon").Invoke(null, new object[] { fresh, 1, 0f });
        Assert.AreEqual(Get(fresh, "attackDamage"), copy.GetType().GetField("damage", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(copy));
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        Assert.AreEqual(false, Script("LevelFiveRun").GetProperty("Nightmare").GetValue(null), "A direct load is a normal run.");
    }

    [UnityTest]
    public IEnumerator HitStopCreatesRunnerAndRestoresPreviousSpeed()
    {
        Time.timeScale = 0.5f;
        Script("HitStop6").GetMethod("Execute").Invoke(null, new object[] { 0.1f, 0f });
        Assert.AreEqual(0f, Time.timeScale);
        Assert.IsNotNull(UnityEngine.Object.FindObjectOfType(Script("HitStop6")));
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.AreEqual(0.5f, Time.timeScale);
    }

    [UnityTest]
    public IEnumerator DisablingHitStopRestoresTimeImmediately()
    {
        Script("HitStop6").GetMethod("Execute").Invoke(null, new object[] { 1f, 0f });
        var effect = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("HitStop6"));
        Assert.AreEqual(0f, Time.timeScale);
        effect.enabled = false;
        Assert.AreEqual(1f, Time.timeScale);
        yield return null;
    }

    [UnityTest]
    public IEnumerator GroundAttacksReturnToIdleAndResumeWalkingAfterRecovery()
    {
        player.transform.position = boss.transform.position + Vector3.left * 9f;
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        Set(player, "isImmune", true);
        boss.enabled = true;
        var animator = (Animator)Get(boss, "anim");
        foreach (string attack in new[] { "Phase1BiteRoutine", "Phase1TailRoutine", "Phase1LungeRoutine" })
        {
            yield return Attack(attack);
            Assert.IsFalse((bool)Get(boss, "isAttacking"), attack);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("ChronovarIdle"), attack);
            Assert.AreEqual(1f, animator.speed, 0.001f, attack);

            player.transform.position = boss.transform.position + Vector3.left * 50f;
            Call(boss, "GroundMove");
            yield return null;
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("ChronovarWalk"), attack);
            Assert.Greater(animator.speed, 1f, attack);
            player.transform.position = boss.transform.position + Vector3.left * 9f;
        }
    }

    [UnityTest]
    public IEnumerator PointBlankLungeHasStartupBeforeDamage()
    {
        player.transform.position = boss.transform.position + Vector3.left * 4f;
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        Set(player, "isImmune", false);
        Set(player, "health", 100f);
        Physics2D.SyncTransforms();
        Coroutine routine = Attack("Phase1LungeRoutine");
        Assert.AreEqual(100f, Get(player, "health"), "Starting a lunge must not deal damage synchronously.");
        yield return new WaitForSeconds(0.5f);
        Assert.AreEqual(100f, Get(player, "health"), "Anticipation is harmless.");
        yield return routine;
        Assert.AreEqual(90f, Get(player, "health"), "Active strike hits once.");
    }

    [Test]
    public void SwordOverlapOutsidePlayerBodyDoesNotReceiveBossDamage()
    {
        Call(player, "SetFacing", 1f);
        SpriteRenderer bossSprite = boss.GetComponentInChildren<SpriteRenderer>();
        bossSprite.flipX = false;
        Collider2D body = player.GetComponent<Collider2D>();
        Collider2D sword = player.GetComponentInChildren(Script("attackhitbox6")).GetComponent<Collider2D>();
        Vector2 offset = (Vector2)Get(boss, "biteHitboxOffset");
        Vector2 size = (Vector2)Get(boss, "biteHitboxSize");
        float left = boss.transform.position.x - offset.x - size.x * 0.5f;
        player.transform.position += new Vector3(left - 0.1f - body.bounds.max.x,
            boss.transform.position.y - body.bounds.center.y, 0f);
        Physics2D.SyncTransforms();
        Assert.Less(body.bounds.max.x, left);
        Assert.Greater(sword.bounds.max.x, left, "The weapon must actually overlap the attack.");
        Set(player, "health", 100f);
        Set(player, "isImmune", false);
        Call(boss, "DealAttackDamage", offset, size);
        Assert.AreEqual(100f, Get(player, "health"));
    }

    [Test]
    public void BossBreathSensorCannotReceiveSwordDamage()
    {
        var sword = player.GetComponentInChildren(Script("attackhitbox6"));
        var breath = Get(boss, "fireBreath");
        int health = (int)Get(boss, "currentHealth");
        Call(sword, "EnableDamage");
        Call(sword, "DealDamage", Get(breath, "breathCollider"));
        Assert.AreEqual(health, Get(boss, "currentHealth"));
        Assert.AreEqual(1f, Time.timeScale);
    }

    [UnityTest]
    public IEnumerator AirborneDiveTargetStillImpactsItsGroundWarning()
    {
        boss.enabled = true;
        Phase(2);
        Vector2 ground = (Vector2)Call(boss, "GetGroundPoint", boss.transform.position.x);
        player.transform.position = new Vector3(ground.x, ground.y + 10f, 0f);
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        Set(player, "isImmune", false);
        Set(player, "health", 100f);
        Physics2D.SyncTransforms();
        Coroutine dive = Attack("DiveBombRoutine");
        float deadline = Time.time + 5f;
        while (GameObject.Find("Lava Warning") == null && Time.time < deadline) yield return null;
        var marker = GameObject.Find("Lava Warning");
        Assert.IsNotNull(marker);
        Vector2 warningPoint = marker.transform.position;
        Assert.AreEqual(ground.y, warningPoint.y, 0.1f);
        LineRenderer ring = marker.GetComponent<LineRenderer>();
        foreach (int index in new[] { 0, 10, 20, 30 })
            Assert.AreEqual((float)Get(boss, "impactRadius"), ring.GetPosition(index).magnitude, 0.01f);
        yield return dive;
        Assert.Less(Vector2.Distance(warningPoint, (Vector2)Get(boss, "LastImpactPoint")), 0.1f);
        Assert.AreEqual(100f, Get(player, "health"), "Player above the impact circle must be safe.");
        Assert.IsTrue(boss.GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0).IsName("chronovflyinh"));
    }

    [Test]
    public void FlightBelowTargetAltitudeAscendsInsteadOfDivingAway()
    {
        Set(boss, "isFlying", true);
        boss.transform.position = player.transform.position;
        Physics2D.SyncTransforms();
        Call(boss, "AirMove");
        Assert.Greater(boss.GetComponent<Rigidbody2D>().velocity.y, 0f);
    }

    [UnityTest]
    public IEnumerator PlayerDeathResetsBossAndCancelsWarnings()
    {
        Phase(3);
        Set(boss, "currentHealth", 30);
        GameObject hazard = new GameObject("Retry regression hazard");
        Call(boss, "RegisterHazard", hazard);
        Set(player, "isImmune", false);
        Set(player, "health", 1f);
        player.GetComponent<Rigidbody2D>().velocity = Vector2.right * 10f;
        Call(player, "TakeDamage", 10);
        Assert.AreEqual(100f, Get(player, "health"));
        Assert.AreEqual(Get(boss, "maxHealth"), Get(boss, "currentHealth"));
        Assert.AreEqual(1, Get(machine, "phase"));
        Assert.AreEqual(0, Get(boss, "ActiveHazardCount"));
        Assert.AreEqual(Vector2.zero, player.GetComponent<Rigidbody2D>().velocity);
        var cue = boss.GetComponent<AudioSource>();
        Assert.AreEqual("HourRewind", cue.clip.name);
        Assert.IsFalse(cue.playOnAwake);
        Assert.IsTrue(boss.GetComponentsInChildren<UnityEngine.UI.Text>(true).Single(t => t.name == "Rewind").enabled);
        yield return null;
        Assert.IsTrue(hazard == null);
    }

    [UnityTest]
    public IEnumerator InventoryPausesWindupAndRestoresCombatSpeed()
    {
        var inventory = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("InventoryController"));
        var panel = (GameObject)Get(inventory, "inventoryUI");
        Time.timeScale = 0.75f;
        Attack("Phase1BiteRoutine");
        try
        {
            Call(inventory, "ToggleInventory");
            yield return null;
            Assert.AreEqual(0f, Time.timeScale);
            var animator = (Animator)Get(boss, "anim");
            float pose = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            yield return new WaitForSecondsRealtime(0.18f);
            Assert.AreEqual(pose, animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 0.001f);
        }
        finally
        {
            if (panel.activeSelf) Call(inventory, "ToggleInventory");
        }
        yield return null;
        Assert.AreEqual(0.75f, Time.timeScale);
    }

    [UnityTest]
    public IEnumerator DisablingPlayerCancelsArmedSwordAndAllowsFreshAttack()
    {
        player.enabled = true;
        Call(player, "Attack");
        yield return new WaitForSeconds(0.18f);
        player.enabled = false;
        Assert.AreEqual(false, Get(player, "isAttacking"));
        var sword = player.GetComponentInChildren(Script("attackhitbox6"));
        int health = (int)Get(boss, "currentHealth");
        Call(sword, "DealDamage", boss.GetComponent<Collider2D>());
        Assert.AreEqual(health, Get(boss, "currentHealth"));
        yield return new WaitForSeconds(0.6f);
        player.enabled = true;
        Call(player, "Attack");
        Assert.AreEqual(true, Get(player, "isAttacking"));
    }

    [UnityTest]
    public IEnumerator DamageFlickerKeepsPlayerRenderedAndRestoresColor()
    {
        player.enabled = true;
        yield return null;
        var sr = (SpriteRenderer)Get(player, "sr");
        Color baseColor = sr.color;
        Call(player, "TakeDamage", 5);
        Assert.AreEqual(true, Get(player, "isImmune"));
        bool tinted = false;
        float deadline = Time.realtimeSinceStartup + 4f;
        while ((bool)Get(player, "isImmune") && Time.realtimeSinceStartup < deadline)
        {
            Assert.IsTrue(sr.enabled, "Player must stay rendered while immune.");
            tinted |= sr.color != baseColor;
            yield return null;
        }
        Assert.IsFalse((bool)Get(player, "isImmune"), "Immunity should have expired.");
        Assert.IsTrue(tinted, "Immunity should pulse a tint.");
        Assert.IsTrue(sr.enabled);
        Assert.AreEqual(baseColor, sr.color);
    }

    [UnityTest]
    public IEnumerator DeathOwnsVisualScaleAndDoesNotRestartAttacks()
    {
        var anim = boss.GetComponentInChildren<Animator>();
        anim.Play("ChronovarIdle", 0, 0f);
        anim.Update(0f);
        var visual = boss.transform.Find("Visual");
        Call(visual.GetComponent(Script("ChronovarVisualStabilizer")), "ApplyCurrentSprite");
        Vector3 initial = visual.localScale;
        Call(boss, "TakeDamage", 10000);
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.IsFalse(anim.enabled);
        Assert.Less(visual.localScale.y, initial.y * 0.96f);
        Assert.IsFalse(((MonoBehaviour)visual.GetComponent(Script("ChronovarVisualStabilizer"))).enabled);
    }

    [UnityTest]
    public IEnumerator LevelFiveCameraKeepsItsViewInsideBackgroundAtCommonAspects()
    {
        foreach (string scene in new[] { "LV5Scene1Final", "LV5SceneFight", "LV5SceneFight2" })
        {
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            Camera camera = Camera.main;
            var zoom = camera.GetComponent(Script("CameraZoom"));
            var backgrounds = UnityEngine.Object.FindObjectsOfType<SpriteRenderer>()
                .Where(sprite => sprite.name.StartsWith("LV5S")).ToArray();
            Assert.IsNotEmpty(backgrounds);
            Bounds covered = backgrounds[0].bounds;
            foreach (var background in backgrounds) covered.Encapsulate(background.bounds);
            float arenaCeiling = backgrounds.OrderBy(background => background.bounds.center.y).First().bounds.max.y;
            float originalAspect = camera.aspect;
            foreach (float aspect in new[] { 4f / 3f, 16f / 9f, 21f / 9f })
            {
                camera.aspect = aspect;
                foreach (float side in new[] { -1f, 1f })
                {
                    camera.orthographicSize = 9f;
                    camera.transform.position = covered.center + new Vector3(side * 100f, side * 100f, -10f);
                    Call(zoom, "LateUpdate");
                    float width = camera.orthographicSize * camera.aspect;
                    float height = camera.orthographicSize;
                    Vector3 position = camera.transform.position;
                    Assert.GreaterOrEqual(position.x - width, covered.min.x, scene);
                    Assert.LessOrEqual(position.x + width, covered.max.x, scene);
                    Assert.GreaterOrEqual(position.y - height, covered.min.y, scene);
                    Assert.LessOrEqual(position.y + height, covered.max.y, scene);
                    Assert.Less(position.y + height, arenaCeiling, "The stacked background seam must stay out of view.");
                }
            }
            camera.aspect = originalAspect;
        }
    }

    [UnityTest]
    public IEnumerator CampaignReloadKeepsOneInputSystemWithoutRegistrationWarnings()
    {
        var previous = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("InventoryController"));
        UnityEngine.Object.Destroy(previous.transform.root.gameObject);
        yield return null;

        var warnings = new List<string>();
        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Warning && (message.Contains("Event System") || message.Contains("EventSystem")))
                warnings.Add(message);
        }

        // A duplicate can register in OnEnable and be gone by the first Update.
        Application.logMessageReceived += OnLog;
        try
        {
#if UNITY_EDITOR
            // The preview has a scene EventSystem and isn't in the player build.
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/LV5SceneLoop.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Assert.AreEqual(1, Camera.allCamerasCount);
            Assert.IsNotNull(Camera.main);
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<AudioListener>().Count(a => a.isActiveAndEnabled));
            Assert.IsEmpty(warnings, string.Join(" | ", warnings));
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<EventSystem>().Count(es => es.isActiveAndEnabled));
            Assert.IsNotNull(EventSystem.current);
            Assert.IsNotNull(EventSystem.current.currentInputModule);
            var preview = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("InventoryController"));
            Assert.IsNotNull(preview);
            Assert.AreSame(preview.transform.root, EventSystem.current.transform.root);
            UnityEngine.Object.Destroy(preview.transform.root.gameObject);
            yield return null;
#endif
            EventSystem persistent = null;
            foreach (string scene in new[] { "LV1Scene1", "LV1Scene1", "LV5SceneFight" })
            {
                yield return SceneManager.LoadSceneAsync(scene);
                yield return null;

                var inventory = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("InventoryController"));
                Assert.IsNotNull(inventory, scene);
                if (campaignInventory == null) campaignInventory = inventory.transform.root.gameObject;
                Assert.IsEmpty(warnings, scene + " " + string.Join(" | ", warnings));
                var active = UnityEngine.Object.FindObjectsOfType<EventSystem>().Where(es => es.isActiveAndEnabled).ToArray();
                Assert.AreEqual(1, active.Length, scene);
                Assert.AreSame(active[0], EventSystem.current, scene);
                Assert.IsTrue(active[0].GetComponents<BaseInputModule>().Any(m => m.isActiveAndEnabled), scene);
                Assert.AreSame(campaignInventory, active[0].transform.root.gameObject, scene);
                if (ReferenceEquals(persistent, null)) persistent = active[0];
                Assert.AreSame(persistent, active[0], scene);
            }
        }
        finally
        {
            Application.logMessageReceived -= OnLog;
        }
    }

    [UnityTest]
    public IEnumerator CampaignInventoryFitsAboveCombatHud()
    {
        var previous = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("InventoryController"));
        UnityEngine.Object.Destroy(previous.transform.root.gameObject);
        yield return null;
        yield return SceneManager.LoadSceneAsync("LV1Scene1");
        yield return null;
        var inventory = (MonoBehaviour)UnityEngine.Object.FindObjectOfType(Script("InventoryController"));
        Assert.IsNotNull(inventory);
        campaignInventory = inventory.transform.root.gameObject;
        yield return SceneManager.LoadSceneAsync("LV5SceneFight");
        yield return null;
        Assert.AreSame(inventory, UnityEngine.Object.FindObjectOfType(Script("InventoryController")));
        Call(inventory, "ToggleInventory");
        yield return null;
        var panel = (GameObject)Get(inventory, "inventoryUI");
        Assert.IsTrue(panel.activeInHierarchy);
        Canvas.ForceUpdateCanvases();
        var slots = panel.GetComponentsInChildren(Script("InventorySlot"));
        Assert.AreEqual(15, slots.Length);
        var hud = (Component)UnityEngine.Object.FindObjectOfType(Script("ChronovarBossHealthUI"));
        Assert.Greater(panel.GetComponentInParent<Canvas>().sortingOrder, hud.GetComponentInChildren<Canvas>().sortingOrder);
        var corners = new Vector3[4];
        foreach (Component slot in slots)
        {
            ((RectTransform)slot.transform).GetWorldCorners(corners);
            Assert.Greater(corners[0].x, 0f);
            Assert.Greater(corners[0].y, 0f);
            Assert.Less(corners[2].x, Screen.width);
            Assert.Less(corners[2].y, Screen.height);
            Assert.Greater(corners[2].y - corners[0].y, Mathf.Min(Screen.width, Screen.height) * 0.08f);
        }
        Call(inventory, "ToggleInventory");
    }

    [UnityTest]
    public IEnumerator PlayerHealthDecorationFitsInsideTheGameView()
    {
        var health = (Component)Get(player, "healthBarUI");
        var fill = (UnityEngine.UI.Image)Get(health, "healthbarfill");
        var panel = (RectTransform)fill.transform.parent;
        Canvas.ForceUpdateCanvases();
        Assert.IsTrue(fill.isActiveAndEnabled);
        var bossFill = boss.GetComponentsInChildren<RectTransform>()
            .First(t => t.name == "Health Fill" && t != fill.rectTransform);
        Assert.Less(fill.rectTransform.position.x, bossFill.position.x);
        Assert.AreEqual(fill.rectTransform.position.y, bossFill.position.y, 0.1f);
        Set(player, "health", 25f);
        yield return null;
        Assert.AreEqual(0.25f, fill.rectTransform.anchorMax.x, 0.001f);
        Assert.AreEqual(1f, bossFill.anchorMax.x, 0.001f);
        Vector3[] corners = new Vector3[4];
        foreach (var image in panel.GetComponentsInChildren<UnityEngine.UI.Image>())
        {
            image.rectTransform.GetWorldCorners(corners);
            foreach (Vector3 corner in corners)
            {
                Vector2 point = RectTransformUtility.WorldToScreenPoint(null, corner);
                Assert.That(point.x, Is.InRange(0f, (float)Screen.width), image.name + " horizontal clipping");
                Assert.That(point.y, Is.InRange(0f, (float)Screen.height), image.name + " vertical clipping");
            }
            Assert.IsFalse(image.raycastTarget, "Health art must not consume combat clicks.");
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator BreathVisualMatchesDamageAndRemainsUntilRecovery()
    {
        var breath = (MonoBehaviour)Get(boss, "fireBreath");
        var collider = (PolygonCollider2D)Get(breath, "breathCollider");
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        foreach (float direction in new[] { -1f, 1f })
        {
            player.transform.position = boss.transform.position + Vector3.right * direction * 12f;
            Physics2D.SyncTransforms();
            Call(boss, "FacePlayer");
            Call(breath, "ActivateBreath");
            yield return new WaitForSeconds(1.1f);
            Assert.IsTrue(collider.enabled, "Breath must remain active until the attack owner ends it.");
            var visual = breath.GetComponentInChildren<MeshRenderer>();
            Assert.IsTrue(visual.enabled);
            Vector3[] vertices = visual.GetComponent<MeshFilter>().sharedMesh.vertices;
            Vector2[] outline = collider.GetPath(0);
            Assert.AreEqual(outline.Length, vertices.Length);
            for (int i = 0; i < outline.Length; i++)
                Assert.Less(Vector3.Distance(collider.transform.TransformPoint(outline[i]),
                    visual.transform.TransformPoint(vertices[i])), 0.001f, "Visible flame must use its damage outline.");
            Vector3 forward = collider.transform.TransformVector(Vector3.right).normalized;
            Assert.Greater(forward.x * direction, 0f, "Breath should face the target on either side.");
            var bossSprite = (SpriteRenderer)Get(boss, "spriteRenderer");
            var playerSprite = player.GetComponent<SpriteRenderer>();
            Assert.AreEqual(bossSprite.sortingLayerID, playerSprite.sortingLayerID);
            Assert.AreEqual(bossSprite.sortingLayerID, visual.sortingLayerID);
            Assert.Less(bossSprite.sortingOrder, playerSprite.sortingOrder, "Atreus must draw in front of the boss.");
            Assert.Less(playerSprite.sortingOrder, visual.sortingOrder, "Flame must draw in front of Atreus.");
            Call(boss, "CancelAttacks");
            Assert.IsFalse(collider.enabled);
            Assert.IsFalse(visual.enabled);
        }
    }

    [UnityTest]
    public IEnumerator DownwardBreathTipStopsAtTheFloorInsteadOfPassingThroughIt()
    {
        var breath = (MonoBehaviour)Get(boss, "fireBreath");
        LayerMask groundLayer = (LayerMask)Get(boss, "groundLayer");
        var playerBody = player.GetComponent<Collider2D>();
        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;

        Vector2 ground = (Vector2)Call(boss, "GetGroundPoint", boss.transform.position.x);
        Set(boss, "isFlying", true);
        boss.transform.position = new Vector3(ground.x, ground.y + 5f, 0f);
        Physics2D.SyncTransforms();
        Call(breath, "AlignMouth");
        Vector3 mouth = breath.transform.position;

        // Stand the player on the real floor directly below the mouth so the breath aims straight down.
        RaycastHit2D floor = Physics2D.Raycast(mouth, Vector2.down, 50f, groundLayer);
        Assert.IsNotNull(floor.collider, "Scene needs ground below the airborne boss.");
        Assert.Greater(mouth.y - floor.point.y, 3f, "Mouth must be high enough that an unclipped 7-unit breath would pierce the floor.");
        player.transform.position += new Vector3(mouth.x - playerBody.bounds.center.x, floor.point.y - playerBody.bounds.min.y, 0f);
        Physics2D.SyncTransforms();

        Call(breath, "ActivateBreath");
        yield return new WaitForSeconds(0.7f); // past extendDuration (0.5s)

        Vector3 forward = breath.transform.TransformVector(Vector3.right).normalized;
        Assert.Less(forward.y, -0.99f, "Breath must point straight down at the grounded player.");
        Vector3 tip = breath.transform.TransformPoint(new Vector3(1.4f, 0f, 0f));
        Assert.AreEqual(floor.point.y, tip.y, 0.1f, "Fully extended breath tip must stop at the floor.");
    }

    [UnityTest]
    public IEnumerator RepeatedSwordHitsDrainOneBarThroughAllPhasesAndSignalVictoryOnce()
    {
        var sword = player.GetComponentInChildren(Script("attackhitbox6"));
        var ui = boss.GetComponent(Script("ChronovarBossHealthUI"));
        Canvas originalCanvas = boss.GetComponentInChildren<Canvas>();
        int defeated = 0;
        Action onDefeated = () => defeated++;
        boss.GetType().GetEvent("Defeated").AddEventHandler(boss, onDefeated);
        bool sawPhaseTwo = false;
        bool sawPhaseThree = false;
        while ((int)Get(boss, "currentHealth") > 0)
        {
            int previous = (int)Get(boss, "currentHealth");
            Call(sword, "EnableDamage");
            Call(sword, "DealDamage", boss.GetComponent<Collider2D>());
            Call(sword, "DisableDamage");
            Call(boss, "Update");
            Call(ui, "Refresh");
            int current = (int)Get(boss, "currentHealth");
            Assert.Less(current, previous);
            Assert.AreEqual(current / (float)(int)Get(boss, "maxHealth"), Get(ui, "HealthRatio"));
            Assert.AreSame(originalCanvas, boss.GetComponentInChildren<Canvas>());
            int phase = (int)Get(machine, "phase");
            sawPhaseTwo |= phase == 2;
            sawPhaseThree |= phase == 3;
            yield return new WaitForSecondsRealtime(0.2f);
        }
        Assert.IsTrue(sawPhaseTwo);
        Assert.IsTrue(sawPhaseThree);
        yield return new WaitForSecondsRealtime(1.6f);
        Assert.AreEqual(1, defeated);
        Assert.IsTrue(boss == null);
    }

    [UnityTest]
    public IEnumerator PlayerBodyCannotPushStationaryBoss()
    {
        var bossBody = boss.GetComponent<Rigidbody2D>();
        var playerBody = player.GetComponent<Rigidbody2D>();
        var bossCollider = boss.GetComponent<Collider2D>();
        var playerCollider = player.GetComponent<Collider2D>();
        bossBody.velocity = Vector2.zero;
        playerBody.gravityScale = 0f;
        float contactX = bossCollider.bounds.min.x - playerCollider.bounds.extents.x;
        Vector3 offset = playerCollider.bounds.center - player.transform.position;
        player.transform.position = new Vector3(contactX - 0.1f, bossCollider.bounds.center.y, 0f) - offset;
        Physics2D.SyncTransforms();
        Vector2 start = bossBody.position;
        bool contacted = false;
        for (int i = 0; i < 30; i++)
        {
            playerBody.velocity = Vector2.right * 10f;
            yield return new WaitForFixedUpdate();
            contacted |= playerCollider.IsTouching(bossCollider);
        }
        Assert.IsTrue(contacted, "The test must actually collide with the boss.");
        Assert.Less(Vector2.Distance(start, bossBody.position), 0.01f);
    }

    [UnityTest]
    public IEnumerator EchoCounterFeedbackFiresOnceOnlyOnSuccessfulReflectAndReusesClip()
    {
        var echoType = Script("ChronovarEcho");
        var sound = (MonoBehaviour)boss.GetComponent(Script("ChronovarSound"));
        var fx = (MonoBehaviour)boss.GetComponent(Script("ChronovarEffects"));
        Assert.IsNotNull(sound);
        Assert.IsNotNull(fx);

        player.GetComponent<Rigidbody2D>().constraints = RigidbodyConstraints2D.FreezeAll;
        Vector3 origin = player.transform.position;
        int startHealth = (int)Get(boss, "currentHealth");
        int expectedDamage = Mathf.Max(1, (int)Get(boss, "attackDamage"));

        // 1. Tell ring cannot be countered and must not trigger feedback.
        var tell = (MonoBehaviour)echoType.GetMethod("CreateTell").Invoke(null, new object[] { boss, 0.5f });
        Assert.IsNotNull(tell);
        Call(tell, "TryReflect");
        Assert.AreEqual(0, Get(sound, "CounterBreakCount"));
        Assert.IsFalse((bool)Get(fx, "HasActiveCounterFlash"));
        Assert.AreEqual(0, Get(fx, "ActiveShardCount"));
        Assert.AreEqual(startHealth, Get(boss, "currentHealth"));
        Call(tell, "Remove");

        // 2. Early press before gold window must not trigger feedback.
        var early = (MonoBehaviour)echoType.GetMethod("CreateStrike").Invoke(null, new object[] { boss, 0.5f });
        Assert.IsNotNull(early);
        Call(early, "TryReflect");
        Assert.AreEqual(0, Get(sound, "CounterBreakCount"));
        Assert.IsFalse((bool)Get(fx, "HasActiveCounterFlash"));
        Assert.AreEqual(0, Get(fx, "ActiveShardCount"));
        Assert.AreEqual(startHealth, Get(boss, "currentHealth"));
        Call(early, "Remove");

        // 3. Gold window press outside the echo radius must not trigger feedback.
        var miss = (MonoBehaviour)echoType.GetMethod("CreateStrike").Invoke(null, new object[] { boss, 0.5f });
        Assert.IsNotNull(miss);
        player.transform.position = origin + Vector3.right * 30f;
        Physics2D.SyncTransforms();
        yield return new WaitForSeconds(0.38f);
        Call(miss, "TryReflect");
        Assert.AreEqual(0, Get(sound, "CounterBreakCount"));
        Assert.IsFalse((bool)Get(fx, "HasActiveCounterFlash"));
        Assert.AreEqual(0, Get(fx, "ActiveShardCount"));
        Assert.AreEqual(startHealth, Get(boss, "currentHealth"));
        Call(miss, "Remove");

        // 4. Successful counter inside gold window triggers once and hides warning boundary.
        player.transform.position = origin;
        Physics2D.SyncTransforms();
        var hit = (MonoBehaviour)echoType.GetMethod("CreateStrike").Invoke(null, new object[] { boss, 0.5f });
        Assert.IsNotNull(hit);
        yield return new WaitForSeconds(0.38f);
        Call(hit, "TryReflect");
        Call(hit, "TryReflect");
        Assert.AreEqual(1, Get(sound, "CounterBreakCount"));
        var firstClip = (AudioClip)Get(sound, "CounterBreakClip");
        Assert.IsNotNull(firstClip);
        Assert.IsTrue((bool)Get(fx, "HasActiveCounterFlash"));
        Assert.Greater((int)Get(fx, "ActiveShardCount"), 0);
        Assert.AreEqual(startHealth - expectedDamage, Get(boss, "currentHealth"));
        var boundary = (LineRenderer)echoType.GetField("boundary", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(hit);
        Assert.IsNotNull(boundary);
        Assert.IsFalse(boundary.enabled, "Warning boundary should disappear once shattered.");

        // 5. Flash and shards clean up automatically.
        yield return new WaitForSeconds(0.55f);
        Assert.IsFalse((bool)Get(fx, "HasActiveCounterFlash"));
        Assert.AreEqual(0, Get(fx, "ActiveShardCount"));

        // 6. Second successful counter reuses the cached AudioClip.
        var second = (MonoBehaviour)echoType.GetMethod("CreateStrike").Invoke(null, new object[] { boss, 0.5f });
        Assert.IsNotNull(second);
        yield return new WaitForSeconds(0.38f);
        Call(second, "TryReflect");
        Assert.AreEqual(2, Get(sound, "CounterBreakCount"));
        Assert.AreSame(firstClip, Get(sound, "CounterBreakClip"));
        Assert.AreEqual(startHealth - expectedDamage * 2, Get(boss, "currentHealth"));
    }
}
