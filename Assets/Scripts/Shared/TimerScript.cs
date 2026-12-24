using UnityEngine;
using TMPro;

public class TimerScript : MonoBehaviour
{
    public float startTime = 30f;
    private float currentTime;
    private bool isRunning = true;

    public TextMeshProUGUI timerText;

    void Start()
    {
        currentTime = Mathf.Max(0f, startTime);
        UpdateUI();
    }

    void Update()
    {
        if (!isRunning) return;

        currentTime = Mathf.Max(0f, currentTime - Time.deltaTime);

        UpdateUI();

        if (currentTime <= 0f)
        {
            TimeUp();
        }
    }

    private int displayedSeconds = -1;

    void UpdateUI()
    {
        if (timerText == null) return;
        int seconds = Mathf.CeilToInt(currentTime);
        if (seconds == displayedSeconds) return;
        displayedSeconds = seconds;
        timerText.text = seconds.ToString();
    }

    void TimeUp()
    {
        isRunning = false;
        Debug.Log("Time's up!");
        // FAIL LOGIC HERE
    }

    public void StopTimer()
    {
        isRunning = false;
    }
}
