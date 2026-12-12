using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using System.Text;

/// <summary>
/// Manages the overhauled in-game HUD: score pill, combo streak badge, Storm Hearts lives,
/// session coins, and floating callouts. All DOTween animations linked for clean teardown.
/// </summary>
public class GameplayHUD : MonoBehaviour
{
    [Header("Score Display")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private string scorePrefix = "";

    [Header("Combo Display")]
    [SerializeField] private TextMeshProUGUI comboText;
    [SerializeField] private GameObject comboPanel;
    [SerializeField] private string comboPrefix = "x";
    [SerializeField] private float comboDisplayDuration = 2.4f;

    [Header("Lives & Coins")]
    [SerializeField] private Image[] lifeIcons;
    [SerializeField] private Color lifeActiveColor = new Color(1f, 0.35f, 0.45f, 1f);
    [SerializeField] private Color lifeLostColor = new Color(0.25f, 0.30f, 0.40f, 0.45f);
    [SerializeField] private TextMeshProUGUI coinsText;
    [SerializeField] private GameObject shieldBadge;

    [Header("Storm Surge Meter")]
    [SerializeField] private GameObject stormMeterContainer;
    [SerializeField] private UIProgressBar stormMeterBar;

    [Header("Player")]
    [Tooltip("Player's BirdVisualLoader, used for the starting perk callout.")]
    [SerializeField] private BirdVisualLoader birdVisualLoader;
    [SerializeField] private Image stormMeterFill;
    [SerializeField] private TextMeshProUGUI stormMeterLabel;

    [Header("Screen Vignette Overlays")]
    [SerializeField] private CanvasGroup damageFlashOverlay;
    [SerializeField] private CanvasGroup surgeGlowOverlay;

    [Header("Floating Callouts")]
    [SerializeField] private TextMeshProUGUI feedbackPopupText;
    [SerializeField] private Color perfectCalloutColor = new Color(1f, 0.847f, 0.302f, 1f);
    [SerializeField] private Color streakCalloutColor = new Color(0.271f, 0.941f, 1f, 1f);
    [SerializeField] private Color failCalloutColor = new Color(1f, 0.40f, 0.42f, 1f);

    [Header("Mission Toast")]
    [SerializeField] private RectTransform missionToastPanel;
    [SerializeField] private CanvasGroup missionToastGroup;
    [SerializeField] private TextMeshProUGUI missionToastText;

    [Header("Legacy Debug Stats")]
    [SerializeField] private TextMeshProUGUI statsText;
    [SerializeField] private bool showStats = false;

    [Header("Animation")]
    [SerializeField] private bool animateScoreChange = true;
    [SerializeField] private float scorePunchScale = 1.22f;
    [SerializeField] private float punchDuration = 0.22f;

    private float comboHideTimer = 0f;
    private Vector3 originalScoreScale = Vector3.one;
    private Vector2 popupRestPos;
    private bool popupPosCached = false;
    private Sequence popupSequence;
    private Sequence missionToastSequence;
    private Vector2 missionToastRestPos;
    private bool missionToastPosCached = false;
    private bool subscribedToMissions = false;
    private readonly StringBuilder stringBuilder = new StringBuilder(32);
    private bool isSubscribed = false;
    private int lastTotal = -1;
    private int lastSuccess = -1;
    private int lastFailed = -1;
    private int lastRemainingLives = -1;

    private void Start()
    {
        if (scoreText != null)
            originalScoreScale = scoreText.transform.localScale;

        if (feedbackPopupText != null)
        {
            popupRestPos = feedbackPopupText.rectTransform.anchoredPosition;
            popupPosCached = true;
            feedbackPopupText.alpha = 0f;
            feedbackPopupText.gameObject.SetActive(false);
        }

        if (statsText != null)
            statsText.gameObject.SetActive(showStats);

        SubscribeToEvents();

        UpdateScore(0);
        UpdateComboDisplay();
        UpdateLivesDisplay(animateLoss: false);
        UpdateCoinsDisplay();

        if (ObstacleManager.Instance != null)
        {
            UpdateStormMeter(ObstacleManager.Instance.StormCharge, ObstacleManager.Instance.IsStormSurgeActive);
            UpdateShieldBadge(ObstacleManager.Instance.HasStormShield);
        }
        else
        {
            UpdateStormMeter(0f, false);
            UpdateShieldBadge(false);
        }

        if (damageFlashOverlay != null)
            damageFlashOverlay.alpha = 0f;
        if (surgeGlowOverlay != null)
            surgeGlowOverlay.alpha = 0f;

        if (missionToastPanel != null)
        {
            missionToastRestPos = missionToastPanel.anchoredPosition;
            missionToastPosCached = true;
            if (missionToastGroup != null) missionToastGroup.alpha = 0f;
            missionToastPanel.gameObject.SetActive(false);
        }

        if (comboPanel != null)
            comboPanel.SetActive(false);

        DOVirtual.DelayedCall(0.35f, ShowStartingBirdPerk).SetLink(gameObject);
    }

    private void ShowStartingBirdPerk()
    {
        BirdSkin bird = birdVisualLoader != null ? birdVisualLoader.ActiveBird : null;
        if (bird == null || string.IsNullOrEmpty(bird.perkSummary))
            return;

        string label = !string.IsNullOrEmpty(bird.shortName)
            ? $"{bird.shortName.ToUpperInvariant()} · {bird.perkSummary.ToUpperInvariant()}"
            : bird.perkSummary.ToUpperInvariant();
        ShowCallout(label, bird.accentColor);
    }

    private void SubscribeToEvents()
    {
        if (!subscribedToMissions && MissionManager.Instance != null)
        {
            MissionManager.Instance.OnMissionCompleted += ShowMissionToast;
            subscribedToMissions = true;
        }

        if (isSubscribed || ObstacleManager.Instance == null) return;

        ObstacleManager.Instance.OnScoreChanged += UpdateScore;
        ObstacleManager.Instance.OnObstacleInteraction += OnObstacleInteraction;
        ObstacleManager.Instance.OnPerfectPass += OnPerfectPass;
        ObstacleManager.Instance.OnStormChargeChanged += UpdateStormMeter;
        ObstacleManager.Instance.OnStormSurgeChanged += HandleStormSurgeChanged;
        ObstacleManager.Instance.OnShieldChanged += UpdateShieldBadge;
        ObstacleManager.Instance.OnLivesChanged += HandleLivesChanged;
        ObstacleManager.Instance.OnCoinsChanged += HandleCoinsChanged;
        ObstacleManager.Instance.OnSpecialCallout += ShowCallout;
        isSubscribed = true;
    }

    private void OnEnable()
    {
        SubscribeToEvents();
    }

    private void OnDisable()
    {
        if (subscribedToMissions && MissionManager.Instance != null)
        {
            MissionManager.Instance.OnMissionCompleted -= ShowMissionToast;
            subscribedToMissions = false;
        }

        if (isSubscribed && ObstacleManager.Instance != null)
        {
            ObstacleManager.Instance.OnScoreChanged -= UpdateScore;
            ObstacleManager.Instance.OnObstacleInteraction -= OnObstacleInteraction;
            ObstacleManager.Instance.OnPerfectPass -= OnPerfectPass;
            ObstacleManager.Instance.OnStormChargeChanged -= UpdateStormMeter;
            ObstacleManager.Instance.OnStormSurgeChanged -= HandleStormSurgeChanged;
            ObstacleManager.Instance.OnShieldChanged -= UpdateShieldBadge;
            ObstacleManager.Instance.OnLivesChanged -= HandleLivesChanged;
            ObstacleManager.Instance.OnCoinsChanged -= HandleCoinsChanged;
            ObstacleManager.Instance.OnSpecialCallout -= ShowCallout;
            isSubscribed = false;
        }
    }

    private void OnDestroy()
    {
        popupSequence?.Kill();
        missionToastSequence?.Kill();
        if (scoreText != null) DOTween.Kill(scoreText.transform);
        if (comboPanel != null) DOTween.Kill(comboPanel.transform);
        if (damageFlashOverlay != null) DOTween.Kill(damageFlashOverlay);
        if (surgeGlowOverlay != null) DOTween.Kill(surgeGlowOverlay);
        if (shieldBadge != null) DOTween.Kill(shieldBadge.transform);
        if (feedbackPopupText != null)
        {
            DOTween.Kill(feedbackPopupText);
            DOTween.Kill(feedbackPopupText.rectTransform);
        }
        if (lifeIcons != null)
        {
            for (int i = 0; i < lifeIcons.Length; i++)
            {
                if (lifeIcons[i] != null) DOTween.Kill(lifeIcons[i].transform);
            }
        }
    }

    private void Update()
    {
        if (!isSubscribed)
            SubscribeToEvents();

        if (comboPanel != null && comboPanel.activeSelf)
        {
            comboHideTimer -= Time.deltaTime;
            if (comboHideTimer <= 0f)
                comboPanel.SetActive(false);
        }

        if (showStats && statsText != null)
            UpdateStatsDisplay();
    }

    private void UpdateScore(int newScore)
    {
        if (scoreText != null)
        {
            stringBuilder.Clear();
            stringBuilder.Append(scorePrefix);
            stringBuilder.Append(newScore);
            scoreText.text = stringBuilder.ToString();

            if (animateScoreChange && newScore > 0)
            {
                DOTween.Kill(scoreText.transform);
                scoreText.transform.localScale = originalScoreScale;
                scoreText.transform.DOPunchScale(originalScoreScale * (scorePunchScale - 1f), punchDuration, 6, 0.5f)
                    .SetLink(gameObject);
            }
        }
    }

    private void OnObstacleInteraction(ObstacleBase obstacle, bool success)
    {
        UpdateCoinsDisplay();

        if (success)
        {
            UpdateComboDisplay();
            if (ObstacleManager.Instance != null)
            {
                int streak = ObstacleManager.Instance.ConsecutiveSuccesses;
                if (streak >= 3 && streak % 3 == 0)
                {
                    ShowCallout($"x{streak} STREAK!", streakCalloutColor);
                }
            }
        }
        else
        {
            UpdateComboDisplay();
            UpdateLivesDisplay(animateLoss: true);
            if (ObstacleManager.Instance != null && ObstacleManager.Instance.RemainingLives < lastRemainingLives)
            {
                ShowCallout("BORDER HIT!", failCalloutColor);
                PulseDamageVignette();
            }
        }
    }

    private void OnPerfectPass(ObstacleBase obstacle, int earnedPoints)
    {
        ShowCallout($"PERFECT! +{earnedPoints}", perfectCalloutColor);
    }

    private void UpdateComboDisplay()
    {
        if (ObstacleManager.Instance == null || comboText == null) return;

        float comboMultiplier = ObstacleManager.Instance.GetComboMultiplier();
        if (comboMultiplier > 1f)
        {
            comboText.text = comboPrefix + comboMultiplier.ToString("F1");

            if (comboPanel != null)
            {
                comboPanel.SetActive(true);
                comboHideTimer = comboDisplayDuration;
                DOTween.Kill(comboPanel.transform);
                comboPanel.transform.localScale = Vector3.one;
                comboPanel.transform.DOPunchScale(new Vector3(0.18f, 0.18f, 0f), 0.24f, 6, 0.5f)
                    .SetLink(gameObject);
            }
        }
        else if (comboPanel != null)
        {
            comboPanel.SetActive(false);
        }
    }

    private void HandleLivesChanged(int remaining, int max)
    {
        UpdateLivesDisplay(animateLoss: remaining < lastRemainingLives);
    }

    private void HandleCoinsChanged(int sessionCoins)
    {
        if (coinsText != null)
            coinsText.text = sessionCoins.ToString("N0");
    }

    private void UpdateShieldBadge(bool hasShield)
    {
        if (shieldBadge == null) return;
        shieldBadge.SetActive(hasShield);
        if (hasShield)
        {
            DOTween.Kill(shieldBadge.transform);
            shieldBadge.transform.localScale = Vector3.one;
            shieldBadge.transform.DOPunchScale(Vector3.one * 0.16f, 0.28f, 6, 0.5f).SetLink(gameObject);
        }
    }

    private void UpdateStormMeter(float charge, bool isSurgeActive)
    {
        if (stormMeterContainer != null && !stormMeterContainer.activeSelf)
            stormMeterContainer.SetActive(true);

        if (stormMeterBar != null)
        {
            stormMeterBar.SetValue(Mathf.Clamp01(charge), false);
            stormMeterBar.SetFillColor(isSurgeActive
                ? new Color(1f, 0.78f, 0.16f, 1f)
                : new Color(0.22f, 0.88f, 1f, 1f));
        }
        else if (stormMeterFill != null)
        {
            stormMeterFill.fillAmount = Mathf.Clamp01(charge);
            stormMeterFill.color = isSurgeActive
                ? new Color(1f, 0.78f, 0.16f, 1f)
                : new Color(0.22f, 0.88f, 1f, 1f);
        }

        if (stormMeterLabel != null)
        {
            stormMeterLabel.text = isSurgeActive ? "SURGE x2!" : "STORM";
        }
    }

    private void HandleStormSurgeChanged(bool isSurgeActive)
    {
        UpdateStormMeter(ObstacleManager.Instance != null ? ObstacleManager.Instance.StormCharge : (isSurgeActive ? 1f : 0f), isSurgeActive);

        if (surgeGlowOverlay != null)
        {
            DOTween.Kill(surgeGlowOverlay);
            if (isSurgeActive)
            {
                surgeGlowOverlay.alpha = 0.22f;
                surgeGlowOverlay.DOFade(0.45f, 0.45f)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetEase(Ease.InOutSine)
                    .SetLink(gameObject);
            }
            else
            {
                surgeGlowOverlay.DOFade(0f, 0.25f).SetLink(gameObject);
            }
        }
    }

    private void ShowMissionToast(MissionSlot slot)
    {
        if (missionToastPanel == null || slot == null) return;

        if (!missionToastPosCached)
        {
            missionToastRestPos = missionToastPanel.anchoredPosition;
            missionToastPosCached = true;
        }

        missionToastSequence?.Kill();
        missionToastPanel.gameObject.SetActive(true);

        if (missionToastText != null)
            missionToastText.text = $"MISSION CLEAR! {slot.title.ToUpperInvariant()}  +{slot.coinReward}";

        if (missionToastGroup != null)
            missionToastGroup.alpha = 0f;

        missionToastPanel.anchoredPosition = missionToastRestPos + new Vector2(0f, -60f);

        missionToastSequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        missionToastSequence.Append(missionToastPanel.DOAnchorPos(missionToastRestPos, 0.32f).SetEase(Ease.OutBack));
        if (missionToastGroup != null)
            missionToastSequence.Join(missionToastGroup.DOFade(1f, 0.25f));
        missionToastSequence.AppendInterval(2.1f);
        if (missionToastGroup != null)
            missionToastSequence.Append(missionToastGroup.DOFade(0f, 0.30f));
        missionToastSequence.Join(missionToastPanel.DOAnchorPos(missionToastRestPos + new Vector2(0f, -35f), 0.30f));
        missionToastSequence.OnComplete(() =>
        {
            if (missionToastPanel != null)
                missionToastPanel.gameObject.SetActive(false);
        });
    }

    private void PulseDamageVignette()
    {
        if (damageFlashOverlay == null) return;
        DOTween.Kill(damageFlashOverlay);
        damageFlashOverlay.alpha = 0.45f;
        damageFlashOverlay.DOFade(0f, 0.28f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
    }

    private void UpdateLivesDisplay(bool animateLoss)
    {
        if (lifeIcons == null || lifeIcons.Length == 0 || ObstacleManager.Instance == null) return;

        int remaining = ObstacleManager.Instance.RemainingLives;
        int maxAllowed = ObstacleManager.Instance.MaxFailures;
        for (int i = 0; i < lifeIcons.Length; i++)
        {
            Image heart = lifeIcons[i];
            if (heart == null) continue;

            bool withinCapacity = i < maxAllowed;
            if (heart.gameObject.activeSelf != withinCapacity)
                heart.gameObject.SetActive(withinCapacity);
            if (!withinCapacity) continue;

            bool isAlive = i < remaining;
            heart.color = isAlive ? lifeActiveColor : lifeLostColor;

            if (animateLoss && lastRemainingLives >= 0 && i == remaining && remaining < lastRemainingLives)
            {
                DOTween.Kill(heart.transform);
                heart.transform.localScale = Vector3.one;
                heart.transform.DOShakePosition(0.32f, new Vector3(10f, 6f, 0f), 14, 90f, false, true)
                    .SetUpdate(true)
                    .SetLink(gameObject);
                heart.transform.DOScale(Vector3.one * 0.8f, 0.25f)
                    .SetUpdate(true)
                    .SetLink(gameObject);
            }
            else if (isAlive)
            {
                heart.transform.localScale = Vector3.one;
            }
        }

        lastRemainingLives = remaining;
    }

    private void UpdateCoinsDisplay()
    {
        if (coinsText == null || ObstacleManager.Instance == null) return;
        coinsText.text = ObstacleManager.Instance.SessionCoinsEarned.ToString("N0");
    }

    private void ShowCallout(string message, Color color)
    {
        if (feedbackPopupText == null) return;

        if (!popupPosCached)
        {
            popupRestPos = feedbackPopupText.rectTransform.anchoredPosition;
            popupPosCached = true;
        }

        popupSequence?.Kill();
        feedbackPopupText.gameObject.SetActive(true);
        feedbackPopupText.text = message;
        feedbackPopupText.color = color;
        feedbackPopupText.alpha = 0f;

        RectTransform rt = feedbackPopupText.rectTransform;
        rt.anchoredPosition = popupRestPos + new Vector2(0f, -24f);
        rt.localScale = Vector3.one * 0.72f;

        popupSequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        popupSequence.Append(feedbackPopupText.DOFade(1f, 0.14f));
        popupSequence.Join(rt.DOScale(Vector3.one * 1.12f, 0.18f).SetEase(Ease.OutBack));
        popupSequence.Join(rt.DOAnchorPos(popupRestPos + new Vector2(0f, 18f), 0.75f).SetEase(Ease.OutCubic));
        popupSequence.AppendInterval(0.25f);
        popupSequence.Append(feedbackPopupText.DOFade(0f, 0.25f));
        popupSequence.OnComplete(() =>
        {
            if (feedbackPopupText != null)
                feedbackPopupText.gameObject.SetActive(false);
        });
    }

    private void UpdateStatsDisplay()
    {
        if (ObstacleManager.Instance == null || statsText == null) return;

        var stats = ObstacleManager.Instance.GetStats();
        if (stats.total == lastTotal && stats.success == lastSuccess && stats.failed == lastFailed)
            return;

        lastTotal = stats.total;
        lastSuccess = stats.success;
        lastFailed = stats.failed;

        stringBuilder.Clear();
        stringBuilder.Append("Total: ");
        stringBuilder.Append(stats.total);
        stringBuilder.Append(" | Success: ");
        stringBuilder.Append(stats.success);
        stringBuilder.Append(" | Failed: ");
        stringBuilder.Append(stats.failed);

        statsText.text = stringBuilder.ToString();
    }

    public void ResetHUD()
    {
        UpdateScore(0);
        UpdateComboDisplay();
        UpdateLivesDisplay(animateLoss: false);
        UpdateCoinsDisplay();

        if (comboPanel != null)
            comboPanel.SetActive(false);

        DOVirtual.DelayedCall(0.35f, ShowStartingBirdPerk).SetLink(gameObject);
    }
}
