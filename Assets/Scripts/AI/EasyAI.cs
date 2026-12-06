using System;
using System.Threading;

/// <summary>
/// Easy AI: evaluates all legal (tile, space) pairs with a simple heuristic
/// and randomly picks among reasonably good candidates so it plays naturally without being optimal.
/// </summary>
public sealed class EasyAI : IAIOpponent
{
    private readonly Random rng = new Random();

    public AIMoveSelection ChooseMove(AIBoardState state, CancellationToken cancellationToken)
    {
        if (state == null || state.IsGameOver)
        {
            return AIMoveSelection.Invalid;
        }

        int maxMoves = state.AIHand.Length * state.SpaceCount;
        if (maxMoves <= 0)
        {
            return AIMoveSelection.Invalid;
        }

        AIMoveEvaluator.ScoredCandidate[] candidates = new AIMoveEvaluator.ScoredCandidate[maxMoves];
        int moveCount = AIMoveEvaluator.GenerateOrderedMoves(state, PlayerId.Player2, candidates);
        if (moveCount == 0 || cancellationToken.IsCancellationRequested)
        {
            return AIMoveSelection.Invalid;
        }

        float bestScore = candidates[0].OrderScore;
        const float reasonableScoreBand = 55f;
        int minPoolSize = Math.Min(moveCount, 3);
        int maxPoolSize = Math.Min(moveCount, Math.Max(minPoolSize, moveCount / 4));

        int poolCount = 0;
        for (int i = 0; i < moveCount && poolCount < maxPoolSize; i++)
        {
            if (i < minPoolSize || candidates[i].OrderScore >= bestScore - reasonableScoreBand)
            {
                poolCount++;
            }
            else
            {
                break;
            }
        }

        int chosenIndex = rng.Next(0, Math.Max(1, poolCount));
        AIMoveEvaluator.ScoredCandidate chosen = candidates[chosenIndex];
        return new AIMoveSelection(chosen.TileOrProfileIndex, chosen.SpaceIndex, chosen.OrderScore);
    }
}
