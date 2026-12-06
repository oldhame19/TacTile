
using TMPro;
using UnityEngine;

public class ScoreboardUI : MonoBehaviour
{
    [Header("Player 1 UI")]
    [SerializeField] private TMP_Text player1NameText;
    [SerializeField] private TMP_Text player1ScoreText;

    [Header("Player 2 UI")]
    [SerializeField] private TMP_Text player2NameText;
    [SerializeField] private TMP_Text player2ScoreText;

    [Header("AI Turn Status UI")]
    [SerializeField] private TMP_Text turnStatusText;

    [Header("Active Player Highlight")]
    [SerializeField]
    private Color activePlayerColor =
        new Color(1f, 0.8f, 0.2f);

    [SerializeField]
    private Color inactivePlayerColor =
        Color.white;

    private int lastPlayer1Score = -1;
    private int lastPlayer2Score = -1;

    private PlayerId lastActivePlayer;
    private bool hasCachedActivePlayer;

    private readonly struct LayoutCandidate
    {
        public readonly Vector2 Anchor;
        public readonly Vector2 AnchoredPosition;
        public readonly float Scale;

        public LayoutCandidate(Vector2 anchor, Vector2 anchoredPosition, float scale)
        {
            Anchor = anchor;
            AnchoredPosition = anchoredPosition;
            Scale = scale;
        }
    }

    private static readonly LayoutCandidate DefaultLayout =
        new LayoutCandidate(new Vector2(1f, 0.5f), new Vector2(-215f, 0f), 1f);

    private static readonly LayoutCandidate[] LandscapeCandidates =
    {
        DefaultLayout,
        new LayoutCandidate(new Vector2(1f, 0.5f), new Vector2(-109f, 0f), 1f),
        new LayoutCandidate(new Vector2(1f, 0.5f), new Vector2(-96.25f, 0f), 0.85f),
        new LayoutCandidate(new Vector2(1f, 0.5f), new Vector2(-87.75f, 0f), 0.75f),
        new LayoutCandidate(new Vector2(1f, 1f), new Vector2(-100.5f, -109.5f), 0.90f),
        new LayoutCandidate(new Vector2(1f, 1f), new Vector2(-92f, -100f), 0.80f),
        new LayoutCandidate(new Vector2(1f, 1f), new Vector2(-87.75f, -95.25f), 0.75f),
        new LayoutCandidate(new Vector2(0.5f, 1f), new Vector2(0f, -105.5f), 0.90f),
        new LayoutCandidate(new Vector2(0.5f, 1f), new Vector2(0f, -96f), 0.80f),
        new LayoutCandidate(new Vector2(0.5f, 1f), new Vector2(0f, -91.25f), 0.75f),
        new LayoutCandidate(new Vector2(1f, 0f), new Vector2(-96.25f, 104.75f), 0.85f),
        new LayoutCandidate(new Vector2(0.5f, 0f), new Vector2(0f, 91.25f), 0.75f)
    };

    private static readonly LayoutCandidate[] PortraitCandidates =
    {
        new LayoutCandidate(new Vector2(0.5f, 1f), new Vector2(0f, -110.25f), 0.95f),
        new LayoutCandidate(new Vector2(0.5f, 1f), new Vector2(0f, -100.75f), 0.85f),
        new LayoutCandidate(new Vector2(0.5f, 1f), new Vector2(0f, -91.25f), 0.75f),
        new LayoutCandidate(new Vector2(1f, 1f), new Vector2(-100.5f, -109.5f), 0.90f),
        new LayoutCandidate(new Vector2(1f, 1f), new Vector2(-92f, -100f), 0.80f),
        new LayoutCandidate(new Vector2(1f, 1f), new Vector2(-87.75f, -95.25f), 0.75f),
        new LayoutCandidate(new Vector2(1f, 0.5f), new Vector2(-96.25f, 0f), 0.85f),
        new LayoutCandidate(new Vector2(1f, 0.5f), new Vector2(-87.75f, 0f), 0.75f),
        new LayoutCandidate(new Vector2(0.5f, 0f), new Vector2(0f, 100.75f), 0.85f),
        new LayoutCandidate(new Vector2(0.5f, 0f), new Vector2(0f, 91.25f), 0.75f)
    };

    private RectTransform panelRect;
    private Canvas rootCanvas;
    private Transform boardBaseTransform;
    private Renderer boardBaseRenderer;

    private int lastScreenWidth = -1;
    private int lastScreenHeight = -1;
    private float lastScaleFactor = -1f;
    private bool hasEvaluatedWithGameState;

    private void Awake()
    {
        panelRect = GetComponent<RectTransform>();
        Canvas parentCanvas = GetComponentInParent<Canvas>();
        rootCanvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
    }

