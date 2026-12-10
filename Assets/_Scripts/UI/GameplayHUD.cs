using UnityEngine;
using TMPro;
using System.Text;

/// <summary>
/// Manages the in-game HUD display including score, combo, and stats
/// OPTIMIZED FOR MOBILE: Reduced GC allocations, cached strings, efficient updates
/// </summary>
public class GameplayHUD : MonoBehaviour
{
    [Header("Score Display")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private string scorePrefix = "Score: ";
    
    [Header("Combo Display")]
    [SerializeField] private TextMeshProUGUI comboText;
    [SerializeField] private GameObject comboPanel;
    [SerializeField] private string comboPrefix = "Combo x";
    [SerializeField] private float comboDisplayDuration = 2f;
    
    [Header("Stats Display")]
    [SerializeField] private TextMeshProUGUI statsText;
    [SerializeField] private bool showStats = false;
    
    [Header("Animation")]
    [SerializeField] private bool animateScoreChange = true;
    [SerializeField] private float scorePunchScale = 1.2f;
    [SerializeField] private float punchDuration = 0.2f;
    
    // Cached values to reduce GC
    private int currentDisplayedScore = 0;
    private float comboHideTimer = 0f;
    private Vector3 originalScoreScale;
    private Coroutine scorePunchCoroutine;
    private StringBuilder stringBuilder = new StringBuilder(32);
    private bool isSubscribed = false;
    private int lastTotal = -1;
    private int lastSuccess = -1;
    private int lastFailed = -1;
    
    private void Start()
    {
        if (scoreText != null)
        {
            originalScoreScale = scoreText.transform.localScale;
        }
        
        // Subscribe to ObstacleManager events
        SubscribeToEvents();
        
        // Initialize display
        UpdateScore(0);
        UpdateComboDisplay();
        
        if (comboPanel != null)
        {
            comboPanel.SetActive(false);
        }
    }
    
    private void SubscribeToEvents()
    {
        if (isSubscribed) return;
        
        if (ObstacleManager.Instance != null)
        {
            ObstacleManager.Instance.OnScoreChanged += UpdateScore;
            ObstacleManager.Instance.OnObstacleInteraction += OnObstacleInteraction;
            isSubscribed = true;
        }
    }
    
    private void OnEnable()
    {
        SubscribeToEvents();
    }
    
    private void OnDisable()
    {
        // Unsubscribe when disabled
        if (isSubscribed && ObstacleManager.Instance != null)
        {
            ObstacleManager.Instance.OnScoreChanged -= UpdateScore;
            ObstacleManager.Instance.OnObstacleInteraction -= OnObstacleInteraction;
            isSubscribed = false;
        }
    }
    
    private void Update()
    {
        // Retry subscription only once if not subscribed
        if (!isSubscribed)
        {
            SubscribeToEvents();
        }
        
        // Handle combo panel auto-hide
        if (comboPanel != null && comboPanel.activeSelf)
        {
            comboHideTimer -= Time.deltaTime;
            if (comboHideTimer <= 0f)
            {
                comboPanel.SetActive(false);
            }
        }
        
        // Update stats if enabled (consider using InvokeRepeating for this)
        if (showStats && statsText != null)
        {
            UpdateStatsDisplay();
        }
    }
    
    /// <summary>
    /// Update score display (OPTIMIZED: Reuses StringBuilder)
    /// </summary>
    private void UpdateScore(int newScore)
    {
        currentDisplayedScore = newScore;
        
        if (scoreText != null)
        {
            // Use StringBuilder to reduce GC allocations
            stringBuilder.Clear();
            stringBuilder.Append(scorePrefix);
            stringBuilder.Append(newScore);
            scoreText.text = stringBuilder.ToString();
            
            if (animateScoreChange && newScore > 0)
            {
                AnimateScoreChange();
            }
        }
    }
    
    /// <summary>
    /// Handle obstacle interaction events
    /// </summary>
    private void OnObstacleInteraction(ObstacleBase obstacle, bool success)
    {
        if (success)
        {
            UpdateComboDisplay();
        }
    }
    
    /// <summary>
    /// Update combo multiplier display
    /// </summary>
    private void UpdateComboDisplay()
    {
        if (ObstacleManager.Instance == null) return;
        
        float comboMultiplier = ObstacleManager.Instance.GetComboMultiplier();
        
        if (comboText != null)
        {
            if (comboMultiplier > 1f)
            {
                comboText.text = comboPrefix + comboMultiplier.ToString("F1");
                
                if (comboPanel != null)
                {
                    comboPanel.SetActive(true);
                    comboHideTimer = comboDisplayDuration;
                }
            }
            else
            {
                if (comboPanel != null)
                {
                    comboPanel.SetActive(false);
                }
            }
        }
    }
    
    /// <summary>
    /// Update stats display (OPTIMIZED: Cached StringBuilder)
    /// </summary>
    private void UpdateStatsDisplay()
    {
        if (ObstacleManager.Instance == null || statsText == null) return;
        
        var stats = ObstacleManager.Instance.GetStats();
        if (stats.total == lastTotal && stats.success == lastSuccess && stats.failed == lastFailed)
            return;

        lastTotal = stats.total;
        lastSuccess = stats.success;
        lastFailed = stats.failed;
        
        // Use StringBuilder to avoid string allocation
        stringBuilder.Clear();
        stringBuilder.Append("Total: ");
        stringBuilder.Append(stats.total);
        stringBuilder.Append(" | Success: ");
        stringBuilder.Append(stats.success);
        stringBuilder.Append(" | Failed: ");
        stringBuilder.Append(stats.failed);
        
        statsText.text = stringBuilder.ToString();
    }
    
    /// <summary>
    /// Animate score text when it changes
    /// </summary>
    private void AnimateScoreChange()
    {
        if (scoreText == null) return;
        
        if (scorePunchCoroutine != null)
        {
            StopCoroutine(scorePunchCoroutine);
        }
        
        scorePunchCoroutine = StartCoroutine(ScorePunchAnimation());
    }
    
    /// <summary>
    /// Score punch animation coroutine
    /// </summary>
    private System.Collections.IEnumerator ScorePunchAnimation()
    {
        float elapsed = 0f;
        
        // Scale up
        while (elapsed < punchDuration / 2f)
        {
            elapsed += Time.deltaTime;
            float progress = elapsed / (punchDuration / 2f);
            scoreText.transform.localScale = Vector3.Lerp(originalScoreScale, originalScoreScale * scorePunchScale, progress);
            yield return null;
        }
        
        elapsed = 0f;
        
        // Scale back down
        while (elapsed < punchDuration / 2f)
        {
            elapsed += Time.deltaTime;
            float progress = elapsed / (punchDuration / 2f);
            scoreText.transform.localScale = Vector3.Lerp(originalScoreScale * scorePunchScale, originalScoreScale, progress);
            yield return null;
        }
        
        scoreText.transform.localScale = originalScoreScale;
    }
    
    /// <summary>
    /// Public method to reset the HUD
    /// </summary>
    public void ResetHUD()
    {
        UpdateScore(0);
        UpdateComboDisplay();
        
        if (comboPanel != null)
        {
            comboPanel.SetActive(false);
        }
    }
}
