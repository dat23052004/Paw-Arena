using PawArena.Core.Inventory;
using PawArena.Gameplay.Inventory;
using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    public sealed partial class CatCosmetics
    {
        // One interruptible gesture voice, two alternating step voices and
        // three impact/celebration voices. Movement cannot steal the victory sound.
        private readonly AudioSource[] _voices = new AudioSource[6];
        private readonly float[] _gains = new float[6];
        private int _impactVoice, _stepVoice;
        private float _stepSilence;
        private float _lastMix = -1;

        private void RefreshMix()
        {
            float mix = CombatAudio.Mix;
            if (Mathf.Approximately(mix, _lastMix)) { return; }
            _lastMix = mix;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i] != null) { _voices[i].volume = _gains[i] * mix; }
            }
        }

        private void Voice(int index, SocialPresentation media)
        {
            if (media == null || media.Sound == null || media.Volume <= 0 || !Application.isPlaying) { return; }
            RefreshMix();
            if (_lastMix <= 0) { return; }
            var voice = _voices[index];
            if (voice == null)
            {
                voice = _voices[index] = _root.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.spatialBlend = 0;
                voice.dopplerLevel = 0;
            }
            voice.Stop();
            voice.clip = media.Sound;
            _gains[index] = media.Volume;
            voice.volume = media.Volume * _lastMix;
            voice.Play();
        }

        private void EffectSound(EffectDefinition item)
        {
            if (item.Media?.Sound == null || item.Media.Volume <= 0) { return; }
            if (item.TriggerType is EffectTriggerType.Footsteps or EffectTriggerType.Trail)
            {
                // Only one step cue for the pair of simultaneously equipped layers.
                if (_stepSilence > 0) { return; }
                _stepSilence = .105f;
                _stepVoice = 1 - _stepVoice;
                Voice(1 + _stepVoice, item.Media);
                return;
            }
            _impactVoice = (_impactVoice + 1) % 3;
            Voice(3 + _impactVoice, item.Media);
        }

        private void StopGesture()
        {
            Emote = null;
            if (_voices[0] != null) { _voices[0].Stop(); }
        }
    }
}
