using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// A row of mutually exclusive option buttons (a segmented control), e.g. Low / Medium / High.
/// The selected button uses the selected sprite and colours; the rest use the normal ones.
/// </summary>
public class OptionSelector : MonoBehaviour
{
    [SerializeField] private List<Button> options = new List<Button>();

    [Header("Look")]
    [SerializeField] private Sprite selectedSprite;
    [SerializeField] private Sprite normalSprite;
    [SerializeField] private Color selectedTint = Color.white;
    [SerializeField] private Color normalTint = new Color(1f, 1f, 1f, 0.75f);
    [SerializeField] private Color selectedTextColor = Color.white;
    [SerializeField] private Color normalTextColor = new Color(0.78f, 0.84f, 0.95f, 1f);

    [Header("Events")]
    public UnityEvent<int> onValueChanged = new UnityEvent<int>();

    private int selectedIndex = -1;

    public int SelectedIndex => selectedIndex;
    public int Count => options.Count;

    private void Awake()
    {
        for (int i = 0; i < options.Count; i++)
        {
            int index = i;
            if (options[i] != null)
                options[i].onClick.AddListener(() => Select(index));
        }
    }

    /// <summary>Selects an option and raises onValueChanged when it changes.</summary>
    public void Select(int index)
    {
        if (index < 0 || index >= options.Count || index == selectedIndex)
            return;
        SetIndexWithoutNotify(index);
        onValueChanged.Invoke(index);
    }

    /// <summary>Shows a stored value without raising onValueChanged.</summary>
    public void SetIndexWithoutNotify(int index)
    {
        selectedIndex = Mathf.Clamp(index, 0, Mathf.Max(0, options.Count - 1));
        Refresh();
    }

    /// <summary>Wires the option buttons (used by scene setup tools and tests).</summary>
    public void SetOptions(List<Button> buttons, Sprite selected, Sprite normal)
    {
        options = buttons;
        selectedSprite = selected;
        normalSprite = normal;
    }

    private void Refresh()
    {
        for (int i = 0; i < options.Count; i++)
        {
            Button button = options[i];
            if (button == null)
                continue;

            bool isSelected = i == selectedIndex;
            Image image = button.targetGraphic as Image;
            if (image != null)
            {
                Sprite sprite = isSelected ? selectedSprite : normalSprite;
                if (sprite != null)
                    image.sprite = sprite;
                image.color = isSelected ? selectedTint : normalTint;
            }

            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.color = isSelected ? selectedTextColor : normalTextColor;
        }
    }
}
