
using UnityEngine;

public enum GameMode
{
    LocalMultiplayer,
    PlayerVsAI
}

public enum AIDifficulty
{
    Easy,
    Medium,
    Hard
}

[CreateAssetMenu(
    fileName = "GameBalanceConfig",
    menuName = "TacTile/Game Balance Config"
)]
public class GameBalanceConfig : ScriptableObject
{
    [Header("Game Mode & AI Settings")]
    public GameMode gameMode = GameMode.LocalMultiplayer;

    public AIDifficulty aiDifficulty = AIDifficulty.Easy;

    [Min(0f)]
    public float aiThinkDelaySeconds = 0.6f;

    [Range(1, 6)]
    public int hardSearchDepth3x3 = 4;

    [Range(1, 5)]
    public int hardSearchDepth5x5 = 3;

    [Tooltip("Max top-ordered candidate moves per ply for Hard AI on 3x3 (0 = unlimited).")]
    [Min(0)]
    public int hardCandidateMoveLimit3x3 = 0;

    [Tooltip("Max top-ordered candidate moves per ply for Hard AI on 5x5 (0 = unlimited).")]
    [Min(0)]
    public int hardCandidateMoveLimit5x5 = 24;

    [Tooltip("Maximum thinking time in milliseconds for Hard AI search before returning best move found so far.")]
    [Min(100)]
    public int hardMaxSearchMilliseconds = 1500;

    [Header("Board Settings")]
    [Min(3)]
    public int boardSize = 5;

    [Min(0)]
    public int boostsPerColor = 2;

    [Header("Player Settings")]
    [Min(1)]
    public int tilesPerPlayer = 13;

    [Header("Tile Strength Settings")]
    [Min(0)]
    public int minimumSideStrength = 0;

    [Min(0)]
    public int maximumSideStrength = 4;

    [Min(0)]
    public int minimumTotalTicks = 7;

    [Min(0)]
    public int maximumTotalTicks = 9;

    [Header("Boost Strength")]
    [Min(0)]
    public int neutralBoostBonus = 1;

    [Min(0)]
    public int matchingColorBoostBonus = 1;

    public static bool TryGetBoardPreset(
        int boardSize,
        out int boostsPerColor,
        out int tilesPerPlayer)
    {
        switch (boardSize)
        {
            case 3:
                boostsPerColor = 1;
                tilesPerPlayer = 5;
                return true;

            case 5:
                boostsPerColor = 2;
                tilesPerPlayer = 13;
                return true;

            default:
                boostsPerColor = 0;
                tilesPerPlayer = 0;
                return false;
        }
    }

    public int GetHardSearchDepth(int targetBoardSize)
    {
        return targetBoardSize <= 3
            ? Mathf.Clamp(hardSearchDepth3x3, 1, 6)
            : Mathf.Clamp(hardSearchDepth5x5, 1, 5);
    }

    public int GetHardCandidateMoveLimit(int targetBoardSize)
    {
        return targetBoardSize <= 3
            ? Mathf.Max(0, hardCandidateMoveLimit3x3)
            : Mathf.Max(0, hardCandidateMoveLimit5x5);
    }

    public bool ValidateConfig(out string errorMessage)
    {
        return ValidateValues(
            boardSize,
            boostsPerColor,
            tilesPerPlayer,
            minimumSideStrength,
            maximumSideStrength,
            minimumTotalTicks,
            maximumTotalTicks,
            neutralBoostBonus,
            matchingColorBoostBonus,
            out errorMessage
        );
    }

