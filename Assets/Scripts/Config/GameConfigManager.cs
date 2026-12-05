using UnityEngine;

public static class GameConfigManager
{
    private static GameBalanceConfig activeConfig;
    private static GameBalanceConfig defaultConfig;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        activeConfig = null;
        defaultConfig = null;
    }

    public static GameBalanceConfig ActiveConfig => activeConfig;
    public static GameBalanceConfig DefaultConfig => defaultConfig;

    public static GameBalanceConfig GetActiveConfig(GameBalanceConfig fallback = null)
    {
        if (activeConfig == null && fallback != null)
        {
            Initialize(fallback);
        }

        return activeConfig != null ? activeConfig : fallback;
    }

    public static void Initialize(GameBalanceConfig defaultAsset)
    {
        if (defaultAsset == null)
        {
            Debug.LogWarning("[GameConfigManager] Cannot initialize: defaultAsset is null.");
            return;
        }

        defaultConfig = defaultAsset;

        if (activeConfig == null)
        {
            activeConfig = ScriptableObject.Instantiate(defaultAsset);
            activeConfig.name = "GameBalanceConfig_Runtime";
            activeConfig.hideFlags = HideFlags.DontSave;
            Debug.Log("[GameConfigManager] Runtime GameBalanceConfig instantiated from default asset.");
        }
    }

    public static bool ApplyConfig(
        int boardSize,
        int boostsPerColor,
        int tilesPerPlayer,
        int minimumSideStrength,
        int maximumSideStrength,
        int minimumTotalTicks,
        int maximumTotalTicks,
        int neutralBoostBonus,
        int matchingColorBoostBonus,
        out string errorMessage)
    {
        if (!GameBalanceConfig.ValidateValues(
            boardSize,
            boostsPerColor,
            tilesPerPlayer,
            minimumSideStrength,
            maximumSideStrength,
            minimumTotalTicks,
            maximumTotalTicks,
            neutralBoostBonus,
            matchingColorBoostBonus,
            out errorMessage))
        {
            return false;
        }

        if (activeConfig == null)
        {
            if (defaultConfig != null)
            {
                Initialize(defaultConfig);
            }
            else
            {
                activeConfig = ScriptableObject.CreateInstance<GameBalanceConfig>();
                activeConfig.name = "GameBalanceConfig_Runtime";
                activeConfig.hideFlags = HideFlags.DontSave;
            }
        }

        activeConfig.boardSize = boardSize;
        activeConfig.boostsPerColor = boostsPerColor;
        activeConfig.tilesPerPlayer = tilesPerPlayer;
        activeConfig.minimumSideStrength = minimumSideStrength;
        activeConfig.maximumSideStrength = maximumSideStrength;
        activeConfig.minimumTotalTicks = minimumTotalTicks;
        activeConfig.maximumTotalTicks = maximumTotalTicks;
        activeConfig.neutralBoostBonus = neutralBoostBonus;
        activeConfig.matchingColorBoostBonus = matchingColorBoostBonus;

        Debug.Log($"[GameConfigManager] Settings applied: Board={boardSize}x{boardSize}, Boosts/Color={boostsPerColor}, Tiles/Player={tilesPerPlayer}, Side=[{minimumSideStrength},{maximumSideStrength}], TotalTicks=[{minimumTotalTicks},{maximumTotalTicks}], Boosts=[Neutral:{neutralBoostBonus}, Color:{matchingColorBoostBonus}]");
        return true;
    }

    public static bool ApplyConfig(
        GameMode gameMode,
        AIDifficulty aiDifficulty,
        int boardSize,
        int boostsPerColor,
        int tilesPerPlayer,
        int minimumSideStrength,
        int maximumSideStrength,
        int minimumTotalTicks,
        int maximumTotalTicks,
        int neutralBoostBonus,
        int matchingColorBoostBonus,
        out string errorMessage)
    {
        if (!ApplyConfig(
            boardSize,
            boostsPerColor,
            tilesPerPlayer,
            minimumSideStrength,
            maximumSideStrength,
            minimumTotalTicks,
            maximumTotalTicks,
            neutralBoostBonus,
            matchingColorBoostBonus,
            out errorMessage))
        {
            return false;
        }

        activeConfig.gameMode = gameMode;
        activeConfig.aiDifficulty = aiDifficulty;

        Debug.Log($"[GameConfigManager] Mode settings applied: GameMode={gameMode}, AIDifficulty={aiDifficulty}");
        return true;
    }

    public static bool ApplyBoardSizePreset(int boardSize, out string errorMessage)
    {
        if (!GameBalanceConfig.TryGetBoardPreset(boardSize, out int boostsPerColor, out int tilesPerPlayer))
        {
            errorMessage = $"Unsupported board size: {boardSize}. Supported sizes are 3x3 and 5x5.";
            return false;
        }

        GameBalanceConfig source = activeConfig != null ? activeConfig : defaultConfig;
        int minSide = source != null ? source.minimumSideStrength : 0;
        int maxSide = source != null ? source.maximumSideStrength : 4;
        int minTotal = source != null ? source.minimumTotalTicks : 7;
        int maxTotal = source != null ? source.maximumTotalTicks : 9;
        int neutralBonus = source != null ? source.neutralBoostBonus : 1;
        int colorBonus = source != null ? source.matchingColorBoostBonus : 1;

        return ApplyConfig(
            boardSize,
            boostsPerColor,
            tilesPerPlayer,
            minSide,
            maxSide,
            minTotal,
            maxTotal,
            neutralBonus,
            colorBonus,
            out errorMessage
        );
    }

    public static void ResetToDefaults()
    {
        if (defaultConfig == null || activeConfig == null)
        {
            Debug.LogWarning("[GameConfigManager] Cannot reset to defaults: defaultConfig or activeConfig is null.");
            return;
        }

        activeConfig.gameMode = defaultConfig.gameMode;
        activeConfig.aiDifficulty = defaultConfig.aiDifficulty;
        activeConfig.aiThinkDelaySeconds = defaultConfig.aiThinkDelaySeconds;
        activeConfig.hardSearchDepth3x3 = defaultConfig.hardSearchDepth3x3;
        activeConfig.hardSearchDepth5x5 = defaultConfig.hardSearchDepth5x5;
        activeConfig.hardCandidateMoveLimit3x3 = defaultConfig.hardCandidateMoveLimit3x3;
        activeConfig.hardCandidateMoveLimit5x5 = defaultConfig.hardCandidateMoveLimit5x5;
        activeConfig.hardMaxSearchMilliseconds = defaultConfig.hardMaxSearchMilliseconds;
        activeConfig.boardSize = defaultConfig.boardSize;
        activeConfig.boostsPerColor = defaultConfig.boostsPerColor;
        activeConfig.tilesPerPlayer = defaultConfig.tilesPerPlayer;
        activeConfig.minimumSideStrength = defaultConfig.minimumSideStrength;
        activeConfig.maximumSideStrength = defaultConfig.maximumSideStrength;
        activeConfig.minimumTotalTicks = defaultConfig.minimumTotalTicks;
        activeConfig.maximumTotalTicks = defaultConfig.maximumTotalTicks;
        activeConfig.neutralBoostBonus = defaultConfig.neutralBoostBonus;
        activeConfig.matchingColorBoostBonus = defaultConfig.matchingColorBoostBonus;

        Debug.Log("[GameConfigManager] Active configuration reset to default asset values.");
    }
}
