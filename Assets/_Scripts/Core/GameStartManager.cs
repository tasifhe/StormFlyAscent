using UnityEngine;
using Dreamteck.Forever;
using System.Collections;

/// <summary>
/// Holds the run until the level is generated and the loading overlay has faded, plays the countdown,
/// then releases the player. All references are wired in the scene.
/// </summary>
public class GameStartManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CoreMovementController playerMovement;
    [SerializeField] private Runner playerRunner;
    [SerializeField] private CountdownController countdownController;

    [Header("Settings")]
    [SerializeField] private float maxWaitTime = 2.5f;
    [Tooltip("Longest time to wait for the loading overlay to fade before starting the countdown anyway.")]
    [SerializeField] private float maxOverlayWait = 4f;

    private bool hasStarted = false;

    public bool HasStarted => hasStarted;

    private void Awake()
    {
        // Freeze before anything can move; the countdown runs on unscaled time.
        Time.timeScale = 0f;

        if (playerMovement == null)
            Debug.LogWarning("[GameStartManager] Player movement is not assigned; the run will start without a player lock.", this);

        if (playerMovement != null)
            playerMovement.enabled = false;
        if (playerRunner != null)
            playerRunner.enabled = false;
    }

    private void Start()
    {
        StartCoroutine(WaitForLevelAndStart());
    }

    private void OnDestroy()
    {
        if (countdownController != null)
            countdownController.OnCountdownComplete -= OnCountdownFinished;
    }

    private IEnumerator WaitForLevelAndStart()
    {
        float waitStart = Time.realtimeSinceStartup;

        while (LevelGenerator.instance == null)
        {
            if (Time.realtimeSinceStartup - waitStart > maxWaitTime)
            {
                Debug.LogWarning("[GameStartManager] LevelGenerator timeout, starting anyway");
                break;
            }
            yield return null;
        }

        if (LevelGenerator.instance != null)
        {
            waitStart = Time.realtimeSinceStartup;
            while (!LevelGenerator.instance.ready)
            {
                if (Time.realtimeSinceStartup - waitStart > maxWaitTime)
                {
                    Debug.LogWarning("[GameStartManager] Level not ready, starting anyway");
                    break;
                }
                yield return null;
            }
        }

        // Let the loading overlay finish fading so the countdown is visible. Capped so a stuck
        // overlay can never block the run.
        waitStart = Time.realtimeSinceStartup;
        while (LoadingScreenManager.Instance != null && LoadingScreenManager.Instance.IsLoading &&
               Time.realtimeSinceStartup - waitStart < maxOverlayWait)
        {
            yield return null;
        }

        if (countdownController != null)
        {
            countdownController.OnCountdownComplete += OnCountdownFinished;
            countdownController.StartCountdown();
        }
        else
        {
            Debug.LogWarning("[GameStartManager] CountdownController not assigned, starting directly", this);
            Time.timeScale = 1f;
            StartGame();
        }
    }

    private void OnCountdownFinished()
    {
        if (countdownController != null)
            countdownController.OnCountdownComplete -= OnCountdownFinished;

        StartGame();
    }

    private void StartGame()
    {
        if (hasStarted) return;
        hasStarted = true;

        if (playerRunner != null)
            playerRunner.enabled = true;
        if (playerMovement != null)
            playerMovement.enabled = true;
    }
}
