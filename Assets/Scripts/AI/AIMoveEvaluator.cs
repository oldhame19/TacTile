using System;

/// <summary>
/// Thread-safe move and board-state evaluation heuristics for all AI difficulties.
/// </summary>
public static class AIMoveEvaluator
{
    public readonly struct ScoredCandidate
    {
        public readonly int TileOrProfileIndex;
        public readonly int SpaceIndex;
        public readonly float OrderScore;

        public ScoredCandidate(int tileOrProfileIndex, int spaceIndex, float orderScore)
        {
            TileOrProfileIndex = tileOrProfileIndex;
            SpaceIndex = spaceIndex;
            OrderScore = orderScore;
        }
    }

    private const float TerminalWinScore = 100000f;

    /// <summary>
    /// Evaluates the board from Player 2 (AI)'s perspective.
    /// Positive values favor AI; negative values favor Player 1 (Human).
    /// </summary>
    public static float EvaluateBoard(AIBoardState state)
    {
        int scoreDiff = state.AIPlacedScore - state.HumanPlacedScore;
        if (state.IsGameOver)
        {
            if (scoreDiff > 0) return TerminalWinScore + scoreDiff * 1000f;
            if (scoreDiff < 0) return -TerminalWinScore + scoreDiff * 1000f;
            return 0f;
        }

        float evaluation = scoreDiff * 100f;
        int boardSize = state.BoardSize;
        int center = boardSize / 2;
        float expectedOpponentSide = EstimateAverageSideStrength(state);

        // 1. Evaluate placed tiles: boost control, center/positional stability, and edge vulnerability/threats.
        for (int spaceIdx = 0; spaceIdx < state.SpaceCount; spaceIdx++)
        {
            if (!state.IsOccupied[spaceIdx])
            {
                continue;
            }

            PlayerId owner = state.OccupantOwner[spaceIdx];
            float sign = owner == PlayerId.Player2 ? 1f : -1f;
            AITileData tile = state.OccupantTile[spaceIdx];

            int row = spaceIdx / boardSize;
            int col = spaceIdx % boardSize;

            // Strategic positioning (center and near-center control).
            int distFromCenter = Math.Abs(row - center) + Math.Abs(col - center);
            evaluation += sign * Math.Max(0, boardSize - distFromCenter) * 2.5f;

            // Boost space value while occupied.
            if (state.IsBoostSpace[spaceIdx])
            {
                BoostType boost = state.SpaceBoosts[spaceIdx];
                if (boost == BoostType.Neutral)
                {
                    evaluation += sign * (6f + state.NeutralBoostBonus * 8f);
                }
                else if (CombatRules.IsBoostMatchingColor(boost, tile.Color))
                {
                    evaluation += sign * (5f + state.MatchingColorBoostBonus * 7f);
                }
                else
                {
                    // Occupying a non-matching boost space still denies it to the opponent.
                    evaluation += sign * 2f;
                }
            }

            // Edge vulnerability / capture opportunity against empty adjacent spaces.
            int exposedEdges = 0;
            for (int d = 0; d < CombatRules.AdjacentDirections.Length; d++)
            {
                CombatRules.AdjacentDirection dir = CombatRules.AdjacentDirections[d];
                int adjIdx = state.GetSpaceIndex(row + dir.RowDelta, col + dir.ColumnDelta);
                if (adjIdx < 0 || state.IsOccupied[adjIdx])
                {
                    continue;
                }

                exposedEdges++;
                int defStrength = state.GetEffectiveStrength(spaceIdx, tile, dir.AttackingSide);

                float potentialAttackBoost = 0f;
                if (state.IsBoostSpace[adjIdx])
                {
                    potentialAttackBoost = state.SpaceBoosts[adjIdx] == BoostType.Neutral
                        ? state.NeutralBoostBonus
                        : state.MatchingColorBoostBonus * 0.45f;
                }

                float threatMargin = (expectedOpponentSide + 0.75f + potentialAttackBoost) - defStrength;
                if (threatMargin > 0f)
                {
                    // Exposed weak edge: penalty for AI-owned tile, opportunity bonus against Human-owned tile.
                    evaluation -= sign * threatMargin * 7.5f;
                }
                else if (defStrength >= state.MaxSideStrength)
                {
                    evaluation += sign * 3.5f;
                }
            }

            // Corner/board-edge protection: fewer exposed sides means harder to flip.
            evaluation += sign * (4 - exposedEdges) * 1.5f;
        }

        // 2. Evaluate remaining available AI tiles and matching boost opportunities.
        if (state.AIHandRemaining > 0)
        {
            float aiReserveValue = 0f;
            for (int i = 0; i < state.AIHand.Length; i++)
            {
                if (state.AIHandUsed[i])
                {
                    continue;
                }

                AITileData handTile = state.AIHand[i];
                aiReserveValue += handTile.TotalStrength * 0.9f;

                // Small bonus for still holding a color that matches an unoccupied boost space.
                for (int s = 0; s < state.SpaceCount; s++)
                {
                    if (!state.IsOccupied[s] &&
                        state.IsBoostSpace[s] &&
                        CombatRules.IsBoostMatchingColor(state.SpaceBoosts[s], handTile.Color))
                    {
                        aiReserveValue += state.MatchingColorBoostBonus * 2.5f;
                        break;
                    }
                }
            }

            float estimatedOpponentReserve = state.OpponentRemainingCount *
                (((state.MinTotalTicks + state.MaxTotalTicks) * 0.5f) * 0.9f);

            evaluation += (aiReserveValue - estimatedOpponentReserve);
        }

        return evaluation;
    }

