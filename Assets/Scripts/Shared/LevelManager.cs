using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class LevelManager : MonoBehaviour
{
    public Vector3 CurrentCheckpoint;
    public Transform player;

    void Start()
    {
        if (player != null) CurrentCheckpoint = player.position;
    }

    public void RespawnPlayer()
    {
        if (player == null) return;
        PlayerSuperclass combatant = player.GetComponent<PlayerSuperclass>();
        if (combatant != null) combatant.CancelCombat();
        Rigidbody2D body = player.GetComponent<Rigidbody2D>();
        if (body != null) { body.velocity = Vector2.zero; body.angularVelocity = 0f; }
        player.position = CurrentCheckpoint;
        foreach (Chronovar boss in FindObjectsOfType<Chronovar>())
            if (boss.gameObject.scene == player.gameObject.scene) boss.ResetEncounter();
        Physics2D.SyncTransforms();
    }

    public void SetCheckpoint(Vector3 newCheckpoint)
    {
        CurrentCheckpoint = newCheckpoint;
    }
    public void SetCheckpoint(Transform checkpointTransform)
    {
        if (checkpointTransform != null) SetCheckpoint(checkpointTransform.position);
    }
}
