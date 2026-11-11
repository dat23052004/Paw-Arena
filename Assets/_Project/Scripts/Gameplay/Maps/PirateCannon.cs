using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Uses the authored yaw/pitch pivots and bore markers, independent of FBX local axes.</summary>
    public sealed class PirateCannon : MonoBehaviour
    {
        private Transform _yaw, _pitch, _muzzle, _bore, _interaction;
        private Quaternion _yawRest, _pitchRest;
        private Vector3 _forwardRest;
        private float _nextShot;
        /// <summary>World interaction marker.</summary>
        public Vector3 InteractionPosition => _interaction.position;
        /// <summary>Fixed mount origin; pitch changes do not move the camera target.</summary>
        public Transform ViewMount => _yaw;
        /// <summary>Centers the barrel when a new operator takes control; cooldown is retained.</summary>
        public void CenterAim(float elevation, float yawLimit, Vector2 elevationLimits) =>
            AdjustAim(new Vector2(-Aim.x, elevation - Aim.y), yawLimit, elevationLimits);
        /// <summary>Shot originates just outside the muzzle.</summary>
        public Vector3 ShotOrigin => _muzzle.position + Direction * .25f;
        /// <summary>Actual barrel bore direction, including current aim.</summary>
        public Vector3 Direction => (_muzzle.position - _bore.position).normalized;
        /// <summary>Per-cannon cooldown cannot be bypassed by exiting control.</summary>
        public float Cooldown => Mathf.Max(0, _nextShot - Time.time);
        /// <summary>Current signed aim angles.</summary>
        public Vector2 Aim { get; private set; }

        /// <summary>Validates and caches the existing cannon rig once.</summary>
        public bool Initialize()
        {
            foreach (var child in GetComponentsInChildren<Transform>())
            {
                switch (child.name)
                {
                    case "YawPivot": _yaw = child; break;
                    case "PitchPivot": _pitch = child; break;
                    case "Muzzle": _muzzle = child; break;
                    case "BoreOrigin": _bore = child; break;
                    case "InteractionPoint": _interaction = child; break;
                }
            }
            if (_yaw == null || _pitch == null || _muzzle == null || _bore == null || _interaction == null) { return false; }
            _yawRest = _yaw.localRotation;
            _pitchRest = _pitch.localRotation;
            _forwardRest = _yaw.InverseTransformDirection(Direction);
            return true;
        }
        /// <summary>Clamps yaw/elevation while rotating only their authored pivots.</summary>
        public void AdjustAim(Vector2 delta, float yawLimit, Vector2 elevation)
        {
            Aim = new Vector2(Mathf.Clamp(Aim.x + delta.x, -yawLimit, yawLimit), Mathf.Clamp(Aim.y + delta.y, elevation.x, elevation.y));
            _yaw.localRotation = _yawRest;
            _pitch.localRotation = _pitchRest;
            _yaw.rotation = Quaternion.AngleAxis(Aim.x, Vector3.up) * _yaw.rotation;
            var barrelForward = _yaw.TransformDirection(_forwardRest);
            _pitch.rotation = Quaternion.AngleAxis(Aim.y, Vector3.Cross(barrelForward, Vector3.up).normalized) * _pitch.rotation;
        }
        /// <summary>Aims the authored rig toward the player's camera heading, within mechanical limits.</summary>
        public void AimAlong(Vector3 direction, float yawLimit, Vector2 elevation, float maximumStep)
        {
            if (direction.sqrMagnitude < .001f) { return; }
            direction.Normalize();
            var rest = (_yaw.parent != null ? _yaw.parent.rotation : Quaternion.identity) * _yawRest * _forwardRest;
            var yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(rest, Vector3.up),
                Vector3.ProjectOnPlane(direction, Vector3.up), Vector3.up);
            var pitch = (Mathf.Asin(Mathf.Clamp(direction.y, -1, 1)) -
                Mathf.Asin(Mathf.Clamp(rest.normalized.y, -1, 1))) * Mathf.Rad2Deg;
            var target = new Vector2(Mathf.Clamp(yaw, -yawLimit, yawLimit), Mathf.Clamp(pitch, elevation.x, elevation.y));
            AdjustAim(Vector2.MoveTowards(Aim, target, maximumStep) - Aim, yawLimit, elevation);
        }
        /// <summary>Consumes cooldown only when a projectile was successfully acquired.</summary>
        public void MarkFired(float cooldown) => _nextShot = Time.time + Mathf.Max(.1f, cooldown);
    }
}