    private void Update()
    {
        GameDriver driver = GameDriver.Instance;
        GameState state = driver != null ? driver.State : null;

        CheckResponsiveLayout(state);

        if (state == null)
        {
            return;
        }

        int player1Score = 0;
        int player2Score = 0;

        // Count only tiles currently placed on the board.
        // Ownership determines which player's score increases.
        foreach (TileView tile in state.AllTiles)
        {
            if (tile == null || !tile.IsPlaced)
            {
                continue;
            }

            if (tile.Owner == PlayerId.Player1)
            {
                player1Score++;
            }
            else if (tile.Owner == PlayerId.Player2)
            {
                player2Score++;
            }
        }

        // Update the displayed scores only when they change.
        if (player1Score != lastPlayer1Score)
        {
            player1ScoreText.text = player1Score.ToString();
            lastPlayer1Score = player1Score;
        }

        if (player2Score != lastPlayer2Score)
        {
            player2ScoreText.text = player2Score.ToString();
            lastPlayer2Score = player2Score;
        }

        // Update the highlight when the active player changes.
        if (!hasCachedActivePlayer ||
            state.CurrentPlayer != lastActivePlayer)
        {
            UpdateActivePlayerHighlight(state.CurrentPlayer);

            lastActivePlayer = state.CurrentPlayer;
            hasCachedActivePlayer = true;
        }

        UpdateModeAndTurnStatus(driver, state);
    }

    private void UpdateModeAndTurnStatus(GameDriver driver, GameState state)
    {
        bool isVsAI = driver != null && driver.ActiveGameMode == GameMode.PlayerVsAI;

        if (player2NameText != null)
        {
            string expectedName = isVsAI ? "AI" : "Player 2";

            if (player2NameText.text != expectedName)
            {
                player2NameText.text = expectedName;
            }
        }

        if (turnStatusText == null)
        {
            return;
        }

        if (!isVsAI)
        {
            if (turnStatusText.gameObject.activeSelf)
            {
                turnStatusText.gameObject.SetActive(false);
            }
            return;
        }

        if (!turnStatusText.gameObject.activeSelf)
        {
            turnStatusText.gameObject.SetActive(true);
        }

        if (state.IsGameOver)
        {
            turnStatusText.text = "Match Complete";
            turnStatusText.color = inactivePlayerColor;
        }
        else if (driver.IsAITurn || driver.IsAIThinking)
        {
            turnStatusText.text = "AI Thinking...";
            turnStatusText.color = activePlayerColor;
        }
        else
        {
            turnStatusText.text = "Your Turn";
            turnStatusText.color = inactivePlayerColor;
        }
    }

    private void UpdateActivePlayerHighlight(PlayerId activePlayer)
    {
        bool player1IsActive =
            activePlayer == PlayerId.Player1;

        player1NameText.color = player1IsActive
            ? activePlayerColor
            : inactivePlayerColor;

        player2NameText.color = player1IsActive
            ? inactivePlayerColor
            : activePlayerColor;

    }

    private void CheckResponsiveLayout(GameState state)
    {
        if (panelRect == null)
        {
            return;
        }

        int screenW = Screen.width;
        int screenH = Screen.height;
        if (screenW <= 0 || screenH <= 0)
        {
            return;
        }

        float scaleFactor = rootCanvas != null && rootCanvas.scaleFactor > 0f
            ? rootCanvas.scaleFactor
            : 1f;

        bool hasState = state != null && state.BoardSpaces.Count > 0;
        if (screenW == lastScreenWidth &&
            screenH == lastScreenHeight &&
            Mathf.Approximately(scaleFactor, lastScaleFactor) &&
            hasEvaluatedWithGameState == hasState)
        {
            return;
        }

        lastScreenWidth = screenW;
        lastScreenHeight = screenH;
        lastScaleFactor = scaleFactor;
        hasEvaluatedWithGameState = hasState;

        ApplyResponsiveLayout(state, screenW, screenH, scaleFactor);
    }

