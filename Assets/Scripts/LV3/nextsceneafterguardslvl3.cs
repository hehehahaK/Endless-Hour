using UnityEngine;
using UnityEngine.SceneManagement;

public class nextsceneafterguardslvl3 : MonoBehaviour
{

    public GameObject guard1; 
    public GameObject guard2; 


    public int sceneIndexToLoad; 

    private bool loading;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (loading || !other.CompareTag("Player")) return;
        if (guard1 != null || guard2 != null) return;
        if (sceneIndexToLoad < 0 || sceneIndexToLoad >= SceneManager.sceneCountInBuildSettings)
        {
            Debug.LogError("Invalid level exit " + sceneIndexToLoad, this);
            return;
        }

        loading = true;
        SceneManager.LoadScene(sceneIndexToLoad);
    }
}
