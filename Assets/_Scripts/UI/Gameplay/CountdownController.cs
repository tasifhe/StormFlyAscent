using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using System.Collections;

/// <summary>
/// Controls the countdown UI panel that shows "3, 2, 1, GO!" before gameplay starts
/// </summary>
public class CountdownController : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject countdownPanel;
    [SerializeField] private TextMeshProUGUI countdownText;

    [Header("Settings")]
    [SerializeField] private float countdownDuration = 0.85f;
    [Tooltip("Text to show after countdown completes")]
    [SerializeField] private string goText = "GO!";
    [SerializeField] private float goTextDuration = 0.45f;
    [SerializeField] private Color numberColor = Color.white;
    [SerializeField] private Color goColor = new Color(1f, 0.847f, 0.302f, 1f);

    [Header("Audio (Optional)")]
    [SerializeField] private AudioClip countdownBeep;
    [SerializeField] private AudioClip goBeep;

    public System.Action OnCountdownComplete;

    private void Awake()
    {
        if (countdownPanel != null)
            countdownPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (countdownText != null)
            DOTween.Kill(countdownText.transform);
    }

    public void StartCountdown()
    {
        if (countdownPanel == null || countdownText == null)
        {
            Debug.LogError("[CountdownController] Missing countdownPanel or countdownText!");
            return;
        }

        StartCoroutine(CountdownRoutine());
    }

    private void PunchCountdownText(string label, Color color, float startScale = 1.55f)
    {
        if (countdownText == null) return;
        countdownText.text = label;
        countdownText.color = color;

        Transform t = countdownText.transform;
        DOTween.Kill(t);
        t.localScale = Vector3.one * startScale;
        t.DOScale(Vector3.one, 0.35f)
            .SetEase(Ease.OutBack)
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    private IEnumerator CountdownRoutine()
    {
        if (countdownPanel != null)
            countdownPanel.SetActive(true);

        for (int i = 3; i > 0; i--)
        {
            PunchCountdownText(i.ToString(), numberColor, 1.55f);

            if (countdownBeep != null && AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX(countdownBeep);

            if (HapticFeedback.Instance != null)
                HapticFeedback.Instance.VibrateLight();

            float elapsed = 0f;
            while (elapsed < countdownDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        PunchCountdownText(goText, goColor, 1.7f);

        if (goBeep != null && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(goBeep);

        if (HapticFeedback.Instance != null)
            HapticFeedback.Instance.VibrateMedium();

        float goElapsed = 0f;
        while (goElapsed < goTextDuration)
        {
            goElapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (countdownPanel != null)
            countdownPanel.SetActive(false);

        OnCountdownComplete?.Invoke();

        yield return new WaitForSecondsRealtime(0.08f);
        Time.timeScale = 1f;
    }
}