    private void ApplyResponsiveLayout(
        GameState state,
        int screenW,
        int screenH,
        float scaleFactor)
    {
        float aspect = (float)screenW / screenH;
        Camera cam = Camera.main;

        bool hasBoardRect = false;
        bool hasTopBenchRect = false;
        bool hasBottomBenchRect = false;
        bool hasBoardBaseRect = false;

        Rect boardRect = default;
        Rect topBenchRect = default;
        Rect bottomBenchRect = default;
        Rect boardBaseRect = default;

        if (cam != null)
        {
            if (state != null)
            {
                hasBoardRect = TryComputeBoardScreenRect(cam, state, out boardRect);
                TryComputeBenchScreenRects(
                    cam,
                    state,
                    out hasTopBenchRect,
                    out topBenchRect,
                    out hasBottomBenchRect,
                    out bottomBenchRect
                );
            }

            hasBoardBaseRect = TryComputeBoardBaseScreenRect(cam, out boardBaseRect);
        }

        // Add a small pixel safety padding around gameplay rects so the panel doesn't graze objects.
        float paddingPx = 8f * scaleFactor;
        if (hasBoardRect) boardRect = ExpandRect(boardRect, paddingPx);
        if (hasTopBenchRect) topBenchRect = ExpandRect(topBenchRect, paddingPx);
        if (hasBottomBenchRect) bottomBenchRect = ExpandRect(bottomBenchRect, paddingPx);
        if (hasBoardBaseRect) boardBaseRect = ExpandRect(boardBaseRect, paddingPx * 0.5f);

        LayoutCandidate[] candidates = aspect < 1f
            ? PortraitCandidates
            : LandscapeCandidates;

        LayoutCandidate bestCandidate = DefaultLayout;
        float bestPenalty = float.MaxValue;

        for (int i = 0; i < candidates.Length; i++)
        {
            LayoutCandidate cand = candidates[i];
            Rect candRect = ComputeCandidateScreenRect(cand, screenW, screenH, scaleFactor);

            float outOfBoundsArea = ComputeOutOfBoundsArea(candRect, screenW, screenH);
            float playableOverlap = 0f;
            if (hasBoardRect) playableOverlap += ComputeOverlapArea(candRect, boardRect);
            if (hasTopBenchRect) playableOverlap += ComputeOverlapArea(candRect, topBenchRect);
            if (hasBottomBenchRect) playableOverlap += ComputeOverlapArea(candRect, bottomBenchRect);

            float baseOverlap = hasBoardBaseRect
                ? ComputeOverlapArea(candRect, boardBaseRect)
                : 0f;

            if (outOfBoundsArea <= 0.01f &&
                playableOverlap <= 0.01f &&
                baseOverlap <= 0.01f)
            {
                bestCandidate = cand;
                bestPenalty = 0f;
                break;
            }

            float penalty = (outOfBoundsArea * 2000f) + (playableOverlap * 1000f) + baseOverlap;
            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                bestCandidate = cand;
            }
        }

