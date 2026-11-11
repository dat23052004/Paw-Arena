using PawArena.Gameplay.Match;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Map-specific elimination evaluated for the full roster before anyone is teleported.</summary>
    public interface IArenaEliminationRule
    {
        /// <summary>Returns whether this actor should be eliminated in the current snapshot.</summary>
        bool ShouldEliminate(LocalMatchActor actor, bool outsideBounds);
    }
}
