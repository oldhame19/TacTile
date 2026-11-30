using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class SettingsUI : MonoBehaviour
{
    [Header("Default Configuration Asset")]
    [SerializeField] private GameBalanceConfig defaultConfigAsset;

    [Header("Board Settings Steppers")]
    [SerializeField] private Button boardSizeMinusButton;
    [SerializeField] private Button boardSizePlusButton;
    [SerializeField] private TextMeshProUGUI boardSizeValueText;

    [SerializeField] private Button boostsPerColorMinusButton;
    [SerializeField] private Button boostsPerColorPlusButton;
    [SerializeField] private TextMeshProUGUI boostsPerColorValueText;

    [Header("Player Settings Steppers")]
    [SerializeField] private Button tilesPerPlayerMinusButton;
    [SerializeField] private Button tilesPerPlayerPlusButton;
    [SerializeField] private TextMeshProUGUI tilesPerPlayerValueText;

    [Header("Tile Strength Steppers")]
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

    [Header("Boost Strength Steppers")]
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
            workingBoardSize = active.boardSize;
            workingBoostsPerColor = active.boostsPerColor;
            workingTilesPerPlayer = active.tilesPerPlayer;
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
            workingBoardSize = 5;
            workingBoostsPerColor = 2;
            workingTilesPerPlayer = 13;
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

        RegisterButton(boardSizeMinusButton, () => AdjustBoardSize(-2));
        RegisterButton(boardSizePlusButton, () => AdjustBoardSize(+2));

        RegisterButton(boostsPerColorMinusButton, () => AdjustBoostsPerColor(-1));
        RegisterButton(boostsPerColorPlusButton, () => AdjustBoostsPerColor(+1));

        RegisterButton(tilesPerPlayerMinusButton, () => AdjustTilesPerPlayer(-1));
        RegisterButton(tilesPerPlayerPlusButton, () => AdjustTilesPerPlayer(+1));

        RegisterButton(minSideMinusButton, () => AdjustMinSide(-1));
        RegisterButton(minSidePlusButton, () => AdjustMinSide(+1));

        RegisterButton(maxSideMinusButton, () => AdjustMaxSide(-1));
        RegisterButton(maxSidePlusButton, () => AdjustMaxSide(+1));

        RegisterButton(minTotalMinusButton, () => AdjustMinTotal(-1));
        RegisterButton(minTotalPlusButton, () => AdjustMinTotal(+1));

        RegisterButton(maxTotalMinusButton, () => AdjustMaxTotal(-1));
        RegisterButton(maxTotalPlusButton, () => AdjustMaxTotal(+1));

        RegisterButton(neutralBoostMinusButton, () => AdjustNeutralBoost(-1));
        RegisterButton(neutralBoostPlusButton, () => AdjustNeutralBoost(+1));

        RegisterButton(colorBoostMinusButton, () => AdjustColorBoost(-1));
        RegisterButton(colorBoostPlusButton, () => AdjustColorBoost(+1));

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

    private void AdjustBoardSize(int delta)
    {
        workingBoardSize = Mathf.Clamp(workingBoardSize + delta, 3, 9);
        if (workingBoardSize % 2 == 0) workingBoardSize += 1;
        UpdateBoardSizeDisplay();
        ValidateAndRefreshUI();
    }

    private void AdjustBoostsPerColor(int delta)
    {
        workingBoostsPerColor = Mathf.Clamp(workingBoostsPerColor + delta, 0, 8);
        UpdateBoostsPerColorDisplay();
        ValidateAndRefreshUI();
    }

    private void AdjustTilesPerPlayer(int delta)
    {
        workingTilesPerPlayer = Mathf.Clamp(workingTilesPerPlayer + delta, 1, 15);
        UpdateTilesPerPlayerDisplay();
        ValidateAndRefreshUI();
    }

    private void AdjustMinSide(int delta)
    {
        workingMinSide = Mathf.Clamp(workingMinSide + delta, 0, 4);
        UpdateMinSideDisplay();
        ValidateAndRefreshUI();
    }

    private void AdjustMaxSide(int delta)
    {
        workingMaxSide = Mathf.Clamp(workingMaxSide + delta, 0, 4);
        UpdateMaxSideDisplay();
        ValidateAndRefreshUI();
    }

    private void AdjustMinTotal(int delta)
    {
        workingMinTotal = Mathf.Clamp(workingMinTotal + delta, 0, 16);
        UpdateMinTotalDisplay();
        ValidateAndRefreshUI();
    }

    private void AdjustMaxTotal(int delta)
    {
        workingMaxTotal = Mathf.Clamp(workingMaxTotal + delta, 0, 16);
        UpdateMaxTotalDisplay();
        ValidateAndRefreshUI();
    }

    private void AdjustNeutralBoost(int delta)
    {
        workingNeutralBoost = Mathf.Clamp(workingNeutralBoost + delta, 0, 3);
        UpdateNeutralBoostDisplay();
        ValidateAndRefreshUI();
    }

    private void AdjustColorBoost(int delta)
    {
        workingColorBoost = Mathf.Clamp(workingColorBoost + delta, 0, 3);
        UpdateColorBoostDisplay();
        ValidateAndRefreshUI();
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
        if (boardSizeValueText != null) boardSizeValueText.text = $"{workingBoardSize}x{workingBoardSize}";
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
            workingBoardSize = def.boardSize;
            workingBoostsPerColor = def.boostsPerColor;
            workingTilesPerPlayer = def.tilesPerPlayer;
            workingMinSide = def.minimumSideStrength;
            workingMaxSide = def.maximumSideStrength;
            workingMinTotal = def.minimumTotalTicks;
            workingMaxTotal = def.maximumTotalTicks;
            workingNeutralBoost = def.neutralBoostBonus;
            workingColorBoost = def.matchingColorBoostBonus;
        }
        else
        {
            workingBoardSize = 5;
            workingBoostsPerColor = 2;
            workingTilesPerPlayer = 13;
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
