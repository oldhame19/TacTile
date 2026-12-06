/// <summary>
/// Thread-safe value representation of a simulated AI move using snapshot indices.
/// </summary>
public readonly struct AIMoveSelection
{
    public readonly int TileIndex;
    public readonly int SpaceIndex;
    public readonly float Score;

    public AIMoveSelection(int tileIndex, int spaceIndex, float score = 0f)
    {
        TileIndex = tileIndex;
        SpaceIndex = spaceIndex;
        Score = score;
    }

    public bool IsValid => TileIndex >= 0 && SpaceIndex >= 0;

    public static AIMoveSelection Invalid => new AIMoveSelection(-1, -1, float.NegativeInfinity);
}

/// <summary>
/// Main-thread resolved AI move referencing live Unity objects.
/// </summary>
public readonly struct AIMove
{
    public readonly TileView Tile;
    public readonly BoardSpace Space;

    public AIMove(TileView tile, BoardSpace space)
    {
        Tile = tile;
        Space = space;
    }

    public bool IsValid => Tile != null && Space != null;
}
