using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Controls AI turn execution on Player 2's turn in Player vs AI mode.
/// Runs search on pure-C# snapshots off the main thread and executes moves on the Unity main thread.
/// </summary>
public class AIController : MonoBehaviour
{
    private Coroutine activeTurnCoroutine;
    private CancellationTokenSource cancellationTokenSource;

    public bool IsThinking { get; private set; }

    public void BeginTurn(GameDriver driver, GameState state, GameBalanceConfig config)
    {
        CancelTurn();

        if (driver == null || state == null || config == null)
        {
            return;
        }

        if (config.gameMode != GameMode.PlayerVsAI ||
            state.IsGameOver ||
            state.CurrentPlayer != PlayerId.Player2)
        {
            return;
        }

        // Build snapshot strictly on the main thread before starting background work.
        AIBoardState snapshot = AIBoardState.FromGameState(
            state,
            config,
            out TileView[] aiTileMap,
            out BoardSpace[] spaceMap
        );

        if (snapshot.IsGameOver || snapshot.AIHandRemaining <= 0 || snapshot.EmptyCount <= 0)
        {
            return;
        }

        IAIOpponent opponent = CreateOpponent(config, snapshot.BoardSize);
        cancellationTokenSource = new CancellationTokenSource();
        activeTurnCoroutine = StartCoroutine(ExecuteTurnRoutine(
            driver,
            snapshot,
            aiTileMap,
            spaceMap,
            opponent,
            Mathf.Max(0f, config.aiThinkDelaySeconds),
            cancellationTokenSource
        ));
    }

    public void CancelTurn()
    {
        if (activeTurnCoroutine != null)
        {
            StopCoroutine(activeTurnCoroutine);
            activeTurnCoroutine = null;
        }

        if (cancellationTokenSource != null)
        {
            if (!cancellationTokenSource.IsCancellationRequested)
            {
                cancellationTokenSource.Cancel();
            }

            cancellationTokenSource.Dispose();
            cancellationTokenSource = null;
        }

        IsThinking = false;
    }

    private void OnDisable()
    {
        CancelTurn();
    }

    private void OnDestroy()
    {
        CancelTurn();
    }

    private static IAIOpponent CreateOpponent(GameBalanceConfig config, int boardSize)
    {
        switch (config.aiDifficulty)
        {
            case AIDifficulty.Medium:
                return new MediumAI();

            case AIDifficulty.Hard:
                return new HardAI(
                    config.GetHardSearchDepth(boardSize),
                    config.GetHardCandidateMoveLimit(boardSize),
                    config.hardMaxSearchMilliseconds
                );

            case AIDifficulty.Easy:
            default:
                return new EasyAI();
        }
    }

    private IEnumerator ExecuteTurnRoutine(
        GameDriver driver,
        AIBoardState snapshot,
        TileView[] aiTileMap,
        BoardSpace[] spaceMap,
        IAIOpponent opponent,
        float thinkDelaySeconds,
        CancellationTokenSource turnCts)
    {
        IsThinking = true;
        CancellationToken token = turnCts.Token;

        AIMoveSelection selection = AIMoveSelection.Invalid;

#if UNITY_WEBGL && !UNITY_EDITOR
        // WebGL does not support background worker threads.
        if (thinkDelaySeconds > 0f)
        {
            yield return new WaitForSeconds(thinkDelaySeconds);
        }
        else
        {
            yield return null;
        }

        if (!token.IsCancellationRequested)
        {
            selection = opponent.ChooseMove(snapshot, token);
        }
#else
        Task<AIMoveSelection> searchTask = Task.Run(() => opponent.ChooseMove(snapshot, token), token);

        if (thinkDelaySeconds > 0f)
        {
            yield return new WaitForSeconds(thinkDelaySeconds);
        }
        else
        {
            yield return null;
        }

        while (!searchTask.IsCompleted)
        {
            if (token.IsCancellationRequested)
            {
                IsThinking = false;
                activeTurnCoroutine = null;
                yield break;
            }

            yield return null;
        }

        if (!token.IsCancellationRequested && !searchTask.IsFaulted && !searchTask.IsCanceled)
        {
            selection = searchTask.Result;
        }
        else if (searchTask.IsFaulted && searchTask.Exception != null)
        {
            Debug.LogError($"[AIController] AI search faulted: {searchTask.Exception.GetBaseException()}");
        }
#endif

        IsThinking = false;
        activeTurnCoroutine = null;

        if (token.IsCancellationRequested ||
            driver == null ||
            driver.State == null ||
            driver.State.IsGameOver ||
            driver.State.CurrentPlayer != PlayerId.Player2)
        {
            yield break;
        }

        AIMove resolvedMove = ResolveMoveOnMainThread(selection, aiTileMap, spaceMap, driver.State);
        if (!resolvedMove.IsValid)
        {
            Debug.LogWarning("[AIController] No legal AI move available.");
            yield break;
        }

        driver.TryExecuteAIMove(resolvedMove.Tile, resolvedMove.Space);
    }

    private static AIMove ResolveMoveOnMainThread(
        AIMoveSelection selection,
        TileView[] aiTileMap,
        BoardSpace[] spaceMap,
        GameState state)
    {
        if (selection.IsValid &&
            selection.TileIndex < aiTileMap.Length &&
            selection.SpaceIndex < spaceMap.Length)
        {
            TileView tile = aiTileMap[selection.TileIndex];
            BoardSpace space = spaceMap[selection.SpaceIndex];

            if (tile != null &&
                !tile.IsPlaced &&
                tile.Owner == PlayerId.Player2 &&
                space != null &&
                !space.IsOccupied)
            {
                return new AIMove(tile, space);
            }
        }

        // Defensive fallback: pick first legal tile and empty space if snapshot selection was invalid.
        var availableTiles = state.GetPlayerTiles(PlayerId.Player2);
        var emptySpaces = state.GetEmptySpaces();
        if (availableTiles.Count > 0 && emptySpaces.Count > 0)
        {
            return new AIMove(availableTiles[0], emptySpaces[0]);
        }

        return default;
    }
}
