using UnityEngine;
using UnityEngine.SceneManagement;
using System.Threading.Tasks;
using System;

/// <summary>
/// Professional scene manager with async loading and proper error handling
/// Manages all scene transitions with loading screen integration
/// </summary>
public class MenuSceneManager : MonoBehaviour
{
    [Header("Scene Configuration")]
    [SerializeField] private string mainMenuSceneName = "Main Menu";
    [SerializeField] private string gameSceneName = "Level 1";

    [Header("Loading Configuration")]
    [SerializeField] private float minimumLoadTime = 0.8f; // Reduced for faster restarts
    [SerializeField] private bool simulateProgress = false;
    [SerializeField] private float progressSimulationSpeed = 0.5f;

    [Header("References")]
    [SerializeField] private LoadingScreenManager loadingScreen;

    // State tracking
    private bool isLoading = false;
    private static MenuSceneManager instance;

    /// <summary>App-lifetime scene loader, created with the Main Menu and kept across scene loads.</summary>
    public static MenuSceneManager Instance => instance;

    private MainMenuManager mainMenu;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    /// <summary>Called by the Main Menu screen when its scene loads.</summary>
    public void RegisterMainMenu(MainMenuManager menu)
    {
        mainMenu = menu;
    }

    private void Awake()
    {
        // Singleton pattern with DontDestroyOnLoad
        if (instance == null)
        {
            instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            Debug.Log("[MenuSceneManager] Initialized and set to DontDestroyOnLoad");
        }
        else if (instance != this)
        {
            Debug.Log("[MenuSceneManager] Duplicate instance found, destroying");
            Destroy(gameObject);
            return;
        }

        // Find or validate loading screen - will retry in Start if not found
        FindLoadingScreen();
    }

    private void Start()
    {
        // Retry finding loading screen if it wasn't found in Awake
        if (loadingScreen == null)
        {
            Debug.LogWarning("[MenuSceneManager] LoadingScreen was null in Awake, retrying in Start...");
            FindLoadingScreen();
        }
    }

