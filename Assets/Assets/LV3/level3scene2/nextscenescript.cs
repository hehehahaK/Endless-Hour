using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class nextscenescript : MonoBehaviour
{
    public int sceneIndexToLoad;
    private bool loading;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (loading || !other.CompareTag("Player")) return;
        if (sceneIndexToLoad < 0 || sceneIndexToLoad >= SceneManager.sceneCountInBuildSettings)
        {
            Debug.LogError("Invalid level exit " + sceneIndexToLoad, this);
            return;
        }

        loading = true;
        SceneManager.LoadScene(sceneIndexToLoad);
    }
}
