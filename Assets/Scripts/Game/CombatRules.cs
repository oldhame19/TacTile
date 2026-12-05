public enum TileSide
{
    Top = 0,
    Right = 1,
    Bottom = 2,
    Left = 3
}

/// <summary>
/// Shared, thread-safe capture and boost rules used by both live gameplay and AI simulations.
/// </summary>
public static class CombatRules
{
    public readonly struct AdjacentDirection
    {
        public readonly int RowDelta;
        public readonly int ColumnDelta;
        public readonly TileSide AttackingSide;
        public readonly TileSide DefendingSide;

        public AdjacentDirection(
            int rowDelta,
            int columnDelta,
            TileSide attackingSide,
            TileSide defendingSide)
        {
            RowDelta = rowDelta;
            ColumnDelta = columnDelta;
            AttackingSide = attackingSide;
            DefendingSide = defendingSide;
        }
    }

    // Order matches original GameDriver.ResolveCaptures: Top, Right, Bottom, Left.
    // Rows increase toward positive Z; columns increase toward positive X.
    public static readonly AdjacentDirection[] AdjacentDirections =
    {
        new AdjacentDirection(1, 0, TileSide.Top, TileSide.Bottom),
        new AdjacentDirection(0, 1, TileSide.Right, TileSide.Left),
        new AdjacentDirection(-1, 0, TileSide.Bottom, TileSide.Top),
        new AdjacentDirection(0, -1, TileSide.Left, TileSide.Right)
    };

    public static bool IsBoostMatchingColor(BoostType boost, TickColor tickColor)
    {
        return (boost == BoostType.Red && tickColor == TickColor.Red) ||
               (boost == BoostType.LightBlue && tickColor == TickColor.LightBlue) ||
               (boost == BoostType.Yellow && tickColor == TickColor.Yellow);
    }

    public static int GetEffectiveStrength(
        int baseStrength,
        TickColor tickColor,
        bool isBoostSpace,
        BoostType boost,
        int neutralBoostBonus,
        int matchingColorBoostBonus)
    {
        if (!isBoostSpace)
        {
            return baseStrength;
        }

        if (boost == BoostType.Neutral)
        {
            return baseStrength + neutralBoostBonus;
        }

        return IsBoostMatchingColor(boost, tickColor)
            ? baseStrength + matchingColorBoostBonus
            : baseStrength;
    }

    public static bool DoesCapture(int attackingStrength, int defendingStrength)
    {
        // Equal strength does not capture.
        return attackingStrength > defendingStrength;
    }
}
