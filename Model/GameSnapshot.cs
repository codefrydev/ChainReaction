namespace ChainReaction.Model
{
    /// <summary>Everything needed to put a match back to an earlier point (Undo and Rewind).</summary>
    public sealed record GameSnapshot(
        List<List<Cell>> Grid,
        List<string> LiveNames,
        List<string> EliminatedNames,
        Dictionary<string, int> MovesMade,
        HashSet<string> Played,
        int CurrentIndex,
        int TotalMoves,
        int Round,
        int BiggestChain);
}
