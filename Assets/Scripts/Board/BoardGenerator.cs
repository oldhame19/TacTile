
using System.Collections.Generic;
using UnityEngine;

public class BoardGenerator : MonoBehaviour
{
    [Header("Board Settings")]
    [SerializeField] private GameObject boardSquarePrefab;
    [SerializeField] private GameBalanceConfig balanceConfig;
    [SerializeField] private Transform boardBase;
   
    [SerializeField] private float squareSpacing = 2f;

    

    private void Start()
    {
        GenerateBoard();
    }

    private void GenerateBoard()
    {
        GameBalanceConfig config = GameConfigManager.GetActiveConfig(balanceConfig);

        if (config == null)
        {
            Debug.LogError("GameBalanceConfig is not assigned.", this);
            return;
        }

        float boardOffset =
            (config.boardSize - 1) * squareSpacing / 2f;

        List<BoardSpace> spaces = new List<BoardSpace>();

        for (int row = 0; row < config.boardSize; row++)
        {
            for (int column = 0; column < config.boardSize; column++)
            {
                float x = column * squareSpacing - boardOffset;
                float z = row * squareSpacing - boardOffset;

                Vector3 position = new Vector3(x, 0.3f, z);

                GameObject square = Instantiate(
                    boardSquarePrefab,
                    position,
                    Quaternion.identity,
                    transform
                );

                square.name = $"Square_{row}_{column}";

                BoardSpace boardSpace =
                    square.GetComponent<BoardSpace>();

                if (boardSpace == null)
                {
                    Debug.LogError(
                        "Board square prefab needs BoardSpace.cs",
                        square
                    );

                    Destroy(square);
                    continue;
                }

                boardSpace.Initialize(row, column);
                spaces.Add(boardSpace);
            }
        }

        AssignBoostSpaces(spaces, config);
        AdaptBoardBase(config);
        AdaptCameraFraming(config);
    }

    private void AssignBoostSpaces(List<BoardSpace> spaces, GameBalanceConfig config)
    {
        if (config.boardSize < 3)
        {
            Debug.LogError(
                "Board must be at least 3x3 for a center boost."
            );

            return;
        }

        int centerRow = config.boardSize / 2;
        int centerColumn = config.boardSize / 2;

        BoardSpace centerSpace = spaces.Find(space =>
            space.Row == centerRow &&
            space.Column == centerColumn
        );

        if (centerSpace == null)
        {
            Debug.LogError("Could not find the center board space.");
            return;
        }

        // The center is always neutral and purple.
        centerSpace.SetBoost(BoostType.Neutral);

        // Exclude the center from the random boost locations.
        List<BoardSpace> availableSpaces =
            spaces.FindAll(space => space != centerSpace);

        // Shuffle the available spaces.
        for (int i = availableSpaces.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);

            BoardSpace temp = availableSpaces[i];
            availableSpaces[i] = availableSpaces[j];
            availableSpaces[j] = temp;
        }

        BoostType[] boostTypes =
        {
            BoostType.Red,
            BoostType.LightBlue,
            BoostType.Yellow
        };

        int requiredSpaces = config.boostsPerColor * boostTypes.Length;

        if (config.boostsPerColor < 0 ||
            availableSpaces.Count < requiredSpaces)
        {
            Debug.LogError(
                "Not enough board spaces for the requested boosts."
            );

            return;
        }

        int index = 0;

        foreach (BoostType boostType in boostTypes)
        {
            for (int i = 0; i < config.boostsPerColor; i++)
            {
                availableSpaces[index].SetBoost(boostType);
                index++;
            }
        }

        Debug.Log(
            "Boost spaces generated. Neutral: 1, Colored: " +
            requiredSpaces
        );
    }

    private void AdaptBoardBase(GameBalanceConfig config)
    {
        if (boardBase == null)
        {
            GameObject boardBaseObject = GameObject.Find("BoardBase");
            if (boardBaseObject != null)
            {
                boardBase = boardBaseObject.transform;
            }
        }

        if (boardBase == null)
        {
            return;
        }

        // Preserve default 5x5 BoardBase dimensions (15 x 0.5 x 11) and scale margins consistently.
        float boardGridSpan = (config.boardSize - 1) * squareSpacing;
        float targetX = boardGridSpan + 7f;
        float targetZ = boardGridSpan + 3f;

        Vector3 currentScale = boardBase.localScale;
        boardBase.localScale = new Vector3(targetX, currentScale.y, targetZ);
    }

    private void AdaptCameraFraming(GameBalanceConfig config)
    {
        Camera cam = Camera.main;
        if (cam == null || cam.fieldOfView <= 0f || cam.aspect <= 0f)
        {
            return;
        }

        TileSpawner tileSpawner = FindFirstObjectByType<TileSpawner>();
        float activeTileSpacing = tileSpawner != null ? tileSpawner.TileSpacing : 2.25f;

        float boardExtentZ = ((config.boardSize - 1) * squareSpacing) / 2f;
        float benchZ = boardExtentZ + TileSpawner.BenchBoardOffset;
        float totalSpanZ = (benchZ * 2f) + 2.4f;

        float boardSpanX = ((config.boardSize - 1) * squareSpacing) + 2f;
        float baseSpanX = boardBase != null ? boardBase.localScale.x : ((config.boardSize - 1) * squareSpacing) + 7f;
        float benchSpanX = ((config.tilesPerPlayer - 1) * activeTileSpacing) + 2.4f;
        float totalSpanX = Mathf.Max(boardSpanX, Mathf.Max(baseSpanX, benchSpanX));

        float halfFovVRad = cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
        float reqYZ = (totalSpanZ * 0.5f) / Mathf.Tan(halfFovVRad);

        float halfFovHRad = Mathf.Atan(cam.aspect * Mathf.Tan(halfFovVRad));
        float reqYX = (totalSpanX * 0.5f) / Mathf.Tan(halfFovHRad);

        float targetY = Mathf.Max(20f, Mathf.Max(reqYZ, reqYX));
        cam.transform.position = new Vector3(0f, targetY, 0f);
    }
}