        panelRect.anchorMin = bestCandidate.Anchor;
        panelRect.anchorMax = bestCandidate.Anchor;
        panelRect.anchoredPosition = bestCandidate.AnchoredPosition;
        panelRect.localScale = new Vector3(
            bestCandidate.Scale,
            bestCandidate.Scale,
            1f
        );
    }

    private Rect ComputeCandidateScreenRect(
        LayoutCandidate cand,
        int screenW,
        int screenH,
        float scaleFactor)
    {
        float refW = screenW / scaleFactor;
        float refH = screenH / scaleFactor;

        Vector2 size = panelRect.sizeDelta;
        Vector2 pivotOffset = new Vector2(
            (0.5f - panelRect.pivot.x) * size.x * cand.Scale,
            (0.5f - panelRect.pivot.y) * size.y * cand.Scale
        );

        float centerRefX = (cand.Anchor.x * refW) + cand.AnchoredPosition.x + pivotOffset.x;
        float centerRefY = (cand.Anchor.y * refH) + cand.AnchoredPosition.y + pivotOffset.y;

        float halfPixelW = size.x * cand.Scale * 0.5f * scaleFactor;
        float halfPixelH = size.y * cand.Scale * 0.5f * scaleFactor;

        float centerPixelX = centerRefX * scaleFactor;
        float centerPixelY = centerRefY * scaleFactor;

        return Rect.MinMaxRect(
            centerPixelX - halfPixelW,
            centerPixelY - halfPixelH,
            centerPixelX + halfPixelW,
            centerPixelY + halfPixelH
        );
    }

    private bool TryComputeBoardBaseScreenRect(Camera cam, out Rect screenRect)
    {
        if (boardBaseTransform == null)
        {
            GameObject baseObj = GameObject.Find("BoardBase");
            if (baseObj != null)
            {
                boardBaseTransform = baseObj.transform;
                boardBaseRenderer = baseObj.GetComponent<Renderer>();
            }
        }

        if (boardBaseRenderer != null)
        {
            return TryProjectBoundsToScreenRect(cam, boardBaseRenderer.bounds, out screenRect);
        }

        if (boardBaseTransform != null)
        {
            Bounds fallbackBounds = new Bounds(
                boardBaseTransform.position,
                boardBaseTransform.lossyScale
            );
            return TryProjectBoundsToScreenRect(cam, fallbackBounds, out screenRect);
        }

        screenRect = default;
        return false;
    }

    private static bool TryComputeBoardScreenRect(
        Camera cam,
        GameState state,
        out Rect screenRect)
    {
        bool initialized = false;
        Bounds combined = default;

        for (int i = 0; i < state.BoardSpaces.Count; i++)
        {
            BoardSpace space = state.BoardSpaces[i];
            if (space == null)
            {
                continue;
            }

            Renderer r = space.GetComponent<Renderer>();
            Bounds b = r != null
                ? r.bounds
                : new Bounds(space.transform.position, new Vector3(1.9f, 0.1f, 1.9f));

            if (!initialized)
            {
                combined = b;
                initialized = true;
            }
            else
            {
                combined.Encapsulate(b);
            }
        }

        if (!initialized)
        {
            screenRect = default;
            return false;
        }

        return TryProjectBoundsToScreenRect(cam, combined, out screenRect);
    }

    private static void TryComputeBenchScreenRects(
        Camera cam,
        GameState state,
        out bool hasTopRect,
        out Rect topRect,
        out bool hasBottomRect,
        out Rect bottomRect)
    {
        bool topInit = false;
        bool bottomInit = false;
        Bounds topBounds = default;
        Bounds bottomBounds = default;

        for (int i = 0; i < state.AllTiles.Count; i++)
        {
            TileView tile = state.AllTiles[i];
            if (tile == null || tile.IsPlaced)
            {
                continue;
            }

            Renderer r = tile.GetComponent<Renderer>();
            Bounds b = r != null
                ? r.bounds
                : new Bounds(tile.transform.position, new Vector3(1.6f, 0.25f, 1.6f));

            if (tile.transform.position.z >= 0f)
            {
                if (!topInit)
                {
                    topBounds = b;
                    topInit = true;
                }
                else
                {
                    topBounds.Encapsulate(b);
                }
            }
            else
            {
                if (!bottomInit)
                {
                    bottomBounds = b;
                    bottomInit = true;
                }
                else
                {
                    bottomBounds.Encapsulate(b);
                }
            }
        }

        topRect = default;
        bottomRect = default;
        hasTopRect = topInit && TryProjectBoundsToScreenRect(cam, topBounds, out topRect);
        hasBottomRect = bottomInit && TryProjectBoundsToScreenRect(cam, bottomBounds, out bottomRect);
    }

    private static bool TryProjectBoundsToScreenRect(
        Camera cam,
        Bounds bounds,
        out Rect screenRect)
    {
        Vector3 min = bounds.min;
        Vector3 max = bounds.max;

        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minY = float.MaxValue;
        float maxY = float.MinValue;
        bool anyInFront = false;

        for (int ix = 0; ix < 2; ix++)
        {
            float x = ix == 0 ? min.x : max.x;
            for (int iy = 0; iy < 2; iy++)
            {
                float y = iy == 0 ? min.y : max.y;
                for (int iz = 0; iz < 2; iz++)
                {
                    float z = iz == 0 ? min.z : max.z;
                    Vector3 sp = cam.WorldToScreenPoint(new Vector3(x, y, z));
                    if (sp.z > 0f)
                    {
                        anyInFront = true;
                        if (sp.x < minX) minX = sp.x;
                        if (sp.x > maxX) maxX = sp.x;
                        if (sp.y < minY) minY = sp.y;
                        if (sp.y > maxY) maxY = sp.y;
                    }
                }
            }
        }

        if (!anyInFront)
        {
            screenRect = default;
            return false;
        }

        screenRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
        return true;
    }

    private static Rect ExpandRect(Rect rect, float margin)
    {
        return Rect.MinMaxRect(
            rect.xMin - margin,
            rect.yMin - margin,
            rect.xMax + margin,
            rect.yMax + margin
        );
    }

    private static float ComputeOverlapArea(Rect a, Rect b)
    {
        float xMin = Mathf.Max(a.xMin, b.xMin);
        float xMax = Mathf.Min(a.xMax, b.xMax);
        if (xMax <= xMin)
        {
            return 0f;
        }

        float yMin = Mathf.Max(a.yMin, b.yMin);
        float yMax = Mathf.Min(a.yMax, b.yMax);
        if (yMax <= yMin)
        {
            return 0f;
        }

        return (xMax - xMin) * (yMax - yMin);
    }

    private static float ComputeOutOfBoundsArea(Rect rect, int screenW, int screenH)
    {
        float totalArea = rect.width * rect.height;
        Rect screenRect = new Rect(0f, 0f, screenW, screenH);
        float insideArea = ComputeOverlapArea(rect, screenRect);
        return Mathf.Max(0f, totalArea - insideArea);
    }
}
