using System;
using System.Diagnostics;
using System.Threading;

/// <summary>
/// Hard AI: Iterative-deepening Minimax with Alpha-Beta Pruning, move ordering,
/// configurable per-board search depth and candidate-move limits, and time-budget safeguard.
/// </summary>
public sealed class HardAI : IAIOpponent
{
    private readonly int maxDepth;
    private readonly int candidateMoveLimit;
    private readonly int maxSearchMilliseconds;

    private Stopwatch stopwatch;
    private CancellationToken cancellationToken;
    private bool searchAborted;
    private int visitedNodes;

    public HardAI(int maxDepth, int candidateMoveLimit, int maxSearchMilliseconds)
    {
        this.maxDepth = Math.Max(1, maxDepth);
        this.candidateMoveLimit = Math.Max(0, candidateMoveLimit);
        this.maxSearchMilliseconds = Math.Max(100, maxSearchMilliseconds);
    }

    public AIMoveSelection ChooseMove(AIBoardState state, CancellationToken token)
    {
        if (state == null || state.IsGameOver)
        {
            return AIMoveSelection.Invalid;
        }

        cancellationToken = token;
        searchAborted = false;
        visitedNodes = 0;
        stopwatch = Stopwatch.StartNew();

        int maxMovesPerPly = Math.Max(
            state.AIHand.Length * state.SpaceCount,
            state.EstimatedOpponentProfiles.Length * state.SpaceCount
        );
        if (maxMovesPerPly <= 0)
        {
            return AIMoveSelection.Invalid;
        }

        // Pre-allocate scratch move buffers once per search (zero per-node allocations).
        AIMoveEvaluator.ScoredCandidate[][] depthBuffers = new AIMoveEvaluator.ScoredCandidate[maxDepth + 1][];
        for (int d = 0; d <= maxDepth; d++)
        {
            depthBuffers[d] = new AIMoveEvaluator.ScoredCandidate[maxMovesPerPly];
        }

        int rootCount = AIMoveEvaluator.GenerateOrderedMoves(
            state,
            PlayerId.Player2,
            depthBuffers[0],
            candidateMoveLimit
        );

        if (rootCount == 0)
        {
            return AIMoveSelection.Invalid;
        }

        // Fallback to the top ordered move at depth 0 in case cancellation happens immediately.
        AIMoveSelection bestOverall = new AIMoveSelection(
            depthBuffers[0][0].TileOrProfileIndex,
            depthBuffers[0][0].SpaceIndex,
            depthBuffers[0][0].OrderScore
        );

        // Iterative deepening from depth 1 up to maxDepth:
        // - Always guarantees a completed shallower search result if the time budget expires.
        // - Improves root move ordering at each deeper iteration for stronger Alpha-Beta cutoffs.
        for (int currentDepth = 1; currentDepth <= maxDepth; currentDepth++)
        {
            AIMoveSelection depthBest = SearchRootAtDepth(
                state,
                currentDepth,
                depthBuffers,
                rootCount,
                bestOverall
            );

            if (searchAborted)
            {
                break;
            }

            if (depthBest.IsValid)
            {
                bestOverall = depthBest;
                PromoteBestRootMove(depthBuffers[0], rootCount, bestOverall);
            }

            // Early exit if a forced win is already found.
            if (bestOverall.Score >= 90000f)
            {
                break;
            }
        }

        stopwatch.Stop();
        return bestOverall;
    }

    private AIMoveSelection SearchRootAtDepth(
        AIBoardState state,
        int targetDepth,
        AIMoveEvaluator.ScoredCandidate[][] depthBuffers,
        int rootCount,
        AIMoveSelection fallback)
    {
        float alpha = float.NegativeInfinity;
        float beta = float.PositiveInfinity;

        float bestScore = float.NegativeInfinity;
        int bestTile = fallback.TileIndex;
        int bestSpace = fallback.SpaceIndex;

        AIMoveEvaluator.ScoredCandidate[] rootMoves = depthBuffers[0];

        for (int i = 0; i < rootCount; i++)
        {
            if (ShouldAbort())
            {
                searchAborted = true;
                return AIMoveSelection.Invalid;
            }

            AIMoveEvaluator.ScoredCandidate move = rootMoves[i];
            state.ApplyMove(PlayerId.Player2, move.TileOrProfileIndex, move.SpaceIndex, out AIUndoRecord undo);

            float value = AlphaBeta(
                state,
                targetDepth - 1,
                1,
                alpha,
                beta,
                maximizingPlayer: false,
                depthBuffers
            );

            state.UndoMove(undo);

            if (searchAborted)
            {
                return AIMoveSelection.Invalid;
            }

            if (value > bestScore)
            {
                bestScore = value;
                bestTile = move.TileOrProfileIndex;
                bestSpace = move.SpaceIndex;
            }

            if (value > alpha)
            {
                alpha = value;
            }
        }

        return new AIMoveSelection(bestTile, bestSpace, bestScore);
    }

