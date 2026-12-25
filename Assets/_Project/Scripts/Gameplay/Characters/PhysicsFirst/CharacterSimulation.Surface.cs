using UnityEngine;
using UnityEngine.SceneManagement;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    public sealed partial class CharacterSimulation
    {
        // A surface never owns a character joint. Anchors follow the collider, including a moving lift.
        private struct PalmAnchor
        {
            public Collider Surface;
            public Vector3 Local, Normal;
            public Vector3 Point => Surface.transform.TransformPoint(Local);
            public bool Valid => Surface && Surface.enabled && Surface.gameObject.activeInHierarchy &&
                (!Surface.attachedRigidbody || Surface.attachedRigidbody.isKinematic);
        }

        private readonly PalmAnchor[] _wall = new PalmAnchor[2];
        private readonly RaycastHit[] _wallHits = new RaycastHit[20];
        private Vector3 _wallForward, _vaultStart;
        private bool _alignToWall;
        private float _vaultSpeed, _vaultElapsed;
        private float _wallBuffer, _vaultTime, _vaultHeight, _wallSlip;
        public bool HasSurfaceGrip { get; private set; }

        private void ClearSurface()
        {
            HasSurfaceGrip = _alignToWall = false;
            _wall[0] = _wall[1] = default;
            _wallBuffer = _vaultTime = _wallSlip = 0;
        }

        private bool ProbeSurface(int side, Vector3 forward, out PalmAnchor anchor)
        {
            anchor = default;
            var shoulder = _bodies[_motionAnatomy.UpperArm[side]].position;
            var scene = gameObject.scene.GetPhysicsScene();
            float reach = _armProfile.ReachMetres + .25f;
            for (int sample = 0; sample < 4; sample++)
            {
                var height = sample switch { 0 => -.08f, 1 => -.32f, 2 => .24f, _ => -.53f };
                var origin = shoulder - forward * .18f + Vector3.up * height;
                int count = scene.Raycast(origin, forward, _wallHits, reach + .18f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.PositiveInfinity;
                for (int i = 0; i < count; i++)
                {
                    var hit = _wallHits[i];
                    if (hit.distance >= best || hit.distance < .12f || Mathf.Abs(hit.normal.y) > .7f ||
                        Vector3.Dot(forward, hit.normal) > -.36f || (hit.point - shoulder).sqrMagnitude > reach * reach ||
                        hit.rigidbody && !hit.rigidbody.isKinematic || hit.collider.transform.IsChildOf(transform)) continue;
                    best = hit.distance;
                    anchor.Surface = hit.collider;
                    anchor.Normal = hit.normal;
                    anchor.Local = hit.collider.transform.InverseTransformPoint(hit.point);
                }
                if (anchor.Surface) return true;
            }
            return false;
        }

        private Vector3 PalmCenter(int side) => _colliders[_motionAnatomy.Hand[side]].bounds.center;

        private void StepSurface(float dt, bool allowed, bool jump)
        {
            if (!allowed || !_travelControlled || !_combatant || _combatant.Holder || _combatant.Held ||
                !_grabHeld[0] || !_grabHeld[1] || _rearmGrip[0] || _rearmGrip[1] || ActiveGripCount != 0 || PunchActive || _liftHeld)
            {
                ClearSurface();
                return;
            }
            _alignToWall = false;
            if (_vaultTime > 0)
            {
                _vaultTime -= dt;
                _vaultElapsed += dt;
                float vertical = _vaultSpeed - Mathf.Abs(Physics.gravity.y) * _vaultElapsed;
                float rise = OwnerBody.position.y - _vaultHeight;
                float advance = Vector3.Dot(OwnerBody.position - _vaultStart, _wallForward);
                float forward = Mathf.Lerp(Mathf.Clamp(-advance * 7, -1, 1), 3.75f,
                    Mathf.SmoothStep(0, 1, (rise + .26f) / .44f));
                if (advance > 1.7f) { _vaultTime = 0; return; }
                var current = _motion.CenterVelocity;
                var delta = _wallForward * (forward - Vector3.Dot(current, _wallForward));
                if (vertical > 0) delta += Vector3.up * Mathf.Max(0, vertical - current.y);
                PushRig(Vector3.ClampMagnitude(delta, 38 * dt));
                return;
            }
            _wallBuffer = jump ? .22f : Mathf.Max(0, _wallBuffer - dt);
            if (!HasSurfaceGrip)
            {
                // Square the shoulders to an oblique lip, but do not support weight on a single paw.
                bool left = ProbeSurface(0, _motion.Heading, out _wall[0]);
                bool right = ProbeSurface(1, _motion.Heading, out _wall[1]);
                if (!left && !right) return;
                _wallForward = Vector3.ProjectOnPlane(-_wall[0].Normal - _wall[1].Normal, Vector3.up).normalized;
                _alignToWall = Vector3.Dot(_wallForward, _motion.Heading) > .65f &&
                    (_facingIntent == Vector3.zero || Vector3.Dot(_facingIntent, _wallForward) > .6f);
                if (!_alignToWall || !left || !right || (_wall[0].Point - _wall[1].Point).sqrMagnitude < .025f) return;
                for (int i = 0; i < 2; i++)
                {
                    if ((PalmCenter(i) - _wall[i].Point).sqrMagnitude > .22f * .22f) return;
                }
                HasSurfaceGrip = true;
            }
            if (!_wall[0].Valid || !_wall[1].Valid || Vector3.Dot(_motion.Heading, _wallForward) < .42f ||
                (_facingIntent != Vector3.zero && Vector3.Dot(_facingIntent, _wallForward) < .42f) ||
                Vector3.Dot(new Vector3(_moveIntent.x, 0, _moveIntent.y), _wallForward) < -.6f)
            {
                ClearSurface();
                return;
            }
            _alignToWall = true;
            var mid = (_wall[0].Point + _wall[1].Point) * .5f;
            var shoulders = (_bodies[_motionAnatomy.UpperArm[0]].position + _bodies[_motionAnatomy.UpperArm[1]].position) * .5f;
            for (int i = 0; i < 2; i++)
            {
                if ((_wall[i].Point - PalmCenter(i)).sqrMagnitude > .48f * .48f)
                {
                    ClearSurface();
                    return;
                }
            }
            if (_wallBuffer > 0)
            {
                StartVault(mid);
                return;
            }
            if (_motion.Grounded) return;
            // A compliant hold with gravity and a slow slip, never a locked pelvis.
            _wallSlip += dt;
            if (_wallSlip > 3.5f)
            {
                ClearSurface();
                _rearmGrip[0] = _rearmGrip[1] = true;
                return;
            }
            var rest = mid - _wallForward * .36f - Vector3.up * (.23f + .07f * _wallSlip);
            var support = _wall[0].Surface.attachedRigidbody;
            var velocity = support ? support.GetPointVelocity(mid) : Vector3.zero;
            var correction = (rest - shoulders) * 55 + (velocity - _motion.CenterVelocity) * 13 - Physics.gravity;
            PushRig(Vector3.ClampMagnitude(correction, 60) * dt);
        }

        private void PushRig(Vector3 delta)
        {
            foreach (var body in _bodies) body.AddForce(delta, ForceMode.VelocityChange);
        }

        private void StartVault(Vector3 grip)
        {
            float feet = OwnerBody.position.y;
            _vaultHeight = feet + 1.05f;
            var scene = gameObject.scene.GetPhysicsScene();
            // Look just past the lip too, so taut ropes or a low parapet are cleared on the way in.
            for (int i = 0; i < 3; i++)
            {
                var above = grip + _wallForward * (.1f + i * .21f);
                above.y = feet + 3.28f;
                int count = scene.SphereCast(above, .1f, Vector3.down, _wallHits, 3.25f, ~0, QueryTriggerInteraction.Ignore);
                for (int j = 0; j < count; j++)
                {
                    var hit = _wallHits[j];
                    if (hit.distance > 0 && hit.normal.y > .35f && (!hit.rigidbody || hit.rigidbody.isKinematic))
                        _vaultHeight = Mathf.Max(_vaultHeight, hit.point.y);
                }
            }
            float height = Mathf.Clamp(_vaultHeight - feet + .58f, 1.6f, 3.75f);
            float speed = Mathf.Sqrt(2 * Mathf.Abs(Physics.gravity.y) * height);
            var current = _motion.CenterVelocity;
            PushRig(Vector3.up * (speed - current.y) - _wallForward * Vector3.Dot(current, _wallForward));
            ClearSurface();
            _vaultStart = OwnerBody.position;
            _vaultElapsed = 0;
            _vaultSpeed = speed;
            _vaultTime = speed / Mathf.Abs(Physics.gravity.y) + .32f;
        }
    }
}
