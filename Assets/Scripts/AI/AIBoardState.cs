using System;
using System.Collections.Generic;

/// <summary>
/// Lightweight, pure-C# tile data used in AI board simulations.
/// </summary>
public readonly struct AITileData
{
    public readonly int Top;
    public readonly int Right;
    public readonly int Bottom;
    public readonly int Left;
    public readonly TickColor Color;

    public AITileData(int top, int right, int bottom, int left, TickColor color)
    {
        Top = top;
        Right = right;
        Bottom = bottom;
        Left = left;
        Color = color;
    }

    public int TotalStrength => Top + Right + Bottom + Left;

    public int GetSideStrength(TileSide side)
    {
        switch (side)
        {
            case TileSide.Top: return Top;
            case TileSide.Right: return Right;
            case TileSide.Bottom: return Bottom;
            case TileSide.Left: return Left;
            default: return 0;
        }
    }
}

/// <summary>
/// Zero-allocation undo record for reverting a simulated move on AIBoardState.
/// </summary>
public struct AIUndoRecord
{
    public int SpaceIndex;
    public int TileOrProfileIndex;
    public PlayerId Mover;
    public int CapturedCount;
    public int CapturedSpace0;
    public int CapturedSpace1;
    public int CapturedSpace2;
    public int CapturedSpace3;

    public void AddCapturedSpace(int spaceIndex)
    {
        switch (CapturedCount)
        {
            case 0: CapturedSpace0 = spaceIndex; break;
            case 1: CapturedSpace1 = spaceIndex; break;
            case 2: CapturedSpace2 = spaceIndex; break;
            case 3: CapturedSpace3 = spaceIndex; break;
        }
        CapturedCount++;
    }

    public int GetCapturedSpace(int index)
    {
        switch (index)
        {
            case 0: return CapturedSpace0;
            case 1: return CapturedSpace1;
            case 2: return CapturedSpace2;
            case 3: return CapturedSpace3;
            default: return -1;
        }
    }
}

/// <summary>
/// Thread-safe, lightweight board snapshot for AI simulations.
/// Contains zero UnityEngine.Object references and never accesses hidden unplaced opponent tiles.
/// </summary>
public sealed class AIBoardState
{
    public readonly int BoardSize;
    public readonly int SpaceCount;
    public readonly int NeutralBoostBonus;
    public readonly int MatchingColorBoostBonus;
    public readonly int MinSideStrength;
    public readonly int MaxSideStrength;
    public readonly int MinTotalTicks;
    public readonly int MaxTotalTicks;

    public readonly bool[] IsBoostSpace;
    public readonly BoostType[] SpaceBoosts;
    public readonly bool[] IsOccupied;
    public readonly PlayerId[] OccupantOwner;
    public readonly AITileData[] OccupantTile;

    public readonly AITileData[] AIHand;
    public readonly bool[] AIHandUsed;
    public readonly AITileData[] EstimatedOpponentProfiles;

    public int AIHandRemaining { get; private set; }
    public int OpponentRemainingCount { get; private set; }
    public int EmptyCount { get; private set; }
    public int AIPlacedScore { get; private set; }
    public int HumanPlacedScore { get; private set; }

    public bool IsGameOver =>
        EmptyCount == 0 ||
        (AIHandRemaining == 0 && OpponentRemainingCount == 0);