    private float AlphaBeta(
        AIBoardState state,
        int remainingDepth,
        int plyIndex,
        float alpha,
        float beta,
        bool maximizingPlayer,
        AIMoveEvaluator.ScoredCandidate[][] depthBuffers)
    {
        if (ShouldAbort())
        {
            searchAborted = true;
            return 0f;
        }

        if (remainingDepth <= 0 || state.IsGameOver)
        {
            return AIMoveEvaluator.EvaluateBoard(state);
        }

        PlayerId mover = maximizingPlayer ? PlayerId.Player2 : PlayerId.Player1;
        if (mover == PlayerId.Player2 && state.AIHandRemaining <= 0)
        {
            return AIMoveEvaluator.EvaluateBoard(state);
        }

        if (mover == PlayerId.Player1 && state.OpponentRemainingCount <= 0)
        {
            return AIMoveEvaluator.EvaluateBoard(state);
        }

        AIMoveEvaluator.ScoredCandidate[] moves = depthBuffers[plyIndex];
        int moveCount = AIMoveEvaluator.GenerateOrderedMoves(
            state,
            mover,
            moves,
            candidateMoveLimit
        );

        if (moveCount == 0)
        {
            return AIMoveEvaluator.EvaluateBoard(state);
        }

        if (maximizingPlayer)
        {
            float maxEval = float.NegativeInfinity;
            for (int i = 0; i < moveCount; i++)
            {
                AIMoveEvaluator.ScoredCandidate move = moves[i];
                state.ApplyMove(PlayerId.Player2, move.TileOrProfileIndex, move.SpaceIndex, out AIUndoRecord undo);

                float eval = AlphaBeta(
                    state,
                    remainingDepth - 1,
                    plyIndex + 1,
                    alpha,
                    beta,
                    maximizingPlayer: false,
                    depthBuffers
                );

                state.UndoMove(undo);

                if (searchAborted)
                {
                    return 0f;
                }

                if (eval > maxEval)
                {
                    maxEval = eval;
                }

                if (eval > alpha)
                {
                    alpha = eval;
                }

                if (beta <= alpha)
                {
                    break;
                }
            }

            return maxEval;
        }
        else
        {
            float minEval = float.PositiveInfinity;
            for (int i = 0; i < moveCount; i++)
            {
                AIMoveEvaluator.ScoredCandidate move = moves[i];
                state.ApplyMove(PlayerId.Player1, move.TileOrProfileIndex, move.SpaceIndex, out AIUndoRecord undo);

                float eval = AlphaBeta(
                    state,
                    remainingDepth - 1,
                    plyIndex + 1,
                    alpha,
                    beta,
                    maximizingPlayer: true,
                    depthBuffers
                );

                state.UndoMove(undo);

                if (searchAborted)
                {
                    return 0f;
                }

                if (eval < minEval)
                {
                    minEval = eval;
                }

                if (eval < beta)
                {
                    beta = eval;
                }

                if (beta <= alpha)
                {
                    break;
                }
            }

            return minEval;
        }
    }

    private bool ShouldAbort()
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return true;
        }

        // Check Stopwatch periodically to keep overhead minimal.
        if ((++visitedNodes & 255) == 0 && stopwatch.ElapsedMilliseconds >= maxSearchMilliseconds)
        {
            return true;
        }

        return false;
    }

    private static void PromoteBestRootMove(
        AIMoveEvaluator.ScoredCandidate[] rootMoves,
        int rootCount,
        AIMoveSelection best)
    {
        for (int i = 1; i < rootCount; i++)
        {
            if (rootMoves[i].TileOrProfileIndex == best.TileIndex &&
                rootMoves[i].SpaceIndex == best.SpaceIndex)
            {
                AIMoveEvaluator.ScoredCandidate temp = rootMoves[0];
                rootMoves[0] = rootMoves[i];
                rootMoves[i] = temp;
                break;
            }
        }
    }
}