    /// <summary>
    /// Find and validate loading screen manager
    /// </summary>
    private void FindLoadingScreen()
    {
        if (loadingScreen == null)
        {
            loadingScreen = LoadingScreenManager.Instance;
            
            if (loadingScreen != null)
            {
                Debug.Log("[MenuSceneManager] ✓ LoadingScreenManager found and linked");
            }
            else
            {
                Debug.LogError("[MenuSceneManager] ✗ LoadingScreenManager NOT FOUND! Loading screen will not appear!");
            }
        }
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    #region Public API

    /// <summary>
    /// Load the game scene asynchronously
    /// </summary>
    public async void LoadGameScene()
    {
        if (isLoading)
        {
            Debug.LogWarning("[MenuSceneManager] Already loading a scene");
            return;
        }

        await LoadSceneAsync(gameSceneName);
    }

    /// <summary>
    /// Load the main menu scene asynchronously
    /// </summary>
    public async void LoadMainMenuScene()
    {
        if (isLoading)
        {
            Debug.LogWarning("[MenuSceneManager] Already loading a scene");
            return;
        }

        await LoadSceneAsync(mainMenuSceneName);
    }

    /// <summary>
    /// Reload the current scene
    /// </summary>
    public async void ReloadCurrentScene()
    {
        if (isLoading)
        {
            Debug.LogWarning("[MenuSceneManager] Already loading a scene");
            return;
        }

        string currentScene = SceneManager.GetActiveScene().name;
        await LoadSceneAsync(currentScene);
    }

    /// <summary>
    /// Quit the application
    /// </summary>
    public void QuitGame()
    {
        Debug.Log("[MenuSceneManager] Quitting game");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>
    /// Check if currently loading
    /// </summary>
    public bool IsLoading => isLoading;

    #endregion

    #region Async Scene Loading

    /// <summary>
    /// Validate if scene exists in build settings
    /// </summary>
    private bool IsSceneInBuildSettings(string sceneName)
    {
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string scenePath = UnityEngine.SceneManagement.SceneUtility.GetScenePathByBuildIndex(i);
            string name = System.IO.Path.GetFileNameWithoutExtension(scenePath);
            if (name == sceneName)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Load scene asynchronously with professional loading screen
    /// </summary>
    private async Task LoadSceneAsync(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogError("[MenuSceneManager] Scene name is null or empty");
            return;
        }

        // Validate scene exists in build settings
        if (!IsSceneInBuildSettings(sceneName))
        {
            Debug.LogError($"[MenuSceneManager] Scene '{sceneName}' not found in build settings!");
            ShowErrorMessage($"Cannot load scene: {sceneName} not in build settings");
            return;
        }

        isLoading = true;
        float startTime = Time.realtimeSinceStartup;

        try
        {
            Debug.Log($"[MenuSceneManager] Starting to load scene: {sceneName}");

            // CRITICAL: Ensure loading screen is found before showing
            if (loadingScreen == null)
            {
                Debug.LogWarning("[MenuSceneManager] Loading screen was null, attempting to find it now...");
                loadingScreen = LoadingScreenManager.Instance;
                
                if (loadingScreen == null)
                {
                    Debug.LogError("[MenuSceneManager] CRITICAL: LoadingScreenManager still not found! Scene will load without loading screen.");
                }
            }

            // Show loading screen
            if (loadingScreen != null)
            {
                Debug.Log("[MenuSceneManager] Showing loading screen...");
                await loadingScreen.ShowAsync();
                if (this == null || destroyCancellationToken.IsCancellationRequested) return;
                Debug.Log("[MenuSceneManager] Loading screen visible");
            }
            else
            {
                Debug.LogError("[MenuSceneManager] No loading screen available - loading without visual feedback!");
            }

            // Hide current menu if in main menu
            HideCurrentMenu();

            // Start async scene loading
            AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName);
            if (asyncLoad == null)
            {
                Debug.LogError($"[MenuSceneManager] Failed to start LoadSceneAsync for '{sceneName}'");
                if (loadingScreen != null && loadingScreen.IsLoading)
                {
                    await loadingScreen.HideAsync();
                }
                return;
            }
            asyncLoad.allowSceneActivation = false;

            // Track progress
            float progress = 0f;

            // Phase 1: Loading scene (0% - 70%)
            while (asyncLoad.progress < 0.9f)
            {
                if (this == null || destroyCancellationToken.IsCancellationRequested) return;

                // Real progress from Unity (LoadingScreenManager handles smoothing)
                progress = asyncLoad.progress / 0.9f * 0.7f;

                if (loadingScreen != null)
                {
                    loadingScreen.SetProgress(progress, "Entering the Storm...");
                }

                await Task.Yield();
            }

            if (this == null || destroyCancellationToken.IsCancellationRequested) return;

            // Phase 2 & 3: Simulated progress stages only when explicitly enabled
            if (simulateProgress)
            {
                float stepDelaySec = 0.2f / Mathf.Max(progressSimulationSpeed, 0.1f);

                if (loadingScreen != null)
                {
                    loadingScreen.SetProgress(0.7f, "Charting Cloud Currents...");
                }
                if (!await WaitUnscaledAsync(stepDelaySec)) return;

                if (loadingScreen != null)
                {
                    loadingScreen.SetProgress(0.85f, "Ready for Takeoff!");
                }
                if (!await WaitUnscaledAsync(stepDelaySec)) return;
            }

            if (loadingScreen != null)
            {
                loadingScreen.SetProgress(0.95f, "Ready for Takeoff!");
            }

            // Ensure minimum load time for smooth UX
            float elapsedTime = Time.realtimeSinceStartup - startTime;
            if (elapsedTime < minimumLoadTime)
            {
                float remainingTime = minimumLoadTime - elapsedTime;
                Debug.Log($"[MenuSceneManager] Load finished early ({elapsedTime:F2}s). Waiting additional {remainingTime:F2}s to meet minimum display time.");
                if (!await WaitUnscaledAsync(remainingTime)) return;
            }

            // Restore time scale cleanly before activating scene (e.g. returning from paused gameplay)
            Time.timeScale = 1f;

            // Activate the scene
            asyncLoad.allowSceneActivation = true;

            // Wait for scene to fully activate
            while (!asyncLoad.isDone)
            {
                if (this == null || destroyCancellationToken.IsCancellationRequested) return;
                await Task.Yield();
            }

            // Release unused assets from the previous scene behind the loading screen
            AsyncOperation unloadOp = Resources.UnloadUnusedAssets();
            while (unloadOp != null && !unloadOp.isDone)
            {
                if (this == null || destroyCancellationToken.IsCancellationRequested) return;
                await Task.Yield();
            }

            Debug.Log($"[MenuSceneManager] Scene {sceneName} loaded successfully");

            // Complete loading (95% - 100%)
            if (loadingScreen != null)
            {
                await loadingScreen.CompleteLoadingAsync();
            }

            if (this == null || destroyCancellationToken.IsCancellationRequested) return;

            // Post-load initialization
            await OnSceneLoadedAsync(sceneName);

            Debug.Log("[MenuSceneManager] Scene loading completed. Time scale control handed to scene systems.");


        }
        catch (Exception ex)
        {
            Debug.LogError($"[MenuSceneManager] Error loading scene {sceneName}: {ex.Message}\n{ex.StackTrace}");

            // Show user-friendly error message
            ShowErrorMessage($"Failed to load scene: {sceneName}. Please restart the game.");

            // Hide loading screen on error
            if (loadingScreen != null && loadingScreen.IsLoading)
            {
                await loadingScreen.HideAsync();
            }
        }
        finally
        {
            isLoading = false;
            Debug.Log($"[MenuSceneManager] Loading process completed");
        }
    }

    /// <summary>
    /// Called after scene is loaded
    /// </summary>
    private async Task OnSceneLoadedAsync(string sceneName)
    {
        // Wait a frame for scene to initialize
        await Task.Yield();

        // Scene-specific initialization
        if (sceneName == mainMenuSceneName)
        {
            Debug.Log("[MenuSceneManager] Main menu loaded, initializing menu systems");
            InitializeMainMenu();
        }
        else if (sceneName == gameSceneName)
        {
            Debug.Log("[MenuSceneManager] Game scene loaded, initializing gameplay");
            InitializeGameplay();
        }
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Hide current menu panels
    /// </summary>
    private void HideCurrentMenu()
    {
        string currentScene = SceneManager.GetActiveScene().name;

        if (currentScene == mainMenuSceneName)
        {
            if (mainMenu != null)
            {
                mainMenu.HideAllPanels();
                Debug.Log("[MenuSceneManager] Hidden main menu panels");
            }
        }
    }

    /// <summary>
    /// Initialize main menu after loading
    /// </summary>
    private void InitializeMainMenu()
    {
        if (mainMenu != null)
            mainMenu.ShowMainMenu();
    }

    /// <summary>
    /// Initialize gameplay after loading
    /// </summary>
    private void InitializeGameplay()
    {
        // DO NOT resume time here - GameStartManager handles game pause/resume with countdown
        Debug.Log("[MenuSceneManager] Gameplay initialized. Awaiting GameStartManager countdown...");
        
        // Additional gameplay initialization can go here
    }

    /// <summary>
    /// Show error message to user (basic implementation)
    /// TODO: Create proper error UI panel
    /// </summary>
    private async Task<bool> WaitUnscaledAsync(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            if (this == null || destroyCancellationToken.IsCancellationRequested)
                return false;
            elapsed += Time.unscaledDeltaTime;
            await Task.Yield();
        }
        return this != null && !destroyCancellationToken.IsCancellationRequested;
    }

    private void ShowErrorMessage(string message)
    {
        Debug.LogError($"[MenuSceneManager] ERROR: {message}");
        // For now, just log. In future, show error UI panel
        // Reset loading state so user can retry
        isLoading = false;
    }

    #endregion
}
