using UnityEngine;

/// <summary>
/// Game Initialization Manager - Sets up all performance and optimization systems
/// MOBILE OPTIMIZED: Adaptive quality, device-based framerate, automatic optimization
/// </summary>
[DefaultExecutionOrder(-1000)] // Run first
public class GameInitializer : MonoBehaviour
{
    [Header("Performance Systems")]
    [SerializeField] private bool enableFPSCounter = false;
    [SerializeField] private bool enableOptimizations = true;
    [SerializeField] private bool enableObjectPooling = true;
    
    [Header("FPS Settings")]
    [SerializeField] private bool autoDetectOptimalFPS = true;
    [SerializeField] private int manualTargetFPS = 60; // Used if autoDetect is false
    [SerializeField] private bool disableVSync = true;
    [SerializeField] private bool matchRefreshRate = true; // Try to match device screen refresh rate
    [SerializeField] private int maxTargetFPS = 60; // Capped at 60 to avoid mobile thermal throttling
    
    [Header("Mobile Settings")]
    [SerializeField] private bool autoDetectQuality = true;

    [Header("Debug")]
    [SerializeField] private bool showInitLogs = true;
    
    private static bool hasInitialized = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        hasInitialized = false;
    }
    
    // Device performance tier
    private enum DeviceTier { Low, Medium, High, Ultra }
    
    private void Awake()
    {
        // Only initialize once
        if (hasInitialized)
        {
            Destroy(gameObject);
            return;
        }
        
        hasInitialized = true;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        
        if (showInitLogs)
        {
            Debug.Log("[GameInitializer] Starting game initialization...");
        }
        
        InitializePerformanceSystems();
    }
    
    private void InitializePerformanceSystems()
    {
        // 1. Detect device tier
        DeviceTier deviceTier = DetectDeviceTier();
        
        // 2. Setup quality settings based on device
        if (autoDetectQuality)
        {
            SetQualityForDevice(deviceTier);
        }
        
        // 3. Setup FPS and Frame Rate
        SetupFrameRate(deviceTier);
        
        // 4. Create FPS Counter
        if (enableFPSCounter)
        {
            CreateFPSCounter();
        }

        // 5. Create Object Pool
        if (enableObjectPooling)
        {
            CreateObjectPool();
        }
        
        // 6. Apply mobile-specific optimizations (always enforce low-overhead physics & sleep policy)
        if (enableOptimizations)
        {
            OptimizeForMobile(deviceTier);
        }
        
        if (showInitLogs)
        {
            Debug.Log("[GameInitializer] ✅ Initialization complete!");
            LogSystemInfo(deviceTier);
        }
    }
    
    /// <summary>
    /// Detect device performance tier based on specs
    /// </summary>
    private DeviceTier DetectDeviceTier()
    {
        int memoryMB = SystemInfo.systemMemorySize;
        int cpuCores = SystemInfo.processorCount;
        string gpuName = SystemInfo.graphicsDeviceName.ToLower();
        
        // Ultra tier: Flagship devices
        if (memoryMB >= 8000 && cpuCores >= 8)
        {
            if (showInitLogs)
                Debug.Log("[GameInitializer] Device Tier: ULTRA (Flagship)");
            return DeviceTier.Ultra;
        }
        
        // High tier: High-end devices
        if (memoryMB >= 6000 && cpuCores >= 6)
        {
            if (showInitLogs)
                Debug.Log("[GameInitializer] Device Tier: HIGH (Premium)");
            return DeviceTier.High;
        }
        
        // Medium tier: Mid-range devices
        if (memoryMB >= 3000 && cpuCores >= 4)
        {
            if (showInitLogs)
                Debug.Log("[GameInitializer] Device Tier: MEDIUM (Mid-Range)");
            return DeviceTier.Medium;
        }
        
        // Low tier: Budget devices
        if (showInitLogs)
            Debug.Log("[GameInitializer] Device Tier: LOW (Budget)");
        return DeviceTier.Low;
    }
    
    /// <summary>
    /// Set quality level based on device tier
    /// </summary>
    private void SetQualityForDevice(DeviceTier tier)
    {
        int maxLevel = Mathf.Max(0, QualitySettings.names.Length - 1);
        int targetLevel = 0;

        switch (tier)
        {
            case DeviceTier.Ultra:
                targetLevel = Mathf.Clamp(2, 0, maxLevel); // High
                QualitySettings.SetQualityLevel(targetLevel, true);
                if (showInitLogs)
                    Debug.Log("[GameInitializer] Quality: HIGH (all features enabled)");
                break;

            case DeviceTier.High:
                targetLevel = Mathf.Clamp(1, 0, maxLevel); // Medium
                QualitySettings.SetQualityLevel(targetLevel, true);
                if (showInitLogs)
                    Debug.Log("[GameInitializer] Quality: MEDIUM (balanced)");
                break;

            case DeviceTier.Medium:
            case DeviceTier.Low:
                targetLevel = Mathf.Clamp(0, 0, maxLevel); // Low
                QualitySettings.SetQualityLevel(targetLevel, true);
                if (showInitLogs)
                    Debug.Log("[GameInitializer] Quality: LOW (performance optimized)");
                break;
        }
    }
    
    private void SetupFrameRate(DeviceTier tier)
    {
        // Disable VSync
        if (disableVSync)
        {
            QualitySettings.vSyncCount = 0;
        }
        
        int targetFPS;
        
        if (autoDetectOptimalFPS)
        {
            // Set FPS based on device tier (using traditional switch for C# 7.3 compatibility)
            switch (tier)
            {
                case DeviceTier.Ultra:
                    targetFPS = -1;  // Uncapped for flagship devices
                    break;
                case DeviceTier.High:
                    targetFPS = -1;  // Uncapped for high-end devices
                    break;
                case DeviceTier.Medium:
                    targetFPS = 60;  // Cap at 60 for mid-range
                    break;
                case DeviceTier.Low:
                    targetFPS = 30;  // Cap at 30 for budget devices
                    break;
                default:
                    targetFPS = 60;
                    break;
            }
            
            // Try to match screen refresh rate for high-end devices
            int currentRefreshRate = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            if (matchRefreshRate && (tier == DeviceTier.Ultra || tier == DeviceTier.High))
            {
                if (currentRefreshRate > 60)
                {
                    targetFPS = currentRefreshRate;
                    if (showInitLogs)
                        Debug.Log($"[GameInitializer] Detected {currentRefreshRate}Hz display, matching refresh rate");
                }
            }
            
            // Apply max FPS cap if set
            if (maxTargetFPS > 0 && (targetFPS == -1 || targetFPS > maxTargetFPS))
            {
                targetFPS = maxTargetFPS;
                if (showInitLogs)
                    Debug.Log($"[GameInitializer] Capping FPS at {maxTargetFPS}");
            }
        }
        else
        {
            targetFPS = manualTargetFPS;
        }
        
        Application.targetFrameRate = targetFPS;
        
        if (showInitLogs)
        {
            string fpsString = targetFPS == -1 ? "UNCAPPED" : targetFPS.ToString();
            int screenRefresh = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            Debug.Log($"[GameInitializer] Target FPS: {fpsString} | VSync: {(disableVSync ? "OFF" : "ON")} | Screen: {screenRefresh}Hz");
        }
    }
    
    private void CreateFPSCounter()
    {
        GameObject fpsObject = new GameObject("FPSCounter");
        fpsObject.transform.SetParent(transform);
        fpsObject.AddComponent<FPSCounter>();
        
        if (showInitLogs)
        {
            Debug.Log("[GameInitializer] ✅ FPS Counter created (Press F1 to toggle)");
        }
    }
    
    private void CreateObjectPool()
    {
        GameObject poolObject = new GameObject("ObjectPool");
        poolObject.transform.SetParent(transform);
        poolObject.AddComponent<ObjectPool>();
        
        if (showInitLogs)
        {
            Debug.Log("[GameInitializer] ✅ Object Pool created");
        }
    }
    
    private void OptimizeForMobile(DeviceTier tier)
    {
        // Prevent screen from sleeping
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        
        // Adjust settings based on tier
        switch (tier)
        {
            case DeviceTier.Low:
                QualitySettings.shadowDistance = 20f;
                QualitySettings.pixelLightCount = 1;
                QualitySettings.shadows = ShadowQuality.Disable;
                Physics.defaultSolverIterations = 4;
                break;
                
            case DeviceTier.Medium:
                QualitySettings.shadowDistance = 0f;
                QualitySettings.pixelLightCount = 1;
                QualitySettings.shadows = ShadowQuality.Disable;
                Physics.defaultSolverIterations = 4;
                break;
                
            case DeviceTier.High:
            case DeviceTier.Ultra:
                QualitySettings.shadowDistance = 0f;
                QualitySettings.pixelLightCount = 2;
                QualitySettings.shadows = ShadowQuality.Disable;
                Physics.defaultSolverIterations = 6;
                break;
        }
        
        // Common mobile optimizations
        Physics.defaultSolverVelocityIterations = 1;
#if !UNITY_6000_0_OR_NEWER
        Physics.autoSyncTransforms = false;
#endif
        
        if (showInitLogs)
        {
            Debug.Log("[GameInitializer] ✅ Mobile optimizations applied");
        }
    }
    
    private void LogSystemInfo(DeviceTier tier)
    {
        string fpsString = Application.targetFrameRate == -1 ? "UNCAPPED" : Application.targetFrameRate.ToString();
        
        Debug.Log("=== GAME INITIALIZED ===");
        Debug.Log($"Platform: {Application.platform}");
        Debug.Log($"Device: {SystemInfo.deviceModel}");
        Debug.Log($"Device Tier: {tier}");
        Debug.Log($"GPU: {SystemInfo.graphicsDeviceName}");
        Debug.Log($"Memory: {SystemInfo.systemMemorySize} MB");
        Debug.Log($"CPU Cores: {SystemInfo.processorCount}");
        Debug.Log($"Target FPS: {fpsString}");
        Debug.Log($"Quality: {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
        Debug.Log($"Screen: {Screen.width}x{Screen.height} @ {Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value)}Hz");
        Debug.Log("=======================");
    }
}