    public AIBoardState(
        int boardSize,
        int neutralBoostBonus,
        int matchingColorBoostBonus,
        int minSideStrength,
        int maxSideStrength,
        int minTotalTicks,
        int maxTotalTicks,
        bool[] isBoostSpace,
        BoostType[] spaceBoosts,
        bool[] isOccupied,
        PlayerId[] occupantOwner,
        AITileData[] occupantTile,
        AITileData[] aiHand,
        int opponentRemainingCount)
    {
        BoardSize = boardSize;
        SpaceCount = boardSize * boardSize;
        NeutralBoostBonus = neutralBoostBonus;
        MatchingColorBoostBonus = matchingColorBoostBonus;
        MinSideStrength = minSideStrength;
        MaxSideStrength = maxSideStrength;
        MinTotalTicks = minTotalTicks;
        MaxTotalTicks = maxTotalTicks;

        IsBoostSpace = isBoostSpace;
        SpaceBoosts = spaceBoosts;
        IsOccupied = isOccupied;
        OccupantOwner = occupantOwner;
        OccupantTile = occupantTile;

        AIHand = aiHand;
        AIHandUsed = new bool[aiHand.Length];
        AIHandRemaining = aiHand.Length;
        OpponentRemainingCount = opponentRemainingCount;

        int empty = 0;
        int aiScore = 0;
        int humanScore = 0;

        for (int i = 0; i < SpaceCount; i++)
        {
            if (!IsOccupied[i])
            {
                empty++;
            }
            else if (OccupantOwner[i] == PlayerId.Player2)
            {
                aiScore++;
            }
            else
            {
                humanScore++;
            }
        }

        EmptyCount = empty;
        AIPlacedScore = aiScore;
        HumanPlacedScore = humanScore;

        EstimatedOpponentProfiles = BuildEstimatedOpponentProfiles(
            minSideStrength,
            maxSideStrength,
            minTotalTicks,
            maxTotalTicks
        );
    }

    /// <summary>
    /// Captures a thread-safe snapshot from live Unity state on the main thread.
    /// Strict information visibility: unplaced Player 1 tiles are counted only, never inspected.
    /// </summary>
    public static AIBoardState FromGameState(
        GameState state,
        GameBalanceConfig config,
        out TileView[] aiTileMap,
        out BoardSpace[] spaceMap)
    {
        int boardSize = config != null ? config.boardSize : 5;
        int spaceCount = boardSize * boardSize;

        spaceMap = new BoardSpace[spaceCount];
        bool[] isBoostSpace = new bool[spaceCount];
        BoostType[] spaceBoosts = new BoostType[spaceCount];
        bool[] isOccupied = new bool[spaceCount];
        PlayerId[] occupantOwner = new PlayerId[spaceCount];
        AITileData[] occupantTile = new AITileData[spaceCount];

        for (int i = 0; i < state.BoardSpaces.Count; i++)
        {
            BoardSpace space = state.BoardSpaces[i];
            if (space == null)
            {
                continue;
            }

            if (space.Row < 0 || space.Row >= boardSize || space.Column < 0 || space.Column >= boardSize)
            {
                continue;
            }

            int idx = space.Row * boardSize + space.Column;
            spaceMap[idx] = space;
            isBoostSpace[idx] = space.IsBoostSpace;
            spaceBoosts[idx] = space.Boost;

            if (space.IsOccupied && space.OccupyingTile != null)
            {
                TileView placedTile = space.OccupyingTile;
                TileGenerator gen = placedTile.GetComponent<TileGenerator>();
                if (gen != null)
                {
                    isOccupied[idx] = true;
                    occupantOwner[idx] = placedTile.Owner;
                    occupantTile[idx] = new AITileData(
                        gen.topStrength,
                        gen.rightStrength,
                        gen.bottomStrength,
                        gen.leftStrength,
                        gen.TileTickColor
                    );
                }
            }
        }

        // Only inspect AI's own (Player2) unplaced tiles.
        // Never inspect unplaced Player1 TileView/TileGenerator strengths or colors.
        List<TileView> aiTiles = state.GetPlayerTiles(PlayerId.Player2);
        List<TileView> validAiTileRefs = new List<TileView>(aiTiles.Count);
        List<AITileData> validAiTileData = new List<AITileData>(aiTiles.Count);

        for (int i = 0; i < aiTiles.Count; i++)
        {
            TileView tile = aiTiles[i];
            if (tile == null || tile.IsPlaced)
            {
                continue;
            }

            TileGenerator gen = tile.GetComponent<TileGenerator>();
            if (gen == null)
            {
                continue;
            }

            validAiTileRefs.Add(tile);
            validAiTileData.Add(new AITileData(
                gen.topStrength,
                gen.rightStrength,
                gen.bottomStrength,
                gen.leftStrength,
                gen.TileTickColor
            ));
        }

        aiTileMap = validAiTileRefs.ToArray();

        // Only count how many unplaced tiles Player 1 has left.
        int opponentRemainingCount = state.GetPlayerTiles(PlayerId.Player1).Count;

        int neutralBonus = config != null ? config.neutralBoostBonus : 1;
        int colorBonus = config != null ? config.matchingColorBoostBonus : 1;
        int minSide = config != null ? config.minimumSideStrength : 0;
        int maxSide = config != null ? config.maximumSideStrength : 4;
        int minTotal = config != null ? config.minimumTotalTicks : 7;
        int maxTotal = config != null ? config.maximumTotalTicks : 9;

        return new AIBoardState(
            boardSize,
            neutralBonus,
            colorBonus,
            minSide,
            maxSide,
            minTotal,
            maxTotal,
            isBoostSpace,
            spaceBoosts,
            isOccupied,
            occupantOwner,
            occupantTile,
            validAiTileData.ToArray(),
            opponentRemainingCount
        );
    }

