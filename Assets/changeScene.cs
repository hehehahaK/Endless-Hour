using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class changeScene : MonoBehaviour
{
    public Chronovar chronovar;
    public int sceneIndex; // index  Settings

    private bool hasLoaded = false; // prevent multiple loads

    private void Awake()
    {
        if (chronovar == null)
        {
            Debug.LogError("changeScene requires a Chronovar reference.", this);
            enabled = false;
            return;
        }

        if (sceneIndex < 0 || sceneIndex >= SceneManager.sceneCountInBuildSettings)
        {
            Debug.LogError("changeScene has an invalid build index: " + sceneIndex, this);
            enabled = false;
            return;
        }
        chronovar.Defeated += OnBossDefeated;
    }

    private void OnBossDefeated()
    {
        if (isActiveAndEnabled && !hasLoaded)
        {
            hasLoaded = true;
            StartCoroutine(LoadScene());
        }
    }

    private IEnumerator LoadScene()
    {
        // small delay
        yield return new WaitForSecondsRealtime(0.1f);

        AsyncOperation load = SceneManager.LoadSceneAsync(sceneIndex);
        if (InventoryController.Instance != null)
            InventoryController.Instance.SuspendInputDuringLoad(load);
        yield return load;
    }

    private void OnDestroy()
    {
        if (chronovar != null) chronovar.Defeated -= OnBossDefeated;
    }
}
