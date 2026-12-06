using System.Threading;

/// <summary>
/// Common contract for AI difficulty implementations operating on pure-C# board snapshots.
/// </summary>
public interface IAIOpponent
{
    AIMoveSelection ChooseMove(AIBoardState state, CancellationToken cancellationToken);
}
