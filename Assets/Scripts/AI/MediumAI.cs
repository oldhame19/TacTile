using System;
using System.Threading;

/// <summary>
/// Medium AI: 2-ply greedy lookahead.
/// Simulates every legal AI move followed by the opponent's best estimated response
/// (using public-rule estimated opponent tile profiles, never hidden opponent tiles).
/// </summary>
public sealed class MediumAI : IAIOpponent
{
    private readonly Random rng = new Random();

    public AIMoveSelection ChooseMove(AIBoardState state, CancellationToken cancellationToken)
    {
        if (state == null || state.IsGameOver)
        {
            return AIMoveSelection.Invalid;
        }

        int maxAiMoves = state.AIHand.Length * state.SpaceCount;
        int maxOppMoves = state.EstimatedOpponentProfiles.Length * state.SpaceCount;
        if (maxAiMoves <= 0)
        {
            return AIMoveSelection.Invalid;
        }

        AIMoveEvaluator.ScoredCandidate[] aiMoves = new AIMoveEvaluator.ScoredCandidate[maxAiMoves];
        AIMoveEvaluator.ScoredCandidate[] oppMoves = new AIMoveEvaluator.ScoredCandidate[Math.Max(1, maxOppMoves)];

        int aiMoveCount = AIMoveEvaluator.GenerateOrderedMoves(state, PlayerId.Player2, aiMoves);
        if (aiMoveCount == 0)
        {
            return AIMoveSelection.Invalid;
        }

        float bestValue = float.NegativeInfinity;
        int bestTileIndex = aiMoves[0].TileOrProfileIndex;
        int bestSpaceIndex = aiMoves[0].SpaceIndex;
        int tieCount = 0;

        for (int i = 0; i < aiMoveCount; i++)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            AIMoveEvaluator.ScoredCandidate move = aiMoves[i];
            state.ApplyMove(PlayerId.Player2, move.TileOrProfileIndex, move.SpaceIndex, out AIUndoRecord aiUndo);

            float moveValue;
            if (state.IsGameOver || state.OpponentRemainingCount <= 0)
            {
                moveValue = AIMoveEvaluator.EvaluateBoard(state);
            }
            else
            {
                // Ply 2: assume opponent picks the strongest response among estimated profiles.
                int oppMoveCount = AIMoveEvaluator.GenerateOrderedMoves(state, PlayerId.Player1, oppMoves);
                if (oppMoveCount == 0)
                {
                    moveValue = AIMoveEvaluator.EvaluateBoard(state);
                }
                else
                {
                    float worstForAi = float.PositiveInfinity;
                    for (int j = 0; j < oppMoveCount; j++)
                    {
                        if (cancellationToken.IsCancellationRequested)
                        {
                            break;
                        }

                        AIMoveEvaluator.ScoredCandidate oppMove = oppMoves[j];
                        state.ApplyMove(PlayerId.Player1, oppMove.TileOrProfileIndex, oppMove.SpaceIndex, out AIUndoRecord oppUndo);
                        float score = AIMoveEvaluator.EvaluateBoard(state);
                        state.UndoMove(oppUndo);

                        if (score < worstForAi)
                        {
                            worstForAi = score;
                        }
                    }

                    moveValue = worstForAi;
                }
            }

            state.UndoMove(aiUndo);

            // Slight tactical tie-breaker so equally safe 2-ply moves still favor boosts/efficiency.
            float totalScore = moveValue + (move.OrderScore * 0.05f);

            const float tieEpsilon = 0.01f;
            if (totalScore > bestValue + tieEpsilon)
            {
                bestValue = totalScore;
                bestTileIndex = move.TileOrProfileIndex;
                bestSpaceIndex = move.SpaceIndex;
                tieCount = 1;
            }
            else if (Math.Abs(totalScore - bestValue) <= tieEpsilon)
            {
                tieCount++;
                if (rng.Next(0, tieCount) == 0)
                {
                    bestTileIndex = move.TileOrProfileIndex;
                    bestSpaceIndex = move.SpaceIndex;
                }
            }
        }

        return new AIMoveSelection(bestTileIndex, bestSpaceIndex, bestValue);
    }
}
