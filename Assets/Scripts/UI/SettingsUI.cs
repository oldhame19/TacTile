using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class SettingsUI : MonoBehaviour
{
    [Header("Default Configuration Asset")]
    [SerializeField] private GameBalanceConfig defaultConfigAsset;

    [Header("Board Size Selection")]
    [SerializeField] private Button boardSize3x3Button;
    [SerializeField] private Button boardSize5x5Button;
    [SerializeField] private TextMeshProUGUI boardSizeValueText;
    [SerializeField] private TextMeshProUGUI configSummaryText;

    [Header("Board Size Selection Colors")]
    [SerializeField] private Color selectedButtonColor = new Color(1f, 0.8f, 0.2f, 1f);
    [SerializeField] private Color unselectedButtonColor = new Color(0.22f, 0.26f, 0.32f, 1f);
    [SerializeField] private Color selectedButtonTextColor = new Color(0.08f, 0.09f, 0.12f, 1f);
    [SerializeField] private Color unselectedButtonTextColor = Color.white;

    // Preserved references for hidden setting rows so additional settings can be reintroduced later.
    [Header("Hidden Legacy Setting References")]
    [SerializeField] private Button boostsPerColorMinusButton;
    [SerializeField] private Button boostsPerColorPlusButton;
    [SerializeField] private TextMeshProUGUI boostsPerColorValueText;

    [SerializeField] private Button tilesPerPlayerMinusButton;
    [SerializeField] private Button tilesPerPlayerPlusButton;
    [SerializeField] private TextMeshProUGUI tilesPerPlayerValueText;

    [SerializeField] private Button minSideMinusButton;
    [SerializeField] private Button minSidePlusButton;
    [SerializeField] private TextMeshProUGUI minSideValueText;

    [SerializeField] private Button maxSideMinusButton;
    [SerializeField] private Button maxSidePlusButton;
    [SerializeField] private TextMeshProUGUI maxSideValueText;

    [SerializeField] private Button minTotalMinusButton;
    [SerializeField] private Button minTotalPlusButton;
    [SerializeField] private TextMeshProUGUI minTotalValueText;

    [SerializeField] private Button maxTotalMinusButton;
    [SerializeField] private Button maxTotalPlusButton;
    [SerializeField] private TextMeshProUGUI maxTotalValueText;

    [SerializeField] private Button neutralBoostMinusButton;
    [SerializeField] private Button neutralBoostPlusButton;
    [SerializeField] private TextMeshProUGUI neutralBoostValueText;

    [SerializeField] private Button colorBoostMinusButton;
    [SerializeField] private Button colorBoostPlusButton;
    [SerializeField] private TextMeshProUGUI colorBoostValueText;

    [Header("Actions & Feedback")]
    [SerializeField] private TextMeshProUGUI feedbackText;
    [SerializeField] private Button applyButton;
    [SerializeField] private Button resetDefaultsButton;

    // Track registered listeners so only SettingsUI callbacks are removed on disable
    private readonly List<(Button button, UnityAction action)> registeredListeners =
        new List<(Button button, UnityAction action)>();

    // Temporary working state
    private int workingBoardSize;
    private int workingBoostsPerColor;
    private int workingTilesPerPlayer;
    private int workingMinSide;
    private int workingMaxSide;
    private int workingMinTotal;
    private int workingMaxTotal;
    private int workingNeutralBoost;
    private int workingColorBoost;

    private void Awake()
    {
        if (defaultConfigAsset != null)
        {
            GameConfigManager.Initialize(defaultConfigAsset);
        }
    }

    private void OnEnable()
    {
        LoadWorkingValuesFromActiveConfig();
        UpdateAllValueDisplays();
        ValidateAndRefreshUI();

        AddButtonListeners();
    }

    private void OnDisable()
    {
        RemoveButtonListeners();
    }

    private void LoadWorkingValuesFromActiveConfig()
    {
        GameBalanceConfig active = GameConfigManager.GetActiveConfig(defaultConfigAsset);
        if (active != null)
        {
            ApplyBoardSizePresetToWorking(active.boardSize);
            workingMinSide = active.minimumSideStrength;
            workingMaxSide = active.maximumSideStrength;
            workingMinTotal = active.minimumTotalTicks;
            workingMaxTotal = active.maximumTotalTicks;
            workingNeutralBoost = active.neutralBoostBonus;
            workingColorBoost = active.matchingColorBoostBonus;
        }
        else
        {
            // Factory defaults fallback
            ApplyBoardSizePresetToWorking(5);
            workingMinSide = 0;
            workingMaxSide = 4;
            workingMinTotal = 7;
            workingMaxTotal = 9;
            workingNeutralBoost = 1;
            workingColorBoost = 1;
        }
    }

    private void AddButtonListeners()
    {
        RemoveButtonListeners();

        RegisterButton(boardSize3x3Button, () => SelectBoardSize(3));
        RegisterButton(boardSize5x5Button, () => SelectBoardSize(5));

        RegisterButton(applyButton, OnApplyClicked);
        RegisterButton(resetDefaultsButton, OnResetDefaultsClicked);
    }

    private void RegisterButton(Button button, UnityAction action)
    {
        if (button == null || action == null)
        {
            return;
        }

        button.onClick.RemoveListener(action);
        button.onClick.AddListener(action);
        registeredListeners.Add((button, action));
    }

    private void RemoveButtonListeners()
    {
        foreach (var entry in registeredListeners)
        {
            if (entry.button != null && entry.action != null)
            {
                entry.button.onClick.RemoveListener(entry.action);
            }
        }

        registeredListeners.Clear();
    }

    private void SelectBoardSize(int boardSize)
    {
        ApplyBoardSizePresetToWorking(boardSize);
        UpdateAllValueDisplays();
        ValidateAndRefreshUI();
    }

    private void ApplyBoardSizePresetToWorking(int boardSize)
    {
        int targetSize = GameBalanceConfig.TryGetBoardPreset(
            boardSize,
            out int boostsPerColor,
            out int tilesPerPlayer)
            ? boardSize
            : 5;

        if (targetSize != boardSize)
        {
            GameBalanceConfig.TryGetBoardPreset(
                targetSize,
                out boostsPerColor,
                out tilesPerPlayer);
        }

        workingBoardSize = targetSize;
        workingBoostsPerColor = boostsPerColor;
        workingTilesPerPlayer = tilesPerPlayer;
    }

    private void UpdateAllValueDisplays()
    {
        UpdateBoardSizeDisplay();
        UpdateBoostsPerColorDisplay();
        UpdateTilesPerPlayerDisplay();
        UpdateMinSideDisplay();
        UpdateMaxSideDisplay();
        UpdateMinTotalDisplay();
        UpdateMaxTotalDisplay();
        UpdateNeutralBoostDisplay();
        UpdateColorBoostDisplay();
    }

    private void UpdateBoardSizeDisplay()
    {
        if (boardSizeValueText != null)
        {
            boardSizeValueText.text = $"{workingBoardSize}x{workingBoardSize}";
        }

        if (configSummaryText != null)
        {
            string boostWord = workingBoostsPerColor == 1 ? "boost" : "boosts";
            configSummaryText.text =
                $"{workingBoardSize}x{workingBoardSize}: {workingTilesPerPlayer} tiles per player, {workingBoostsPerColor} {boostWord} per color.";
        }

        UpdateBoardSizeButtonVisual(boardSize3x3Button, workingBoardSize == 3);
        UpdateBoardSizeButtonVisual(boardSize5x5Button, workingBoardSize == 5);
    }

    private void UpdateBoardSizeButtonVisual(Button button, bool isSelected)
    {
        if (button == null)
        {
            return;
        }

        if (button.targetGraphic != null)
        {
            button.targetGraphic.color = isSelected ? selectedButtonColor : unselectedButtonColor;
        }

        TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null)
        {
            label.color = isSelected ? selectedButtonTextColor : unselectedButtonTextColor;
        }
    }

    private void UpdateBoostsPerColorDisplay()
    {
        if (boostsPerColorValueText != null) boostsPerColorValueText.text = workingBoostsPerColor.ToString();
    }

    private void UpdateTilesPerPlayerDisplay()
    {
        if (tilesPerPlayerValueText != null) tilesPerPlayerValueText.text = workingTilesPerPlayer.ToString();
    }

    private void UpdateMinSideDisplay()
    {
        if (minSideValueText != null) minSideValueText.text = workingMinSide.ToString();
    }

    private void UpdateMaxSideDisplay()
    {
        if (maxSideValueText != null) maxSideValueText.text = workingMaxSide.ToString();
    }

    private void UpdateMinTotalDisplay()
    {
        if (minTotalValueText != null) minTotalValueText.text = workingMinTotal.ToString();
    }

    private void UpdateMaxTotalDisplay()
    {
        if (maxTotalValueText != null) maxTotalValueText.text = workingMaxTotal.ToString();
    }

    private void UpdateNeutralBoostDisplay()
    {
        if (neutralBoostValueText != null) neutralBoostValueText.text = $"+{workingNeutralBoost}";
    }

    private void UpdateColorBoostDisplay()
    {
        if (colorBoostValueText != null) colorBoostValueText.text = $"+{workingColorBoost}";
    }

    private bool ValidateAndRefreshUI()
    {
        bool isValid = GameBalanceConfig.ValidateValues(
            workingBoardSize,
            workingBoostsPerColor,
            workingTilesPerPlayer,
            workingMinSide,
            workingMaxSide,
            workingMinTotal,
            workingMaxTotal,
            workingNeutralBoost,
            workingColorBoost,
            out string errorMessage
        );

        if (feedbackText != null)
        {
            if (isValid)
            {
                feedbackText.text = "";
            }
            else
            {
                feedbackText.text = $"<color=#FF4D4D>{errorMessage}</color>";
            }
        }

        if (applyButton != null)
        {
            applyButton.interactable = isValid;
        }

        return isValid;
    }

    private void OnApplyClicked()
    {
        if (!ValidateAndRefreshUI())
        {
            return;
        }

        bool applied = GameConfigManager.ApplyConfig(
            workingBoardSize,
            workingBoostsPerColor,
            workingTilesPerPlayer,
            workingMinSide,
            workingMaxSide,
            workingMinTotal,
            workingMaxTotal,
            workingNeutralBoost,
            workingColorBoost,
            out string errorMessage
        );

        if (applied)
        {
            if (feedbackText != null)
            {
                feedbackText.text = "<color=#FFCC33>Settings applied for next match.</color>";
            }
        }
        else
        {
            if (feedbackText != null)
            {
                feedbackText.text = $"<color=#FF4D4D>{errorMessage}</color>";
            }
        }
    }

    private void OnResetDefaultsClicked()
    {
        GameBalanceConfig def = GameConfigManager.DefaultConfig != null ? GameConfigManager.DefaultConfig : defaultConfigAsset;

        if (def != null)
        {
            ApplyBoardSizePresetToWorking(def.boardSize);
            workingMinSide = def.minimumSideStrength;
            workingMaxSide = def.maximumSideStrength;
            workingMinTotal = def.minimumTotalTicks;
            workingMaxTotal = def.maximumTotalTicks;
            workingNeutralBoost = def.neutralBoostBonus;
            workingColorBoost = def.matchingColorBoostBonus;
        }
        else
        {
            ApplyBoardSizePresetToWorking(5);
            workingMinSide = 0;
            workingMaxSide = 4;
            workingMinTotal = 7;
            workingMaxTotal = 9;
            workingNeutralBoost = 1;
            workingColorBoost = 1;
        }

        UpdateAllValueDisplays();
        ValidateAndRefreshUI();

        if (feedbackText != null)
        {
            feedbackText.text = "<color=#E0E6ED>Values restored to defaults. Click Apply to save.</color>";
        }
    }
}
