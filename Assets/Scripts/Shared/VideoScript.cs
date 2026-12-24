using UnityEngine;
using UnityEngine.Video;
using UnityEngine.SceneManagement;

public class VideoScript : MonoBehaviour
{
    public VideoPlayer videoPlayer; // assign your VideoPlayer component
    public int sceneIndex; // scene to load after video

    private void OnEnable()
    {
#if UNITY_STANDALONE && !UNITY_EDITOR
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-level5") >= 0)
        {
            SceneManager.LoadSceneAsync("LV5Scene1Final");
            return;
        }
#endif
        if (videoPlayer != null)
        {
            // Subscribe to loopPointReached event, triggers when video ends
            videoPlayer.loopPointReached += OnVideoEnd;
            videoPlayer.Play(); // start video
        }
        else
        {
            Debug.LogWarning("VideoPlayer not assigned!");
        }
    }

    private void OnDisable()
    {
        if (videoPlayer != null) videoPlayer.loopPointReached -= OnVideoEnd;
    }

    private void OnVideoEnd(VideoPlayer vp)
    {
        vp.loopPointReached -= OnVideoEnd;
        if (sceneIndex < 0 || sceneIndex >= SceneManager.sceneCountInBuildSettings)
        {
            Debug.LogError("Invalid cutscene destination " + sceneIndex, this);
            return;
        }
        SceneManager.LoadScene(sceneIndex);
    }
}
