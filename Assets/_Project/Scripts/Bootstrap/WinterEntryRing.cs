using UnityEngine;
using UnityEngine.Events;

namespace PawArena.Bootstrap
{
    /// <summary>Lobby entry hook. Wire the dedicated panel's open method in the Inspector.</summary>
    public sealed class WinterEntryRing : MonoBehaviour
    {
        [SerializeField, Min(.1f)] private float _radius = 1.76f;
        [SerializeField] private UnityEvent _onEnter = new();
        private bool _inside;
        public UnityEvent OnEnter => _onEnter;

        public void CheckPosition(Vector3 position, bool inLobby, bool canOpen)
        {
            var local = transform.InverseTransformPoint(position);
            float radius = _radius + (_inside ? .2f : 0);
            if (!inLobby || Mathf.Abs(local.y) > 2.5f || local.x*local.x + local.z*local.z > radius*radius)
            {
                _inside = false;
                return;
            }
            if (_inside || !canOpen || Mathf.Abs(local.y) > .9f) return;
            _inside = true;
            _onEnter.Invoke();
        }
    }
}
