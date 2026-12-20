using UnityEngine;

namespace PawArena.Gameplay.Inventory
{
    [System.Serializable]
    public sealed class SocialPresentation
    {
        [Tooltip("Optional. Plays once at its original pitch. Leave empty for a silent item.")]
        public AudioClip Sound;
        [Range(0, 1)] public float Volume = .4f;
        [Tooltip("Silent inventory sample, 6 by 6 frames in reading order.")]
        public Texture2D Preview;
        [Min(.1f)] public float PreviewSeconds = 2.4f;
    }
}
