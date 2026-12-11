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
    [SerializeField] private TextMeshProUGUI selectedBirdDescription;
    [SerializeField] private Image speedFillBar;
    [SerializeField] private Image agilityFillBar;
    [SerializeField] private Image stabilityFillBar;

    [Header("Skin Selection")]
    [SerializeField] private Transform skinScrollContent;
    [SerializeField] private GameObject skinButtonPrefab;
    [SerializeField] private Button selectButton;
    [SerializeField] private TextMeshProUGUI selectButtonText;

    [Header("Bird Roster")]
    [SerializeField] private BirdCatalog birdCatalog;
    [SerializeField] private List<BirdSkin> availableSkins = new List<BirdSkin>();

    [Header("Currency Display")]
    [SerializeField] private TextMeshProUGUI coinsText;

    private class SkinButtonEntry
    {
        public BirdSkin skin;
        public GameObject root;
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

            if (skin.cost == 0)
            {
                skin.isUnlocked = true;
            }
            else
            {
                skin.isUnlocked = PlayerPrefs.GetInt(unlockKey, 0) == 1;
            }

            if (skin.skinName == equippedSkinName)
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
        foreach (var entry in skinButtonEntries)
        {
            if (entry.skin == null) continue;

            if (entry.selectedFrame != null)
            {
                entry.selectedFrame.SetActive(entry.skin == currentlySelectedSkin);
            }

            if (entry.lockIcon != null)
            {
                entry.lockIcon.SetActive(!entry.skin.isUnlocked);
            }

            if (entry.costText != null)
            {
                if (entry.skin.isUnlocked)
                {
                    entry.costText.gameObject.SetActive(false);
                }
                else
                {
                    entry.costText.gameObject.SetActive(true);
                    entry.costText.text = entry.skin.cost.ToString();
                }
            }

            if (entry.equippedIndicator != null)
            {
                entry.equippedIndicator.SetActive(entry.skin == equippedSkin);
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

        if (selectedBirdDescription != null)
        {
            if (!string.IsNullOrEmpty(skin.perkSummary))
                selectedBirdDescription.text = $"{skin.description}\n<color=#FFD84D>PERK: {skin.perkSummary}</color>";
            else
                selectedBirdDescription.text = skin.description;
        }

        AnimateStatBar(speedFillBar, skin.speedStat);
        AnimateStatBar(agilityFillBar, skin.agilityStat);
        AnimateStatBar(stabilityFillBar, skin.stabilityStat);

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

        if (!currentlySelectedSkin.isUnlocked)
        {
            int coins = GetPlayerCoins();
            if (coins >= currentlySelectedSkin.cost)
            {
                selectButton.interactable = true;
                if (selectButtonText != null)
                    selectButtonText.text = $"UNLOCK ({currentlySelectedSkin.cost} COINS)";
            }
            else
            {
                selectButton.interactable = true; // Allow click for error feedback sound
                if (selectButtonText != null)
                    selectButtonText.text = $"NEED {currentlySelectedSkin.cost} COINS";
            }
        }
        else if (currentlySelectedSkin == equippedSkin)
        {
            selectButton.interactable = false;
            if (selectButtonText != null)
                selectButtonText.text = "EQUIPPED";
        }
        else
        {
            selectButton.interactable = true;
            if (selectButtonText != null)
                selectButtonText.text = "EQUIP BIRD";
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

        if (coins >= skin.cost)
        {
            SetPlayerCoins(coins - skin.cost);

            skin.isUnlocked = true;
            string unlockKey = "Skin_" + skin.skinName + "_Unlocked";
            PlayerPrefs.SetInt(unlockKey, 1);
            PlayerPrefs.Save();

            UpdateCurrencyDisplay();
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
