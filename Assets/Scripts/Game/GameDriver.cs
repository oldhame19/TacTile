
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(1000)]
public class GameDriver : MonoBehaviour
{
    public static GameDriver Instance { get; private set; }
    public event Action<PlayerId?, int, int> OnGameOver;
    [SerializeField] private GameBalanceConfig balanceConfig;
    [SerializeField] private AIController aiController;

    private GameState state;

    public GameState State
    {
        get { return state; }
    }

    public GameMode ActiveGameMode
    {
        get
        {
            GameBalanceConfig activeConfig = GameConfigManager.GetActiveConfig(balanceConfig);
            return activeConfig != null ? activeConfig.gameMode : GameMode.LocalMultiplayer;
        }
    }

    public AIDifficulty ActiveAIDifficulty
    {
        get
        {
            GameBalanceConfig activeConfig = GameConfigManager.GetActiveConfig(balanceConfig);
            return activeConfig != null ? activeConfig.aiDifficulty : AIDifficulty.Easy;
        }
    }

    public bool IsAITurn =>
        ActiveGameMode == GameMode.PlayerVsAI &&
        state != null &&
        !state.IsGameOver &&
        state.CurrentPlayer == PlayerId.Player2;

    public bool IsAIThinking => aiController != null && aiController.IsThinking;

    private void Awake()
    {
        Instance = this;

        if (aiController == null)
        {
            aiController = GetComponent<AIController>();
        }
    }

    private void Start()
    {
        InitializeGame();
    }

    private void InitializeGame()
    {
        GameConfigManager.GetActiveConfig(balanceConfig);
        state = new GameState();

        BoardSpace[] spaces = FindObjectsOfType<BoardSpace>();
        TileView[] tiles = FindObjectsOfType<TileView>();

        foreach (BoardSpace space in spaces)
        {
            state.BoardSpaces.Add(space);
        }

        foreach (TileView tile in tiles)
        {
            tile.Initialize(tile.Owner, this);
            state.AllTiles.Add(tile);
        }

        Debug.Log("========== GAME INITIALIZED ==========");
        Debug.Log("Board spaces: " + state.BoardSpaces.Count);
        Debug.Log("Total tiles: " + state.AllTiles.Count);
        Debug.Log("Starting player: " + state.CurrentPlayer);

        if (state.BoardSpaces.Count == 0 || state.AllTiles.Count == 0)
        {
            Debug.LogError(
                "Game initialization failed. Check your board and tile prefabs."
            );

            enabled = false;
            return;
        }

        LogCurrentPhase();
        AdvanceAutomaticPhases();
        TryTriggerAITurn();
    }

    public void TrySelectTile(TileView tile)
    {
        if (IsAITurn || IsAIThinking)
        {
            return;
        }

        ExecuteSelectTile(tile);
    }

    public void TryPlaceTile(BoardSpace space)
    {
        if (IsAITurn || IsAIThinking)
        {
            return;
        }

        ExecutePlaceTile(space);
    }

    public bool TryExecuteAIMove(TileView tile, BoardSpace space)
    {
        if (!IsAITurn || tile == null || space == null)
        {
            return false;
        }

        if (!ExecuteSelectTile(tile))
        {
            return false;
        }

        return ExecutePlaceTile(space);
    }

    private bool ExecuteSelectTile(TileView tile)
    {
        if (state == null || state.IsGameOver || tile == null)
        {
            return false;
        }

        // Allow the active player to change their selected tile before
        // placing it. Selection is still restricted to their own
        // unplaced tiles.
        if (state.CurrentPhase == TurnPhase.PlaceTile)
        {
            if (tile.Owner == state.CurrentPlayer && !tile.IsPlaced)
            {
                state.SelectedTile?.SetSelected(false);
                state.SelectedTile = tile;
                state.SelectedTile.SetSelected(true);

                Debug.Log(
                    state.CurrentPlayer + " changed selection to " +
                    tile.name
                );

                // Stay in PlaceTile; the next placement uses this tile.
                LogCurrentPhase();
                return true;
            }

            Debug.Log(
                "Illegal selection: " + tile.name +
                ". Only unplaced tiles belonging to " +
                state.CurrentPlayer + " can be selected."
            );
            return false;
        }

        List<LegalAction> actions =
            LegalMoveGenerator.GetLegalActions(
                state,
                state.CurrentPlayer
            );

        foreach (LegalAction action in actions)
        {
            if (action.Type == GameActionType.SelectTile &&
                action.Tile == tile)
            {
                state.SelectedTile = tile;
                state.SelectedTile.SetSelected(true);

                Debug.Log(
                    state.CurrentPlayer + " selected " + tile.name
                );

                if (TurnStateMachine.Advance(state))
                {
                    LogCurrentPhase();
                }

                return true;
            }
        }

        Debug.Log(
            "Illegal selection: " + tile.name +
            ". Current player: " + state.CurrentPlayer +
            ". Current phase: " + state.CurrentPhase
        );
        return false;
    }

