using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// MOBILE OPTIMIZATION: Automatically disables Raycast Target on UI elements that don't need input
/// UI Raycasts are expensive on mobile - only interactive elements need them enabled
/// 
/// USAGE: 
/// 1. Attach to your Canvas GameObject
/// 2. Press the "Optimize All UI" button in Inspector
/// 3. Or enable "Auto Optimize On Start" to do it automatically at runtime
/// </summary>
public class UIRaycastOptimizer : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("Automatically optimize UI on scene start")]
    [SerializeField] private bool autoOptimizeOnStart = true;
    [SerializeField] private bool verboseLogs = false;
    
    [Header("Statistics")]
    [SerializeField] private int totalUIElements = 0;
    [SerializeField] private int optimizedElements = 0;
    [SerializeField] private int keptEnabled = 0;
    
    private void Start()
    {
        if (autoOptimizeOnStart)
        {
            OptimizeUIRaycasts();
        }
    }
    
    /// <summary>
    /// Optimize all UI elements in this Canvas
    /// </summary>
    public void OptimizeUIRaycasts()
    {
        totalUIElements = 0;
        optimizedElements = 0;
        keptEnabled = 0;
        
        // Get all Graphic components (Image, Text, etc.)
        Graphic[] graphics = GetComponentsInChildren<Graphic>(true);
        
        foreach (Graphic graphic in graphics)
        {
            totalUIElements++;
            
            // Check if this element or its parents have interactive components
            bool needsRaycast = IsInteractive(graphic.gameObject);
            
            if (graphic.raycastTarget && !needsRaycast)
            {
                graphic.raycastTarget = false;
                optimizedElements++;
                if (verboseLogs)
                    Debug.Log($"[UIRaycastOptimizer] Disabled raycast on: {graphic.name}", graphic);
            }
            else if (needsRaycast)
            {
                // Ensure interactive elements have raycast enabled
                if (!graphic.raycastTarget)
                {
                    graphic.raycastTarget = true;
                    if (verboseLogs)
                        Debug.Log($"[UIRaycastOptimizer] Re-enabled raycast on interactive element: {graphic.name}", graphic);
                }
                keptEnabled++;
            }
        }

        float gainPercent = totalUIElements > 0 ? (optimizedElements * 100f / totalUIElements) : 0f;
        Debug.Log($"[UIRaycastOptimizer] Optimization Complete!\n" +
                  $"Total Elements: {totalUIElements}\n" +
                  $"Optimized (disabled): {optimizedElements}\n" +
                  $"Kept Enabled: {keptEnabled}\n" +
                  $"Performance Gain: {gainPercent:F1}% fewer raycasts");
    }
    
    /// <summary>
    /// Restore all raycasts (in case buttons stop working)
    /// </summary>
    public void RestoreAllRaycasts()
    {
        Graphic[] graphics = GetComponentsInChildren<Graphic>(true);
        int restored = 0;
        
        foreach (Graphic graphic in graphics)
        {
            if (!graphic.raycastTarget)
            {
                graphic.raycastTarget = true;
                restored++;
            }
        }
        
        Debug.Log($"[UIRaycastOptimizer] Restored {restored} raycasts. All UI elements can now receive input.");
    }
    
    /// <summary>
    /// Check if GameObject or any ancestor has interactive UI components
    /// </summary>
    private bool IsInteractive(GameObject obj)
    {
        return obj.GetComponentInParent<Selectable>(true) != null ||
               obj.GetComponentInParent<ScrollRect>(true) != null ||
               obj.GetComponentInParent<IEventSystemHandler>(true) != null;
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(UIRaycastOptimizer))]
public class UIRaycastOptimizerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        
        UIRaycastOptimizer optimizer = (UIRaycastOptimizer)target;
        
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "UI Raycasting is expensive on mobile!\n\n" +
            "This tool automatically disables 'Raycast Target' on UI elements that don't need input (decorative images, text, backgrounds, etc.)\n\n" +
            "Only interactive elements (buttons, toggles, etc.) will keep raycast enabled.",
            MessageType.Info);
        
        EditorGUILayout.Space();
        
        if (GUILayout.Button("Optimize All UI Raycasts", GUILayout.Height(40)))
        {
            optimizer.OptimizeUIRaycasts();
            EditorUtility.SetDirty(optimizer);
        }
        
        EditorGUILayout.Space();
        
        EditorGUILayout.HelpBox(
            "If buttons stop working after optimization, click the button below to restore all raycasts, then optimize again.",
            MessageType.Warning);
        
        if (GUILayout.Button("Restore All Raycasts (Fix Buttons)", GUILayout.Height(30)))
        {
            optimizer.RestoreAllRaycasts();
            EditorUtility.SetDirty(optimizer);
        }
        
        EditorGUILayout.Space();
    }
}
#endif