    public static bool ValidateValues(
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
        // 1. Non-negativity and practical bounds for Board Size (3 to 9, odd only)
        if (boardSize < 3)
        {
            errorMessage = $"Board size must be at least 3 (current: {boardSize}).";
            return false;
        }

        if (boardSize > 9)
        {
            errorMessage = $"Board size cannot exceed 9 (current: {boardSize}).";
            return false;
        }

        if (boardSize % 2 == 0)
        {
            errorMessage = $"Board size must be an odd number to provide a center boost space (current: {boardSize}).";
            return false;
        }

        // 2. Boosts per color (0 to 8, and capacity check)
        if (boostsPerColor < 0)
        {
            errorMessage = $"Boosts per color cannot be negative (current: {boostsPerColor}).";
            return false;
        }

        if (boostsPerColor > 8)
        {
            errorMessage = $"Boosts per color cannot exceed 8 (current: {boostsPerColor}).";
            return false;
        }

        long availableSpacesForBoosts = ((long)boardSize * boardSize) - 1L;
        long requiredBoostSpaces = (long)boostsPerColor * 3L;
        if (requiredBoostSpaces > availableSpacesForBoosts)
        {
            errorMessage = $"Not enough board spaces ({availableSpacesForBoosts} available) for {boostsPerColor} boosts per color ({requiredBoostSpaces} required).";
            return false;
        }

        // 3. Tiles per player (1 to 15)
        if (tilesPerPlayer < 1)
        {
            errorMessage = $"Tiles per player must be at least 1 (current: {tilesPerPlayer}).";
            return false;
        }

        if (tilesPerPlayer > 15)
        {
            errorMessage = $"Tiles per player cannot exceed 15 (current: {tilesPerPlayer}).";
            return false;
        }

        // 4. Side strength bounds (0 to 4)
        if (minimumSideStrength < 0)
        {
            errorMessage = $"Minimum side strength cannot be negative (current: {minimumSideStrength}).";
            return false;
        }

        if (minimumSideStrength > 4)
        {
            errorMessage = $"Minimum side strength cannot exceed 4 (current: {minimumSideStrength}).";
            return false;
        }

        if (maximumSideStrength < 0)
        {
            errorMessage = $"Maximum side strength cannot be negative (current: {maximumSideStrength}).";
            return false;
        }

        if (maximumSideStrength > 4)
        {
            errorMessage = $"Maximum side strength cannot exceed 4 (current: {maximumSideStrength}).";
            return false;
        }

        if (minimumSideStrength > maximumSideStrength)
        {
            errorMessage = $"Minimum side strength ({minimumSideStrength}) cannot exceed maximum side strength ({maximumSideStrength}).";
            return false;
        }

        // 5. Total tick bounds (0 to 16)
        if (minimumTotalTicks < 0)
        {
            errorMessage = $"Minimum total ticks cannot be negative (current: {minimumTotalTicks}).";
            return false;
        }

        if (minimumTotalTicks > 16)
        {
            errorMessage = $"Minimum total ticks cannot exceed 16 (current: {minimumTotalTicks}).";
            return false;
        }

        if (maximumTotalTicks < 0)
        {
            errorMessage = $"Maximum total ticks cannot be negative (current: {maximumTotalTicks}).";
            return false;
        }

        if (maximumTotalTicks > 16)
        {
            errorMessage = $"Maximum total ticks cannot exceed 16 (current: {maximumTotalTicks}).";
            return false;
        }

        if (minimumTotalTicks > maximumTotalTicks)
        {
            errorMessage = $"Minimum total ticks ({minimumTotalTicks}) cannot exceed maximum total ticks ({maximumTotalTicks}).";
            return false;
        }

        // 6. Joint strength and total tick solvability checks
        long minPossibleTotal = (long)minimumSideStrength * 4L;
        if (minPossibleTotal > (long)maximumTotalTicks)
        {
            errorMessage = $"Minimum possible total ticks ({minPossibleTotal} = 4 * {minimumSideStrength}) exceeds maximum total ticks ({maximumTotalTicks}).";
            return false;
        }

        long maxPossibleTotal = (long)maximumSideStrength * 4L;
        if (maxPossibleTotal < (long)minimumTotalTicks)
        {
            errorMessage = $"Maximum possible total ticks ({maxPossibleTotal} = 4 * {maximumSideStrength}) is less than minimum total ticks ({minimumTotalTicks}).";
            return false;
        }

        // 7. Boost bonus bounds (0 to 3)
        if (neutralBoostBonus < 0)
        {
            errorMessage = $"Neutral boost bonus cannot be negative (current: {neutralBoostBonus}).";
            return false;
        }

        if (neutralBoostBonus > 3)
        {
            errorMessage = $"Neutral boost bonus cannot exceed 3 (current: {neutralBoostBonus}).";
            return false;
        }

        if (matchingColorBoostBonus < 0)
        {
            errorMessage = $"Matching color boost bonus cannot be negative (current: {matchingColorBoostBonus}).";
            return false;
        }

        if (matchingColorBoostBonus > 3)
        {
            errorMessage = $"Matching color boost bonus cannot exceed 3 (current: {matchingColorBoostBonus}).";
            return false;
        }

        errorMessage = null;
        return true;
    }
}
