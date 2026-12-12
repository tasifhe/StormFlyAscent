using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using System.Collections.Generic;

/// <summary>
/// Manages bird customization (rosters, previews, stats, unlocking, and equipping)
/// </summary>
public class CustomizationManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject customizationPanel;
    [SerializeField] private Button backButton;
    [SerializeField] private Button prevBirdButton;
    [SerializeField] private Button nextBirdButton;

    [Header("Bird Preview & Stats")]
    [SerializeField] private Image birdPreviewImage;
    [SerializeField] private Image showcaseBorder;
    [SerializeField] private Transform birdPreview3D;
    [SerializeField] private TextMeshProUGUI selectedBirdName;
    [SerializeField] private TextMeshProUGUI selectedBirdTierText;
    [SerializeField] private TextMeshProUGUI selectedBirdDescription;
    [SerializeField] private TextMeshProUGUI unlockRequirementText;
    [SerializeField] private UIProgressBar speedProgressBar;
    [SerializeField] private UIProgressBar agilityProgressBar;
    [SerializeField] private UIProgressBar stabilityProgressBar;
    [SerializeField] private Image speedFillBar;
    [SerializeField] private Image agilityFillBar;
    [SerializeField] private Image stabilityFillBar;

    [Header("Skin Selection")]
    [SerializeField] private Transform skinScrollContent;
    [SerializeField] private GameObject skinButtonPrefab;
    [SerializeField] private Button selectButton;
    [SerializeField] private TextMeshProUGUI selectButtonText;
    [SerializeField] private Image selectButtonImage;
    [SerializeField] private Sprite btnYellowSprite;
    [SerializeField] private Sprite btnGreenSprite;
    [SerializeField] private Sprite btnGraySprite;

    [Header("Bird Roster")]
    [SerializeField] private BirdCatalog birdCatalog;
    [SerializeField] private List<BirdSkin> availableSkins = new List<BirdSkin>();

    [Header("Currency Display")]
    [SerializeField] private TextMeshProUGUI coinsText;

    private class SkinButtonEntry
    {
        public BirdSkin skin;
        public GameObject root;
        public Image previewImage;
        public GameObject selectedFrame;
        public GameObject lockIcon;
        public TextMeshProUGUI costText;
        public GameObject equippedIndicator;
    }

    private BirdSkin currentlySelectedSkin;
    private BirdSkin equippedSkin;
    private int currentIndex = 0;
    private readonly List<SkinButtonEntry> skinButtonEntries = new List<SkinButtonEntry>();
    private MainMenuManager mainMenuManager;

    private const string EQUIPPED_SKIN_KEY = "EquippedSkin";
    private const string COINS_KEY = "PlayerCoins";
    private const string HIGH_SCORE_KEY = "HighScore";

    public static int GetBestScore() => PlayerPrefs.GetInt(HIGH_SCORE_KEY, 0);

    // Before the Pigeon-first unlock chain, Storm Eagle was the free starter and never got an unlock key.
    public const string LegacyStarterSkinName = "Storm Eagle";
    private const string PROGRESSION_V2_MIGRATED_KEY = "ProgressionV2Migrated";

    /// <summary>
    /// True when a save from the old free-Storm-Eagle catalog should keep Storm Eagle unlocked.
    /// Old builds always saved EquippedSkin; a new install cannot equip Storm Eagle without unlocking it,
    /// and only old builds can leave a HighScore with no EquippedSkin.
    /// </summary>
    public static bool ShouldGrantLegacyStarter(bool alreadyMigrated, bool legacyStarterUnlocked, string equippedSkin, bool hasPlayedBefore)
    {
        if (alreadyMigrated || legacyStarterUnlocked)
            return false;
        if (equippedSkin == LegacyStarterSkinName)
            return true;
        return string.IsNullOrEmpty(equippedSkin) && hasPlayedBefore;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void MigrateLegacyProgression()
    {
        if (PlayerPrefs.GetInt(PROGRESSION_V2_MIGRATED_KEY, 0) == 1)
            return;

        if (ShouldGrantLegacyStarter(
                false,
                IsSkinUnlocked(LegacyStarterSkinName),
                GetEquippedSkinName(),
                PlayerPrefs.HasKey(HIGH_SCORE_KEY)))
        {
            PlayerPrefs.SetInt("Skin_" + LegacyStarterSkinName + "_Unlocked", 1);
        }

        PlayerPrefs.SetInt(PROGRESSION_V2_MIGRATED_KEY, 1);
        PlayerPrefs.Save();
    }

    public static bool IsSkinUnlocked(BirdSkin skin)
    {
        return skin != null && (skin.IsStarter || IsSkinUnlocked(skin.skinName));
    }

    private List<BirdSkin> ActiveSkins =>
        birdCatalog != null && birdCatalog.birds != null && birdCatalog.birds.Count > 0
            ? birdCatalog.birds
            : availableSkins;

    private void Awake()
    {
        mainMenuManager = FindFirstObjectByType<MainMenuManager>();

        if (backButton != null)
            backButton.onClick.AddListener(OnBackButtonClicked);

        if (selectButton != null)
            selectButton.onClick.AddListener(OnSelectButtonClicked);

        if (prevBirdButton != null)
            prevBirdButton.onClick.AddListener(SelectPreviousBird);

        if (nextBirdButton != null)
            nextBirdButton.onClick.AddListener(SelectNextBird);
    }

    private void OnEnable()
    {
        UpdateCurrencyDisplay();
        RefreshSkinButtonStates();
        UpdateSelectButton();
    }

    private void OnDestroy()
    {
        if (speedFillBar != null) DOTween.Kill(speedFillBar);
        if (agilityFillBar != null) DOTween.Kill(agilityFillBar);
        if (stabilityFillBar != null) DOTween.Kill(stabilityFillBar);
        if (birdPreviewImage != null) DOTween.Kill(birdPreviewImage.transform);
    }

    private void Start()
    {
        LoadCustomizationData();
        PopulateSkinList();
        UpdateCurrencyDisplay();

        if (equippedSkin != null)
        {
            SelectSkin(equippedSkin);
        }
        else if (ActiveSkins.Count > 0)
        {
            SelectSkin(ActiveSkins[0]);
        }
    }

    #region Initialization

    private void LoadCustomizationData()
    {
        string equippedSkinName = PlayerPrefs.GetString(EQUIPPED_SKIN_KEY, "");
        equippedSkin = null;

        foreach (var skin in ActiveSkins)
        {
            if (skin == null) continue;
            string unlockKey = "Skin_" + skin.skinName + "_Unlocked";

            if (skin.IsStarter)
            {
                skin.isUnlocked = true;
            }
            else
            {
                skin.isUnlocked = PlayerPrefs.GetInt(unlockKey, 0) == 1;
            }

            if (skin.skinName == equippedSkinName && skin.isUnlocked)
            {
                equippedSkin = skin;
            }
        }

        if (equippedSkin == null)
        {
            foreach (var skin in ActiveSkins)
            {
                if (skin != null && skin.isUnlocked)
                {
                    equippedSkin = skin;
                    PlayerPrefs.SetString(EQUIPPED_SKIN_KEY, skin.skinName);
                    PlayerPrefs.Save();
                    break;
                }
            }
        }
    }

    private void PopulateSkinList()
    {
        if (skinScrollContent == null || skinButtonPrefab == null)
            return;

        foreach (var entry in skinButtonEntries)
        {
            if (entry.root != null)
                Destroy(entry.root);
        }
        skinButtonEntries.Clear();

        foreach (var skin in ActiveSkins)
        {
            if (skin == null) continue;
            GameObject buttonObj = Instantiate(skinButtonPrefab, skinScrollContent);

            Button button = buttonObj.GetComponent<Button>();
            if (button != null)
            {
                BirdSkin capturedSkin = skin;
                button.onClick.AddListener(() =>
                {
                    if (UIAudioManager.Instance != null)
                        UIAudioManager.Instance.PlayButtonClick();
                    if (HapticFeedback.Instance != null)
                        HapticFeedback.Instance.VibrateLight();
                    SelectSkin(capturedSkin);
                });
            }

            Image previewImage = buttonObj.transform.Find("PreviewImage")?.GetComponent<Image>();
            if (previewImage != null && skin.previewImage != null)
            {
                previewImage.sprite = skin.previewImage;
            }

            TextMeshProUGUI nameText = buttonObj.transform.Find("NameText")?.GetComponent<TextMeshProUGUI>();
            if (nameText != null)
            {
                nameText.text = !string.IsNullOrEmpty(skin.shortName) ? skin.shortName : skin.skinName;
            }

            var entry = new SkinButtonEntry
            {
                skin = skin,
                root = buttonObj,
                previewImage = previewImage,
                selectedFrame = buttonObj.transform.Find("SelectedFrame")?.gameObject,
                lockIcon = buttonObj.transform.Find("LockIcon")?.gameObject,
                costText = buttonObj.transform.Find("CostText")?.GetComponent<TextMeshProUGUI>(),
                equippedIndicator = buttonObj.transform.Find("EquippedIndicator")?.gameObject
            };
            skinButtonEntries.Add(entry);
        }

        RefreshSkinButtonStates();
    }

    private void RefreshSkinButtonStates()
    {
        int bestScore = GetBestScore();
        int coins = GetPlayerCoins();

        foreach (var entry in skinButtonEntries)
        {
            if (entry.skin == null) continue;

            BirdUnlockStatus status = BirdCatalog.GetUnlockStatus(
                entry.skin,
                IsSkinUnlocked,
                bestScore,
                coins,
                out _);

            bool unlocked = status == BirdUnlockStatus.Unlocked;
            entry.skin.isUnlocked = unlocked;

            if (entry.selectedFrame != null)
            {
                entry.selectedFrame.SetActive(entry.skin == currentlySelectedSkin);
            }

            if (entry.lockIcon != null)
            {
                entry.lockIcon.SetActive(!unlocked);
            }

            if (entry.previewImage != null)
            {
                if (unlocked)
                    entry.previewImage.color = Color.white;
                else if (status == BirdUnlockStatus.NeedsPrerequisite)
                    entry.previewImage.color = new Color(0.55f, 0.60f, 0.68f, 0.85f);
                else
                    entry.previewImage.color = new Color(0.82f, 0.86f, 0.92f, 0.95f);
            }

            if (entry.costText != null)
            {
                if (unlocked)
                {
                    entry.costText.gameObject.SetActive(false);
                }
                else if (status == BirdUnlockStatus.NeedsPrerequisite)
                {
                    entry.costText.gameObject.SetActive(true);
                    entry.costText.text = $"TIER {entry.skin.unlockTier}";
                    entry.costText.color = new Color(0.70f, 0.78f, 0.90f, 1f);
                }
                else if (status == BirdUnlockStatus.NeedsScore)
                {
                    entry.costText.gameObject.SetActive(true);
                    entry.costText.text = $"{entry.skin.requiredBestScore:N0} PTS";
                    entry.costText.color = new Color(0.45f, 0.92f, 1f, 1f);
                }
                else
                {
                    entry.costText.gameObject.SetActive(true);
                    entry.costText.text = entry.skin.cost.ToString();
                    entry.costText.color = status == BirdUnlockStatus.Purchasable
                        ? new Color(0.32f, 1f, 0.56f, 1f)
                        : new Color(1f, 0.84f, 0.28f, 1f);
                }
            }

            if (entry.equippedIndicator != null)
            {
                entry.equippedIndicator.SetActive(unlocked && entry.skin == equippedSkin);
            }
        }
    }

    #endregion

    #region Skin Selection

    public void SelectPreviousBird()
    {
        if (ActiveSkins.Count == 0) return;
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayButtonClick();
        currentIndex = (currentIndex - 1 + ActiveSkins.Count) % ActiveSkins.Count;
        SelectSkin(ActiveSkins[currentIndex]);
    }

    public void SelectNextBird()
    {
        if (ActiveSkins.Count == 0) return;
        if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayButtonClick();
        currentIndex = (currentIndex + 1) % ActiveSkins.Count;
        SelectSkin(ActiveSkins[currentIndex]);
    }

    public void SelectSkin(BirdSkin skin)
    {
        if (skin == null) return;
        currentlySelectedSkin = skin;

        int foundIdx = ActiveSkins.IndexOf(skin);
        if (foundIdx >= 0) currentIndex = foundIdx;

        if (birdPreviewImage != null && skin.previewImage != null)
        {
            birdPreviewImage.sprite = skin.previewImage;
            DOTween.Kill(birdPreviewImage.transform);
            birdPreviewImage.transform.localScale = Vector3.one * 0.92f;
            birdPreviewImage.transform.DOScale(Vector3.one, 0.25f)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        if (showcaseBorder != null)
        {
            showcaseBorder.color = skin.accentColor;
        }

        if (selectedBirdName != null)
        {
            selectedBirdName.text = skin.skinName.ToUpperInvariant();
        }

        if (selectedBirdTierText != null)
        {
            string familyLabel = BirdCatalog.GetFamilyDisplayName(skin.family);
            selectedBirdTierText.text = skin.unlockTier == 0
                ? "STARTER BIRD"
                : $"TIER {skin.unlockTier} · {familyLabel}";
            selectedBirdTierText.color = skin.accentColor;
        }

        if (selectedBirdDescription != null)
        {
            if (!string.IsNullOrEmpty(skin.perkSummary))
                selectedBirdDescription.text = $"{skin.description}\n<color=#FFD84D>PERK: {skin.perkSummary}</color>";
            else
                selectedBirdDescription.text = skin.description;
        }

        if (unlockRequirementText != null)
        {
            BirdUnlockStatus status = BirdCatalog.GetUnlockStatus(
                skin, IsSkinUnlocked, GetBestScore(), GetPlayerCoins(), out _);

            if (status == BirdUnlockStatus.Unlocked)
            {
                unlockRequirementText.gameObject.SetActive(false);
            }
            else
            {
                unlockRequirementText.gameObject.SetActive(true);
                if (status == BirdUnlockStatus.NeedsPrerequisite)
                {
                    unlockRequirementText.text = $"LOCKED · UNLOCK {skin.requiresSkinName.ToUpperInvariant()} FIRST ({skin.cost:N0} COINS)";
                    unlockRequirementText.color = new Color(0.72f, 0.80f, 0.94f, 1f);
                }
                else if (status == BirdUnlockStatus.NeedsScore)
                {
                    unlockRequirementText.text = $"BEST SCORE {GetBestScore():N0}/{skin.requiredBestScore:N0} · {skin.cost:N0} COINS";
                    unlockRequirementText.color = new Color(0.45f, 0.92f, 1f, 1f);
                }
                else if (status == BirdUnlockStatus.NeedsCoins)
                {
                    unlockRequirementText.text = $"COST: {skin.cost:N0} COINS (HAVE {GetPlayerCoins():N0})";
                    unlockRequirementText.color = new Color(1f, 0.84f, 0.30f, 1f);
                }
                else
                {
                    unlockRequirementText.text = $"READY TO UNLOCK FOR {skin.cost:N0} COINS!";
                    unlockRequirementText.color = new Color(0.32f, 1f, 0.56f, 1f);
                }
            }
        }

        if (speedProgressBar != null) speedProgressBar.SetValue(skin.speedStat, true);
        else AnimateStatBar(speedFillBar, skin.speedStat);

        if (agilityProgressBar != null) agilityProgressBar.SetValue(skin.agilityStat, true);
        else AnimateStatBar(agilityFillBar, skin.agilityStat);

        if (stabilityProgressBar != null) stabilityProgressBar.SetValue(skin.stabilityStat, true);
        else AnimateStatBar(stabilityFillBar, skin.stabilityStat);

        RefreshSkinButtonStates();
        UpdateSelectButton();
    }

    private void AnimateStatBar(Image fillBar, float targetValue)
    {
        if (fillBar == null) return;
        DOTween.Kill(fillBar);
        fillBar.DOFillAmount(Mathf.Clamp01(targetValue), 0.28f)
            .SetEase(Ease.OutCubic)
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    private void UpdateSelectButton()
    {
        if (selectButton == null || currentlySelectedSkin == null)
            return;

        BirdUnlockStatus status = BirdCatalog.GetUnlockStatus(
            currentlySelectedSkin,
            IsSkinUnlocked,
            GetBestScore(),
            GetPlayerCoins(),
            out string reason);

        if (status != BirdUnlockStatus.Unlocked)
        {
            selectButton.interactable = true; // Allow click for purchase or audio/shake feedback
            if (selectButtonText != null)
                selectButtonText.text = reason;

            if (selectButtonImage != null)
            {
                Sprite target = status == BirdUnlockStatus.Purchasable ? btnGreenSprite : btnGraySprite;
                if (target != null) selectButtonImage.sprite = target;
            }
        }
        else if (currentlySelectedSkin == equippedSkin)
        {
            selectButton.interactable = false;
            if (selectButtonText != null)
                selectButtonText.text = "EQUIPPED";

            if (selectButtonImage != null && btnGraySprite != null)
                selectButtonImage.sprite = btnGraySprite;
        }
        else
        {
            selectButton.interactable = true;
            if (selectButtonText != null)
                selectButtonText.text = "EQUIP BIRD";

            if (selectButtonImage != null && btnYellowSprite != null)
                selectButtonImage.sprite = btnYellowSprite;
        }
    }

    #endregion

    #region Button Callbacks

    private void OnSelectButtonClicked()
    {
        if (currentlySelectedSkin == null)
            return;

        if (!currentlySelectedSkin.isUnlocked)
        {
            if (TryUnlockSkin(currentlySelectedSkin))
            {
                if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlaySuccess();
                if (HapticFeedback.Instance != null) HapticFeedback.Instance.VibrateMedium();
                EquipSkin(currentlySelectedSkin);
            }
            else
            {
                if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayError();
                if (HapticFeedback.Instance != null) HapticFeedback.Instance.VibrateLight();
                DOTween.Kill(selectButton.transform);
                selectButton.transform.localScale = Vector3.one;
                selectButton.transform.DOPunchPosition(new Vector3(14f, 0f, 0f), 0.25f, 12, 0.5f)
                    .SetUpdate(true)
                    .SetLink(gameObject);
            }
        }
        else
        {
            if (UIAudioManager.Instance != null) UIAudioManager.Instance.PlayButtonClick();
            if (HapticFeedback.Instance != null) HapticFeedback.Instance.VibrateLight();
            EquipSkin(currentlySelectedSkin);
        }
    }

    private void OnBackButtonClicked()
    {
        if (mainMenuManager != null)
        {
            mainMenuManager.ReturnToMainMenu();
        }
    }

    #endregion

    #region Skin Management

    private bool TryUnlockSkin(BirdSkin skin)
    {
        int coins = GetPlayerCoins();
        BirdUnlockStatus status = BirdCatalog.GetUnlockStatus(
            skin,
            IsSkinUnlocked,
            GetBestScore(),
            coins,
            out _);

        if (status == BirdUnlockStatus.Purchasable)
        {
            SetPlayerCoins(coins - skin.cost);

            skin.isUnlocked = true;
            string unlockKey = "Skin_" + skin.skinName + "_Unlocked";
            PlayerPrefs.SetInt(unlockKey, 1);
            PlayerPrefs.Save();

            UpdateCurrencyDisplay();
            SelectSkin(skin);
            return true;
        }

        return false;
    }

    private void EquipSkin(BirdSkin skin)
    {
        if (skin == null || !skin.isUnlocked)
            return;

        equippedSkin = skin;
        PlayerPrefs.SetString(EQUIPPED_SKIN_KEY, skin.skinName);
        PlayerPrefs.Save();

        RefreshSkinButtonStates();
        UpdateSelectButton();
    }

    public static string GetEquippedSkinName()
    {
        return PlayerPrefs.GetString(EQUIPPED_SKIN_KEY, "");
    }

    public static bool IsSkinUnlocked(string skinName)
    {
        if (string.IsNullOrEmpty(skinName))
            return false;
        return PlayerPrefs.GetInt("Skin_" + skinName + "_Unlocked", 0) == 1;
    }

    #endregion

    #region Currency Management

    private int GetPlayerCoins()
    {
        return PlayerPrefs.GetInt(COINS_KEY, 0);
    }

    private void SetPlayerCoins(int amount)
    {
        PlayerPrefs.SetInt(COINS_KEY, amount);
        PlayerPrefs.Save();
    }

    private void UpdateCurrencyDisplay()
    {
        if (coinsText != null)
        {
            coinsText.text = GetPlayerCoins().ToString("N0");
        }
    }

    public static int GetTotalCoins()
    {
        return PlayerPrefs.GetInt(COINS_KEY, 0);
    }

    public static void AddCoins(int amount)
    {
        int current = PlayerPrefs.GetInt(COINS_KEY, 0);
        PlayerPrefs.SetInt(COINS_KEY, current + amount);
        PlayerPrefs.Save();
    }

    #endregion

    #region Debug Methods

    public void AddTestCoins(int amount)
    {
        AddCoins(amount);
        UpdateCurrencyDisplay();
        UpdateSelectButton();
    }

    public void UnlockAllSkinsForTesting()
    {
        foreach (var skin in ActiveSkins)
        {
            if (skin == null) continue;
            skin.isUnlocked = true;
            string unlockKey = "Skin_" + skin.skinName + "_Unlocked";
            PlayerPrefs.SetInt(unlockKey, 1);
        }
        PlayerPrefs.Save();
        RefreshSkinButtonStates();
        UpdateSelectButton();
    }

    #endregion
}
