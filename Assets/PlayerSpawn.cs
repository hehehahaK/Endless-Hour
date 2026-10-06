using UnityEngine;

public class PlayerSpawn : MonoBehaviour
{
    private void Start()
    {
        var player = FindObjectOfType<Atreus6PlayerSuperclassa>();
        if (player == null) return;

        player.CancelCombat();
        player.transform.position = transform.position;
        if (player.TryGetComponent(out Rigidbody2D body))
        {
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
        }
    }
}