    private bool ExecutePlaceTile(BoardSpace space)
    {
        if (state == null || state.IsGameOver || space == null)
        {
            return false;
        }

        List<LegalAction> actions =
            LegalMoveGenerator.GetLegalActions(
                state,
                state.CurrentPlayer
            );

        foreach (LegalAction action in actions)
        {
            if (action.Type == GameActionType.PlaceTile &&
                action.Space == space)
            {
                TileView placedTile = action.Tile;

                if (!space.TryPlaceTile(placedTile))
                {
                    Debug.LogWarning(
                        "Placement failed: the space is occupied."
                    );

                    return false;
                }

                if (space.TryGetBoostHighlightColor(
                    placedTile,
                    out Color highlightColor))
                {
                    placedTile.SetBoostHighlight(true, highlightColor);
                }
                else
                {
                    placedTile.SetBoostHighlight(false, Color.clear);
                }

                Debug.Log(
                    state.CurrentPlayer + " placed " +
                    placedTile.name + " at [" +
                    space.Row + "," + space.Column + "]"
                );

                // Resolve captures immediately after placement.
                ResolveCaptures(placedTile, space);

                if (state.IsGameOver)
                {
                    HandleGameOver();
                    return true;
                }

                if (TurnStateMachine.Advance(state))
                {
                    LogCurrentPhase();
                    AdvanceAutomaticPhases();
                    TryTriggerAITurn();
                }

                return true;
            }
        }

        Debug.Log(
            "Illegal placement at [" + space.Row + "," +
            space.Column + "]. Current phase: " +
            state.CurrentPhase
        );
        return false;
    }

    private void ResolveCaptures(
        TileView placedTile,
        BoardSpace placedSpace)
    {
        if (placedTile == null || placedSpace == null)
        {
            return;
        }

        for (int i = 0; i < CombatRules.AdjacentDirections.Length; i++)
        {
            CombatRules.AdjacentDirection dir = CombatRules.AdjacentDirections[i];
            CheckAdjacentCapture(
                placedTile,
                placedSpace.Row + dir.RowDelta,
                placedSpace.Column + dir.ColumnDelta,
                dir.AttackingSide,
                dir.DefendingSide
            );
        }
    }

    private void CheckAdjacentCapture(
        TileView attackingTile,
        int targetRow,
        int targetColumn,
        TileSide attackingSide,
        TileSide defendingSide)
    {
        BoardSpace adjacentSpace = state.BoardSpaces.Find(
            candidate =>
                candidate != null &&
                candidate.Row == targetRow &&
                candidate.Column == targetColumn
        );

        // There is no space here, or the space is empty.
        if (adjacentSpace == null ||
            !adjacentSpace.IsOccupied)
        {
            return;
        }

        TileView defendingTile = adjacentSpace.OccupyingTile;

        // Only capture opposing tiles.
        if (defendingTile == null ||
            defendingTile.Owner == attackingTile.Owner)
        {
            return;
        }

        int attackingStrength = GetEffectiveStrength(
            attackingTile,
            attackingSide
        );

        int defendingStrength = GetEffectiveStrength(
            defendingTile,
            defendingSide
        );

        Debug.Log(
            "Comparing " + attackingTile.name + " (" +
            attackingSide + ": " + attackingStrength +
            ") against " + defendingTile.name + " (" +
            defendingSide + ": " + defendingStrength + ")"
        );

        if (CombatRules.DoesCapture(attackingStrength, defendingStrength))
        {
            PlayerId previousOwner = defendingTile.Owner;

            defendingTile.SetOwner(attackingTile.Owner);

            Debug.Log(
                attackingTile.name + " captured " +
                defendingTile.name + " from " +
                previousOwner + ". New owner: " +
                defendingTile.Owner
            );
        }
    }

