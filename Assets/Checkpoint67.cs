using UnityEngine;

public class Checkpoint67 : MonoBehaviour
{
    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
            FindObjectOfType<LevelManager>().SetCheckpoint(transform);
    }
}
