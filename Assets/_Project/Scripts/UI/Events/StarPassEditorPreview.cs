using UnityEngine;

namespace PawArena.UI.Events
{
    /// <summary>Marks authored examples which must not participate in the live reward track.</summary>
    [DisallowMultipleComponent]
    public sealed class StarPassEditorPreview : MonoBehaviour
    {
        private void Awake()
        {
            if (Application.isPlaying)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