    private int GetEffectiveStrength(
        TileView tile,
        TileSide side)
    {
        TileGenerator generator =
            tile.GetComponent<TileGenerator>();

        if (generator == null)
        {
            Debug.LogError(
                "Tile is missing TileGenerator: " + tile.name,
                tile
            );

            return 0;
        }

        int baseStrength;

        switch (side)
        {
            case TileSide.Top:
                baseStrength = generator.topStrength;
                break;

            case TileSide.Right:
                baseStrength = generator.rightStrength;
                break;

            case TileSide.Bottom:
                baseStrength = generator.bottomStrength;
                break;

            case TileSide.Left:
                baseStrength = generator.leftStrength;
                break;

            default:
                return 0;
        }

        // A tile receives its boost while occupying a boost space.
        BoardSpace currentSpace = tile.CurrentSpace;

        if (currentSpace == null || !currentSpace.IsBoostSpace)
        {
            return baseStrength;
        }

        GameBalanceConfig activeConfig = GameConfigManager.GetActiveConfig(balanceConfig);
        if (activeConfig == null)
        {
            Debug.LogError("[GameDriver] GameBalanceConfig is not assigned.", this);
            return baseStrength;
        }

        return CombatRules.GetEffectiveStrength(
            baseStrength,
            generator.TileTickColor,
            currentSpace.IsBoostSpace,
            currentSpace.Boost,
            activeConfig.neutralBoostBonus,
            activeConfig.matchingColorBoostBonus
        );
    }

    private void HandleGameOver()
    {
        aiController?.CancelTurn();

        PlayerId? winner = state.GetWinner(out int p1Score, out int p2Score);

        Debug.Log("========== GAME OVER ==========");
        if (winner.HasValue)
        {
            Debug.Log(
                "Winner: " + winner.Value +
                " | Final Score - Player 1: " + p1Score +
                ", Player 2: " + p2Score
            );
        }
        else
        {
            Debug.Log(
                "Match ended in a DRAW | Final Score - Player 1: " +
                p1Score + ", Player 2: " + p2Score
            );
        }
        Debug.Log("===============================");

        OnGameOver?.Invoke(winner, p1Score, p2Score);
    }

    public void RestartMatch()
    {
        aiController?.CancelTurn();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void OnDisable()
    {
        aiController?.CancelTurn();
    }

    private void TryTriggerAITurn()
    {
        if (!IsAITurn || state.CurrentPhase != TurnPhase.SelectTile)
        {
            return;
        }

        if (aiController == null)
        {
            aiController = GetComponent<AIController>();
            if (aiController == null)
            {
                aiController = FindFirstObjectByType<AIController>();
            }
        }

        if (aiController == null)
        {
            Debug.LogError("[GameDriver] PlayerVsAI mode is active, but no AIController was found in the scene.", this);
            return;
        }

        GameBalanceConfig activeConfig = GameConfigManager.GetActiveConfig(balanceConfig);
        aiController.BeginTurn(this, state, activeConfig);
    }

    private void AdvanceAutomaticPhases()
    {
        while (state != null &&
               !state.IsGameOver &&
               (state.CurrentPhase == TurnPhase.BeginTurn ||
                state.CurrentPhase == TurnPhase.EndTurn))
        {
            if (!TurnStateMachine.Advance(state))
            {
                Debug.LogError("Invalid state-machine transition.");
                return;
            }

            LogCurrentPhase();
        }
    }

    private void LogCurrentPhase()
    {
        if (state == null)
        {
            return;
        }

        Debug.Log(
            "========== " + state.CurrentPhase +
            " | Active player: " + state.CurrentPlayer +
            " | Completed turns: " + state.CompletedTurns +
            " =========="
        );

        List<LegalAction> actions =
            LegalMoveGenerator.GetLegalActions(
                state,
                state.CurrentPlayer
            );

        Debug.Log("Legal actions (" + actions.Count + "):");

        if (actions.Count == 0)
        {
            Debug.Log("(No legal actions available.)");
        }

        foreach (LegalAction action in actions)
        {
            Debug.Log("  " + action);
        }
    }
}
