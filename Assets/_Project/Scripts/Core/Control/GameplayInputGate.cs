using System;

namespace PawArena.Core.Control
{
    /// <summary>Shares UI-owned input blocking without coupling gameplay assemblies to concrete views.</summary>
    public static class GameplayInputGate
    {
        /// <summary>Raised when modal UI starts or stops owning local device input.</summary>
        public static event Action<bool> UiBlockChanged;

        /// <summary>Gets whether local gameplay and camera input is currently owned by modal UI.</summary>
        public static bool IsUiBlocked { get; private set; }

        /// <summary>Updates the modal UI input block and notifies active input readers.</summary>
        public static void SetUiBlocked(bool blocked)
        {
            if (IsUiBlocked == blocked)
            {
                return;
            }

            IsUiBlocked = blocked;
            UiBlockChanged?.Invoke(blocked);
        }
    }
}