    public int GetRow(int spaceIndex) => spaceIndex / BoardSize;
    public int GetColumn(int spaceIndex) => spaceIndex % BoardSize;

    public int GetSpaceIndex(int row, int col)
    {
        if (row < 0 || row >= BoardSize || col < 0 || col >= BoardSize)
        {
            return -1;
        }

        return row * BoardSize + col;
    }

    public int GetEffectiveStrength(int spaceIndex, in AITileData tile, TileSide side)
    {
        return CombatRules.GetEffectiveStrength(
            tile.GetSideStrength(side),
            tile.Color,
            IsBoostSpace[spaceIndex],
            SpaceBoosts[spaceIndex],
            NeutralBoostBonus,
            MatchingColorBoostBonus
        );
    }

    public int CountImmediateCaptures(PlayerId mover, in AITileData tile, int spaceIndex)
    {
        int row = spaceIndex / BoardSize;
        int col = spaceIndex % BoardSize;
        int captures = 0;

        for (int i = 0; i < CombatRules.AdjacentDirections.Length; i++)
        {
            CombatRules.AdjacentDirection dir = CombatRules.AdjacentDirections[i];
            int adjIndex = GetSpaceIndex(row + dir.RowDelta, col + dir.ColumnDelta);
            if (adjIndex < 0 || !IsOccupied[adjIndex] || OccupantOwner[adjIndex] == mover)
            {
                continue;
            }

            int atk = GetEffectiveStrength(spaceIndex, tile, dir.AttackingSide);
            int def = GetEffectiveStrength(adjIndex, OccupantTile[adjIndex], dir.DefendingSide);

            if (CombatRules.DoesCapture(atk, def))
            {
                captures++;
            }
        }

        return captures;
    }

    public void ApplyMove(
        PlayerId mover,
        int tileOrProfileIndex,
        int spaceIndex,
        out AIUndoRecord undo)
    {
        AITileData placedTile = mover == PlayerId.Player2
            ? AIHand[tileOrProfileIndex]
            : EstimatedOpponentProfiles[tileOrProfileIndex];

        undo = new AIUndoRecord
        {
            SpaceIndex = spaceIndex,
            TileOrProfileIndex = tileOrProfileIndex,
            Mover = mover,
            CapturedCount = 0,
            CapturedSpace0 = -1,
            CapturedSpace1 = -1,
            CapturedSpace2 = -1,
            CapturedSpace3 = -1
        };

        IsOccupied[spaceIndex] = true;
        OccupantOwner[spaceIndex] = mover;
        OccupantTile[spaceIndex] = placedTile;
        EmptyCount--;

        if (mover == PlayerId.Player2)
        {
            AIHandUsed[tileOrProfileIndex] = true;
            AIHandRemaining--;
            AIPlacedScore++;
        }
        else
        {
            OpponentRemainingCount--;
            HumanPlacedScore++;
        }

        int row = spaceIndex / BoardSize;
        int col = spaceIndex % BoardSize;

        for (int i = 0; i < CombatRules.AdjacentDirections.Length; i++)
        {
            CombatRules.AdjacentDirection dir = CombatRules.AdjacentDirections[i];
            int adjIndex = GetSpaceIndex(row + dir.RowDelta, col + dir.ColumnDelta);
            if (adjIndex < 0 || !IsOccupied[adjIndex] || OccupantOwner[adjIndex] == mover)
            {
                continue;
            }

            int atk = GetEffectiveStrength(spaceIndex, placedTile, dir.AttackingSide);
            int def = GetEffectiveStrength(adjIndex, OccupantTile[adjIndex], dir.DefendingSide);

            if (CombatRules.DoesCapture(atk, def))
            {
                OccupantOwner[adjIndex] = mover;
                undo.AddCapturedSpace(adjIndex);

                if (mover == PlayerId.Player2)
                {
                    AIPlacedScore++;
                    HumanPlacedScore--;
                }
                else
                {
                    HumanPlacedScore++;
                    AIPlacedScore--;
                }
            }
        }
    }

