using ChainReaction.Model;

namespace ChainReaction.Services
{
    /// <summary>Carries the chosen match from the Home page to the game page.</summary>
    public class GameSession
    {
        public MatchDefinition? Match { get; set; }
    }
}