    /// <summary>
    /// Fast tactical move scorer used by Easy AI and for move ordering in Medium/Hard AI.
    /// </summary>
    public static float ScoreCandidateMove(
        AIBoardState state,
        PlayerId mover,
        int tileOrProfileIndex,
        int spaceIndex)
    {
        AITileData tile = mover == PlayerId.Player2
            ? state.AIHand[tileOrProfileIndex]
            : state.EstimatedOpponentProfiles[tileOrProfileIndex];

        float score = 0f;

        // 1. Immediate captures are the primary tactical driver.
        int captures = state.CountImmediateCaptures(mover, tile, spaceIndex);
        score += captures * 115f;

        // 2. Boost space value.
        if (state.IsBoostSpace[spaceIndex])
        {
            BoostType boost = state.SpaceBoosts[spaceIndex];
            if (boost == BoostType.Neutral)
            {
                score += 24f + state.NeutralBoostBonus * 14f;
            }
            else if (CombatRules.IsBoostMatchingColor(boost, tile.Color))
            {
                score += 18f + state.MatchingColorBoostBonus * 12f;
            }
            else
            {
                score += 4f;
            }
        }

        // 3. Strategic positioning: center & adjacency.
        int boardSize = state.BoardSize;
        int center = boardSize / 2;
        int row = spaceIndex / boardSize;
        int col = spaceIndex % boardSize;
        int distFromCenter = Math.Abs(row - center) + Math.Abs(col - center);
        score += Math.Max(0, boardSize - distFromCenter) * 4f;

        // 4. Vulnerability on exposed edges after placement.
        float expectedAvgSide = EstimateAverageSideStrength(state);
        for (int d = 0; d < CombatRules.AdjacentDirections.Length; d++)
        {
            CombatRules.AdjacentDirection dir = CombatRules.AdjacentDirections[d];
            int adjIdx = state.GetSpaceIndex(row + dir.RowDelta, col + dir.ColumnDelta);
            if (adjIdx < 0 || state.IsOccupied[adjIdx])
            {
                continue;
            }

            int effectiveDef = state.GetEffectiveStrength(spaceIndex, tile, dir.AttackingSide);
            float adjBoostRisk = state.IsBoostSpace[adjIdx]
                ? (state.SpaceBoosts[adjIdx] == BoostType.Neutral
                    ? state.NeutralBoostBonus
                    : state.MatchingColorBoostBonus * 0.45f)
                : 0f;

            float vulnerability = (expectedAvgSide + 0.5f + adjBoostRisk) - effectiveDef;
            if (vulnerability > 0f)
            {
                score -= vulnerability * 10f;
            }
        }

        // 5. Preserve stronger tiles slightly when tactical value is tied.
        score -= tile.TotalStrength * 0.6f;

        return score;
    }

    /// <summary>
    /// Fills a pre-allocated buffer with legal moves for <paramref name="mover"/>, sorted descending by OrderScore.
    /// </summary>
    public static int GenerateOrderedMoves(
        AIBoardState state,
        PlayerId mover,
        ScoredCandidate[] buffer,
        int maxCandidates = 0)
    {
        int count = 0;

        if (mover == PlayerId.Player2)
        {
            for (int t = 0; t < state.AIHand.Length; t++)
            {
                if (state.AIHandUsed[t])
                {
                    continue;
                }

                for (int s = 0; s < state.SpaceCount; s++)
                {
                    if (state.IsOccupied[s])
                    {
                        continue;
                    }

                    float orderScore = ScoreCandidateMove(state, mover, t, s);
                    if (count < buffer.Length)
                    {
                        buffer[count++] = new ScoredCandidate(t, s, orderScore);
                    }
                }
            }
        }
        else if (state.OpponentRemainingCount > 0)
        {
            for (int p = 0; p < state.EstimatedOpponentProfiles.Length; p++)
            {
                for (int s = 0; s < state.SpaceCount; s++)
                {
                    if (state.IsOccupied[s])
                    {
                        continue;
                    }

                    float orderScore = ScoreCandidateMove(state, mover, p, s);
                    if (count < buffer.Length)
                    {
                        buffer[count++] = new ScoredCandidate(p, s, orderScore);
                    }
                }
            }
        }

        if (count > 1)
        {
            Array.Sort(buffer, 0, count, DescendingComparer.Instance);
        }

        if (maxCandidates > 0 && count > maxCandidates)
        {
            return maxCandidates;
        }

        return count;
    }

    private static float EstimateAverageSideStrength(AIBoardState state)
    {
        float avgTotal = (state.MinTotalTicks + state.MaxTotalTicks) * 0.5f;
        float clampedAvgSide = avgTotal * 0.25f;
        if (clampedAvgSide < state.MinSideStrength) return state.MinSideStrength;
        if (clampedAvgSide > state.MaxSideStrength) return state.MaxSideStrength;
        return clampedAvgSide;
    }

    private sealed class DescendingComparer : System.Collections.Generic.IComparer<ScoredCandidate>
    {
        public static readonly DescendingComparer Instance = new DescendingComparer();

        public int Compare(ScoredCandidate a, ScoredCandidate b)
        {
            return b.OrderScore.CompareTo(a.OrderScore);
        }
    }
}