    public void UndoMove(in AIUndoRecord undo)
    {
        PlayerId previousDefender = undo.Mover == PlayerId.Player2
            ? PlayerId.Player1
            : PlayerId.Player2;

        for (int i = 0; i < undo.CapturedCount; i++)
        {
            int capturedSpace = undo.GetCapturedSpace(i);
            OccupantOwner[capturedSpace] = previousDefender;

            if (undo.Mover == PlayerId.Player2)
            {
                AIPlacedScore--;
                HumanPlacedScore++;
            }
            else
            {
                HumanPlacedScore--;
                AIPlacedScore++;
            }
        }

        IsOccupied[undo.SpaceIndex] = false;
        EmptyCount++;

        if (undo.Mover == PlayerId.Player2)
        {
            AIHandUsed[undo.TileOrProfileIndex] = false;
            AIHandRemaining++;
            AIPlacedScore--;
        }
        else
        {
            OpponentRemainingCount++;
            HumanPlacedScore--;
        }
    }

    /// <summary>
    /// Generates representative opponent tile profiles using only public configuration rules
    /// (side strength bounds, total tick bounds, and the 3 tick colors).
    /// </summary>
    private static AITileData[] BuildEstimatedOpponentProfiles(
        int minSide,
        int maxSide,
        int minTotal,
        int maxTotal)
    {
        int clampedMinTotal = Math.Max(minSide * 4, minTotal);
        int clampedMaxTotal = Math.Min(maxSide * 4, maxTotal);
        int avgTotal = (clampedMinTotal + clampedMaxTotal + 1) / 2;

        // Three representative profiles spanning directional focus & all 3 tick colors
        // so opponent lookahead models boost-matching and directional capture threats fairly.
        return new AITileData[]
        {
            DistributeStrengths(avgTotal, minSide, maxSide, 0, TickColor.Red),
            DistributeStrengths(avgTotal, minSide, maxSide, 1, TickColor.LightBlue),
            DistributeStrengths(avgTotal, minSide, maxSide, 2, TickColor.Yellow)
        };
    }

    private static AITileData DistributeStrengths(
        int totalTicks,
        int minSide,
        int maxSide,
        int variant,
        TickColor color)
    {
        int[] sides = { minSide, minSide, minSide, minSide };
        int remaining = Math.Max(0, totalTicks - (minSide * 4));

        // Variant 0: balanced; Variant 1: stronger Top/Right; Variant 2: stronger Bottom/Left.
        int[] priorityOrder;
        switch (variant)
        {
            case 1:
                priorityOrder = new[] { 0, 1, 2, 3 };
                break;
            case 2:
                priorityOrder = new[] { 2, 3, 0, 1 };
                break;
            default:
                priorityOrder = new[] { 0, 2, 1, 3 };
                break;
        }

        // First pass: distribute evenly to get a realistic baseline.
        while (remaining > 0)
        {
            bool addedAny = false;
            for (int i = 0; i < 4 && remaining > 0; i++)
            {
                int sideIdx = priorityOrder[i];
                if (sides[sideIdx] < maxSide)
                {
                    sides[sideIdx]++;
                    remaining--;
                    addedAny = true;
                }
            }

            if (!addedAny)
            {
                break;
            }
        }

        // For directional variants (1 & 2), shift 1 tick from weaker pair to stronger pair if within bounds.
        if (variant == 1 || variant == 2)
        {
            int strongA = priorityOrder[0];
            int strongB = priorityOrder[1];
            int weakA = priorityOrder[2];
            int weakB = priorityOrder[3];

            if (sides[strongA] < maxSide && sides[weakA] > minSide)
            {
                sides[strongA]++;
                sides[weakA]--;
            }

            if (sides[strongB] < maxSide && sides[weakB] > minSide)
            {
                sides[strongB]++;
                sides[weakB]--;
            }
        }

        return new AITileData(sides[0], sides[1], sides[2], sides[3], color);
    }
}
