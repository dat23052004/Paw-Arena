using PawArena.Core.Audio;
using PawArena.Core.Services;

namespace PawArena.Gameplay.Combat
{
    internal static class CombatAudio
    {
        // Actor sources play outside the music and UI mixer groups.
        public static float Mix
        {
            get
            {
                if (!ServiceRegistry.TryGet<IAudioService>(out var audio))
                    return ServiceRegistry.TryGet<PawArena.Core.Settings.ISettingsService>(out var settings)
                        ? settings.Current.SoundsVolume : 1;
                return audio.IsMuted ? 0 : audio.GetVolume(AudioBus.Master) * audio.GetVolume(AudioBus.Sounds);
            }
        }
    }
}
