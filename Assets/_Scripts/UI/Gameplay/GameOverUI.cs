using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using System.Collections;

/// <summary>
/// Overhauled Game Over modal with animated score count-up, summary stat tiles, NEW BEST badge,
/// sound/haptic feedback, and linked DOTween sequences for zero missing-target warnings.
/// </summary>
public class GameOverUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform panelRectTransform;
    [SerializeField] private TextMeshProUGUI gameOverText;
    [SerializeField] private TextMeshProUGUI finalScoreText;
    [SerializeField] private TextMeshProUGUI highScoreText;
    [SerializeField] private TextMeshProUGUI ringsClearedText;
    [SerializeField] private TextMeshProUGUI coinsEarnedText;
    [SerializeField] private GameObject newBestBadge;

    [Header("Next Bird Progress")]
    [SerializeField] private BirdCatalog birdCatalog;
    [SerializeField] private GameObject nextBirdContainer;
    [SerializeField] private Image nextBirdPortrait;
    [SerializeField] private UIProgressBar nextBirdProgressBar;
    [SerializeField] private Image nextBirdProgressFill;
    [SerializeField] private TextMeshProUGUI nextBirdStatusText;

    [Header("Missions Summary")]
    [SerializeField] private GameObject missionsContainer;
    [SerializeField] private TextMeshProUGUI missionsSummaryText;

    [Header("Buttons")]
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;

    [Header("Configuration")]
    [SerializeField] private float entryDelay = 0.45f;
    [SerializeField] private float animationDuration = 0.5f;
    [SerializeField] private Ease entryEase = Ease.OutBack;
    [SerializeField] private string mainMenuSceneName = "Main Menu";

    [Header("Audio")]
    [SerializeField] private AudioClip gameOverSound;
    [SerializeField] private AudioClip scoreTickSound;
    [SerializeField] private AudioClip buttonClickSound;

    private AudioSource audioSource;
    private Sequence activeSequence;
    private int targetScore = 0;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        if (gameOverPanel == null) gameOverPanel = gameObject;
        if (canvasGroup == null) canvasGroup = gameOverPanel.GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameOverPanel.AddComponent<CanvasGroup>();
        if (panelRectTransform == null) panelRectTransform = gameOverPanel.GetComponent<RectTransform>();

        if (gameOverPanel != null)
        {
            if (gameOverPanel != gameObject)
                gameOverPanel.SetActive(false);
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
    }

    private void Start()
    {
        if (restartButton != null) restartButton.onClick.AddListener(() => OnButtonClick(restartButton, OnRestart));
        if (mainMenuButton != null) mainMenuButton.onClick.AddListener(() => OnButtonClick(mainMenuButton, OnMainMenu));

        if (ObstacleManager.Instance != null)
            ObstacleManager.Instance.OnGameOver += ShowGameOver;
    }

    private void OnDestroy()
    {
        if (ObstacleManager.Instance != null)
            ObstacleManager.Instance.OnGameOver -= ShowGameOver;

        activeSequence?.Kill();
        DOTween.Kill(this);
        if (panelRectTransform != null) DOTween.Kill(panelRectTransform);
        if (canvasGroup != null) DOTween.Kill(canvasGroup);
        if (highScoreText != null) DOTween.Kill(highScoreText.transform);
        if (newBestBadge != null) DOTween.Kill(newBestBadge.transform);
        if (nextBirdProgressFill != null) DOTween.Kill(nextBirdProgressFill);
        if (restartButton != null) DOTween.Kill(restartButton.transform);
        if (mainMenuButton != null) DOTween.Kill(mainMenuButton.transform);
    }

    public void ShowGameOver()
    {
        if (!gameObject.activeInHierarchy)
            gameObject.SetActive(true);
        StartCoroutine(ShowSequence());
    }

    private IEnumerator ShowSequence()
    {
        yield return new WaitForSecondsRealtime(entryDelay);

        gameOverPanel.SetActive(true);
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;

        if (gameOverSound != null)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX(gameOverSound);
            else if (audioSource != null)
                audioSource.PlayOneShot(gameOverSound);
        }

        if (HapticFeedback.Instance != null)
            HapticFeedback.Instance.VibrateHeavy();

        canvasGroup.alpha = 0f;
        panelRectTransform.localScale = Vector3.one * 0.72f;

        activeSequence?.Kill();
        activeSequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        activeSequence.Join(canvasGroup.DOFade(1f, animationDuration * 0.75f).SetEase(Ease.OutQuad).SetLink(gameObject));
        activeSequence.Join(panelRectTransform.DOScale(1f, animationDuration).SetEase(entryEase).SetLink(gameObject));

        if (ObstacleManager.Instance != null)
        {
            var stats = ObstacleManager.Instance.GetStats();
            targetScore = stats.score;

            int highScore = PlayerPrefs.GetInt("HighScore", 0);
            bool isNewBest = targetScore > highScore && targetScore > 0;
            if (isNewBest)
            {
                highScore = targetScore;
                PlayerPrefs.SetInt("HighScore", highScore);
                PlayerPrefs.Save();
            }

            if (newBestBadge != null)
            {
                newBestBadge.SetActive(isNewBest);
                if (isNewBest)
                {
                    newBestBadge.transform.localScale = Vector3.one;
                    activeSequence.AppendCallback(() =>
                    {
                        if (newBestBadge != null)
                        {
                            newBestBadge.transform.DOScale(1.1f, 0.55f)
                                .SetLoops(-1, LoopType.Yoyo)
                                .SetEase(Ease.InOutSine)
                                .SetUpdate(true)
                                .SetLink(gameObject);
                        }
                    });
                }
            }

            if (highScoreText != null)
                highScoreText.text = highScore.ToString("N0");

            if (ringsClearedText != null)
                ringsClearedText.text = $"{stats.success}/{stats.total}";

            if (coinsEarnedText != null)
                coinsEarnedText.text = $"+{ObstacleManager.Instance.SessionCoinsEarned:N0}";

            if (finalScoreText != null)
            {
                finalScoreText.text = "0";
                activeSequence.Append(
                    DOTween.To(() => 0, x =>
                    {
                        if (finalScoreText != null)
                            finalScoreText.text = x.ToString("N0");
                    }, targetScore, 0.85f)
                    .SetEase(Ease.OutExpo)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                );
            }

            if (gameOverText != null)
                gameOverText.text = isNewBest ? "NEW RECORD!" : "FLIGHT OVER";
        }

        UpdateNextBirdProgress();
        UpdateMissionsSummary();

        if (restartButton != null)
        {
            restartButton.transform.localScale = Vector3.zero;
            activeSequence.Append(restartButton.transform.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(gameObject));
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.transform.localScale = Vector3.zero;
            activeSequence.Join(mainMenuButton.transform.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetDelay(0.08f).SetUpdate(true).SetLink(gameObject));
        }
    }

    private void UpdateNextBirdProgress()
    {
        if (nextBirdContainer == null)
            return;

        BirdSkin nextBird = birdCatalog != null ? birdCatalog.GetNextLockedBird() : null;
        if (nextBird == null)
        {
            nextBirdContainer.SetActive(false);
            return;
        }

        nextBirdContainer.SetActive(true);
        if (nextBirdPortrait != null && nextBird.previewImage != null)
            nextBirdPortrait.sprite = nextBird.previewImage;

        int currentCoins = CustomizationManager.GetTotalCoins();
        int bestScore = CustomizationManager.GetBestScore();
        BirdUnlockStatus status = BirdCatalog.GetUnlockStatus(
            nextBird,
            CustomizationManager.IsSkinUnlocked,
            bestScore,
            currentCoins,
            out _);

        string birdName = (!string.IsNullOrEmpty(nextBird.shortName) ? nextBird.shortName : nextBird.skinName).ToUpperInvariant();
        float progress;

        if (nextBirdStatusText != null)
        {
            if (status == BirdUnlockStatus.Purchasable)
            {
                progress = 1f;
                nextBirdStatusText.text = $"READY TO UNLOCK {birdName}!";
                nextBirdStatusText.color = new Color(0.27f, 1f, 0.54f, 1f);
            }
            else if (status == BirdUnlockStatus.NeedsScore)
            {
                progress = nextBird.requiredBestScore > 0 ? Mathf.Clamp01((float)bestScore / nextBird.requiredBestScore) : 1f;
                nextBirdStatusText.text = $"REACH SCORE {nextBird.requiredBestScore:N0} FOR {birdName}";
                nextBirdStatusText.color = new Color(0.45f, 0.92f, 1f, 1f);
            }
            else if (status == BirdUnlockStatus.NeedsPrerequisite)
            {
                progress = 0f;
                string prereq = string.IsNullOrEmpty(nextBird.requiresSkinName) ? "PREVIOUS BIRD" : nextBird.requiresSkinName.ToUpperInvariant();
                nextBirdStatusText.text = $"UNLOCK {prereq} TO REACH {birdName}";
                nextBirdStatusText.color = new Color(0.76f, 0.84f, 0.96f, 1f);
            }
            else
            {
                progress = nextBird.cost > 0 ? Mathf.Clamp01((float)currentCoins / nextBird.cost) : 1f;
                int remaining = Mathf.Max(0, nextBird.cost - currentCoins);
                nextBirdStatusText.text = $"{remaining} MORE COINS FOR {birdName}!";
                nextBirdStatusText.color = new Color(1f, 0.847f, 0.302f, 1f);
            }
        }
        else
        {
            progress = nextBird.cost > 0 ? Mathf.Clamp01((float)currentCoins / nextBird.cost) : 1f;
        }

        if (nextBirdProgressBar != null)
        {
            nextBirdProgressBar.SetValue(0f, false);
            nextBirdProgressBar.SetValue(progress, true, 0.65f);
        }
        else if (nextBirdProgressFill != null)
        {
            nextBirdProgressFill.fillAmount = 0f;
            activeSequence.Join(
                nextBirdProgressFill.DOFillAmount(progress, 0.65f)
                    .SetEase(Ease.OutCubic)
                    .SetUpdate(true)
                    .SetLink(gameObject)
            );
        }
    }

    private void UpdateMissionsSummary()
    {
        if (missionsContainer == null)
            return;

        if (MissionManager.Instance == null)
        {
            missionsContainer.SetActive(false);
            return;
        }

        missionsContainer.SetActive(true);
        if (missionsSummaryText != null)
            missionsSummaryText.text = MissionManager.Instance.BuildSummaryRichText();
    }

    private void OnButtonClick(Button btn, System.Action action)
    {
        if (buttonClickSound != null)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX(buttonClickSound);
            else if (audioSource != null)
                audioSource.PlayOneShot(buttonClickSound);
        }
        else if (UIAudioManager.Instance != null)
        {
            UIAudioManager.Instance.PlayButtonClick();
        }

        if (HapticFeedback.Instance != null)
            HapticFeedback.Instance.VibrateLight();

        DOTween.Kill(btn.transform);
        btn.transform.localScale = Vector3.one;
        btn.transform.DOPunchScale(new Vector3(0.1f, 0.1f, 0.1f), 0.18f, 8, 0.5f)
            .SetUpdate(true)
            .SetLink(gameObject)
            .OnComplete(() => action?.Invoke());
    }

    private void OnRestart()
    {
        if (ObstacleManager.Instance != null)
            ObstacleManager.Instance.RestartGame();
    }

    private void OnMainMenu()
    {
        if (ObstacleManager.Instance != null)
            ObstacleManager.Instance.LoadMainMenu(mainMenuSceneName);
    }
}
