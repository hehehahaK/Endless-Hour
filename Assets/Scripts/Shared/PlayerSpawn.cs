using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerSpawn : MonoBehaviour
{
    public GameObject clockHandPrefab;

    void Start()
    {
        // Opening the second arena directly lacks the first arena's combatants.
        if (FindObjectOfType<Atreus6PlayerSuperclassa>() == null)
            SceneManager.LoadScene("LV6Scene1");
    }

    public void Place(Atreus6PlayerSuperclassa player)
    {
        var manager = FindObjectOfType<LevelManager>();
        manager.SetCheckpoint(transform.position);
        player.Respawn();
    }
}
