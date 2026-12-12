using UnityEngine;
using Dreamteck.Forever;
using System.Collections;

/// <summary>
/// Manages game initialization - waits for level to be ready before starting character
/// </summary>
public class GameStartManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Character character;
    [SerializeField] private CountdownController countdownController;

    [Header("Settings")]
    [SerializeField] private float maxWaitTime = 2.5f; // Reduced for faster restarts
    [Tooltip("Longest time to wait for the loading overlay to fade before starting the countdown anyway.")]
    [SerializeField] private float maxOverlayWait = 4f;

    private bool hasStarted = false;
    private CoreMovementController coreMovement;
    private Runner playerRunner;

    private void Awake()
    {
        // PAUSE THE GAME IMMEDIATELY - before anything can move
        // This ensures zero gameplay happens before countdown completes
        Time.timeScale = 0f;
        Debug.Log("[GameStartManager] ✓ Game paused on scene load - awaiting countdown");

        // Auto-find character (OPTIONAL - game can work without it)
        if (character == null)
        {
            character = FindFirstObjectByType<Character>();
        }

        // Also support active Player.prefab stack (CoreMovementController + Runner)
        coreMovement = character != null
            ? character.GetComponent<CoreMovementController>()
            : FindFirstObjectByType<CoreMovementController>();
        playerRunner = character != null
            ? character.GetComponent<Runner>()
            : (coreMovement != null ? coreMovement.GetComponent<Runner>() : null);

        if (character == null && coreMovement == null)
        {
            Debug.LogWarning("[GameStartManager] No Character or CoreMovementController found - continuing without player lock");
        }

        // Auto-find countdown controller
        if (countdownController == null)
        {
            countdownController = FindFirstObjectByType<CountdownController>();
        }

        // Disable player movement components to prevent ANY movement before countdown ends
        if (character != null)
        {
            character.enabled = false;

            var follower = character.GetComponent<CharacterPathFollower>();
            if (follower != null)
            {
                follower.enabled = false;
                Debug.Log("[GameStartManager] Disabled CharacterPathFollower");
            }

            var input = character.GetComponent<CharacterInput>();
            if (input != null)
            {
                input.enabled = false;
                Debug.Log("[GameStartManager] Disabled CharacterInput");
            }
        }

        if (coreMovement != null)
        {
            coreMovement.enabled = false;
        }

        if (playerRunner != null && !(playerRunner is CharacterPathFollower))
        {
            playerRunner.enabled = false;
        }
    }

    private void Start()
    {
        StartCoroutine(WaitForLevelAndStart());
    }

    private void OnDestroy()
    {
        if (countdownController != null)
        {
            countdownController.OnCountdownComplete -= OnCountdownFinished;
        }
    }

    private IEnumerator WaitForLevelAndStart()
    {
        Debug.Log("[GameStartManager] Waiting for level...");

        float waitStart = Time.realtimeSinceStartup;

        // Wait for LevelGenerator instance using unscaled realtime (timeScale is 0)
        while (LevelGenerator.instance == null)
        {
            if (Time.realtimeSinceStartup - waitStart > maxWaitTime)
            {
                Debug.LogWarning("[GameStartManager] LevelGenerator timeout, starting anyway");
                break;
            }
            yield return null;
        }

        // Wait for level to be ready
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

        // Let the loading overlay finish fading out so the countdown is actually visible.
        // Capped so a stuck overlay can never block the run.
        waitStart = Time.realtimeSinceStartup;
        while (LoadingScreenManager.Instance != null && LoadingScreenManager.Instance.IsLoading &&
               Time.realtimeSinceStartup - waitStart < maxOverlayWait)
        {
            yield return null;
        }

        // Game is already paused from Awake - start countdown now
        Debug.Log("[GameStartManager] Level ready, starting countdown NOW");

        // Start countdown if available, otherwise start game directly
        if (countdownController != null)
        {
            countdownController.OnCountdownComplete += OnCountdownFinished;
            countdownController.StartCountdown();
        }
        else
        {
            Debug.LogWarning("[GameStartManager] CountdownController not found, starting game directly");
            Time.timeScale = 1f; // Resume if no countdown
            StartGame();
        }
    }

    private void OnCountdownFinished()
    {
        // Unsubscribe from event
        if (countdownController != null)
        {
            countdownController.OnCountdownComplete -= OnCountdownFinished;
        }

        StartGame();
    }

    private void StartGame()
    {
        if (hasStarted) return;
        hasStarted = true;

        // Enable and initialize legacy Character stack if present
        if (character != null)
        {
            var follower = character.GetComponent<CharacterPathFollower>();
            if (follower != null) follower.enabled = true;

            var input = character.GetComponent<CharacterInput>();
            if (input != null) input.enabled = true;

            character.enabled = true;
            character.InitializeCharacter();
            Debug.Log("[GameStartManager] ✅ Character started!");
        }

        // Enable active Player.prefab stack
        if (playerRunner != null && !(playerRunner is CharacterPathFollower))
        {
            playerRunner.enabled = true;
        }

        if (coreMovement != null)
        {
            coreMovement.enabled = true;
        }

        Debug.Log("[GameStartManager] ✅ Game started!");
    }

    public bool HasStarted => hasStarted;
}
