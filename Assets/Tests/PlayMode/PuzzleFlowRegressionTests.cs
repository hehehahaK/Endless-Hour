using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class PuzzleFlowRegressionTests
{
    private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private readonly System.Collections.Generic.List<UnityEngine.Object> createdObjects =
        new System.Collections.Generic.List<UnityEngine.Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = createdObjects.Count - 1; i >= 0; i--)
        {
            if (createdObjects[i] != null)
            {
                UnityEngine.Object.DestroyImmediate(createdObjects[i]);
            }
        }
        createdObjects.Clear();
    }

    [UnityTest]
    public IEnumerator GameControl_WinShowsTextBeforeDelayedSingleTransition()
    {
        Type gameControlType = FindType("GameControl");
        Assert.IsNotNull(gameControlType, "GameControl type not found.");

        GameObject controllerObj = Track(new GameObject("GameControlTest"));
        MonoBehaviour controller = (MonoBehaviour)controllerObj.AddComponent(gameControlType);

        GameObject pieceObj = Track(new GameObject("Piece0"));
        pieceObj.transform.rotation = Quaternion.identity;

        GameObject winTextObj = Track(new GameObject("WinText"));
        Text winText = winTextObj.AddComponent<Text>();
        winTextObj.SetActive(false);

        gameControlType.GetField("pieces", InstanceFlags).SetValue(controller, new[] { pieceObj.transform });
        gameControlType.GetField("winText", InstanceFlags).SetValue(controller, winText);
        gameControlType.GetField("winTransitionDelay", InstanceFlags).SetValue(controller, 10f);

        MethodInfo startMethod = gameControlType.GetMethod("Start", InstanceFlags);
        MethodInfo checkForWinMethod = gameControlType.GetMethod("CheckForWin", InstanceFlags);
        Assert.IsNotNull(startMethod, "GameControl.Start not found.");
        Assert.IsNotNull(checkForWinMethod, "GameControl.CheckForWin not found.");

        startMethod.Invoke(controller, null);
        Assert.IsFalse(winTextObj.activeSelf);

        checkForWinMethod.Invoke(controller, null);
        Assert.IsTrue((bool)gameControlType.GetField("youWin", StaticFlags).GetValue(null));
        Assert.IsTrue((bool)gameControlType.GetField("isTransitioning", InstanceFlags).GetValue(controller));
        Assert.IsTrue(winTextObj.activeSelf, "Win text must become visible before scene transition.");

        // Re-invoking CheckForWin during the delay window must remain guarded.
        checkForWinMethod.Invoke(controller, null);
        Assert.IsTrue((bool)gameControlType.GetField("isTransitioning", InstanceFlags).GetValue(controller));

        yield return null;
    }

    [UnityTest]
    public IEnumerator MachController_TriggerRemovesOnlyTriggerBoxCollider()
    {
        Type machType = FindType("machcontroller");
        Assert.IsNotNull(machType, "machcontroller type not found.");

        GameObject machObj = Track(new GameObject("MachTest"));
        BoxCollider2D solidCollider = machObj.AddComponent<BoxCollider2D>();
        solidCollider.isTrigger = false;
        BoxCollider2D triggerCollider = machObj.AddComponent<BoxCollider2D>();
        triggerCollider.isTrigger = true;
        MonoBehaviour mach = (MonoBehaviour)machObj.AddComponent(machType);

        GameObject playerObj = Track(new GameObject("PlayerTest"));
        playerObj.tag = "Player";
        BoxCollider2D playerCollider = playerObj.AddComponent<BoxCollider2D>();

        MethodInfo onTriggerEnter = machType.GetMethod("OnTriggerEnter2D", InstanceFlags);
        Assert.IsNotNull(onTriggerEnter, "machcontroller.OnTriggerEnter2D not found.");

        onTriggerEnter.Invoke(mach, new object[] { playerCollider });
        yield return null;

        BoxCollider2D[] remaining = machObj.GetComponents<BoxCollider2D>();
        Assert.AreEqual(1, remaining.Length, "Only the trigger BoxCollider2D should be destroyed.");
        Assert.IsFalse(remaining[0].isTrigger, "The solid BoxCollider2D must be preserved.");
    }

    [UnityTest]
    public IEnumerator BrokenCannon_RemovesObstacleWhenOptionalSmokeIsMissing()
    {
        Type cannonType = FindType("BrokenCannon");
        Type bulletType = FindType("BulletLvl4");
        Assert.IsNotNull(cannonType, "BrokenCannon type not found.");
        Assert.IsNotNull(bulletType, "BulletLvl4 type not found.");

        GameObject cannonObj = Track(new GameObject("CannonTest"));
        MonoBehaviour cannon = (MonoBehaviour)cannonObj.AddComponent(cannonType);

        GameObject bulletObj = Track(new GameObject("BulletTest"));
        Component bullet = bulletObj.AddComponent(bulletType);

        GameObject obstacleObj = Track(new GameObject("ObstacleTest"));
        obstacleObj.SetActive(true);

        cannonType.GetField("cannonBall", InstanceFlags).SetValue(cannon, bullet);
        cannonType.GetField("smokeEffect", InstanceFlags).SetValue(cannon, null);
        cannonType.GetField("smokeDelay", InstanceFlags).SetValue(cannon, 0.01f);
        cannonType.GetField("ObstacleToDisappear", InstanceFlags).SetValue(cannon, obstacleObj);

        MethodInfo fireMethod = cannonType.GetMethod("FireCannon", InstanceFlags);
        Assert.IsNotNull(fireMethod, "BrokenCannon.FireCannon not found.");

        fireMethod.Invoke(cannon, null);
        yield return new WaitForSeconds(0.05f);

        Assert.IsFalse(obstacleObj.activeSelf, "Obstacle should be disabled even when smokeEffect is unassigned.");
    }

    private GameObject Track(GameObject obj)
    {
        createdObjects.Add(obj);
        return obj;
    }

    private static Type FindType(string typeName)
    {
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            Type type = assemblies[i].GetType(typeName, false);
            if (type != null)
            {
                return type;
            }
        }
        return null;
    }
}
