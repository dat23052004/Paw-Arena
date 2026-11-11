namespace PawArena.Core.Match
{
    /// <summary>Explains how the authoritative winner was selected.</summary>
    public enum MatchWinReason
    {
        LastStanding,
        LastToFall,
        Draw,
        LastTeamStanding,
        ObjectiveCompleted
    }
}
