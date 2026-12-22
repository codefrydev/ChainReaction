namespace ChainReaction.Tests;

internal static class Simulation
{
    public static MatchState Play(MatchState m, Random rng, string humanPlaysLike = "Medium", int maxMoves = 5000)
    {
        while (!m.IsOver && m.SoloHuman is not { IsEliminated: true } && m.TotalMoves < maxMoves)
        {
            var p = m.Current;
            var skill = p.IsBot ? p.BotDifficulty : humanPlaysLike;
            m.PlayTurn(BotEngine.FindBestMove(m.Grid, m.Rows, m.Columns, p, skill, rng)!);
        }
        return m;
    }
}
