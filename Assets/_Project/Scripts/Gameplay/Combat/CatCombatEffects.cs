using PawArena.Gameplay.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PawArena.Gameplay.Combat
{
    /// <summary>Small prewarmed pool for player projectiles and Hairball ground hazards.</summary>
    [DisallowMultipleComponent]
    public sealed partial class CatCombatEffects : MonoBehaviour
    {
        private const int PoolSize = 24;
        private readonly Collider[] _overlaps = new Collider[256];
        private readonly RaycastHit[] _sweep = new RaycastHit[128];
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private readonly Effect[] _effects = new Effect[PoolSize];
        private GameObject _poolRoot;
        private MaterialPropertyBlock _properties;
        private int _activeEffectCount;
        private bool _initialized;
        private AudioSource _audio;
        private Mesh _shark, _blades;
        private readonly Volley[] _volleys = new Volley[PoolSize];

        private void Awake() => Initialize();
        private void FixedUpdate() => Step(Time.fixedDeltaTime);

        private void OnDestroy()
        {
            _ink?.Dispose();
            if (_poolRoot != null)
            {
                if (Application.isPlaying) { Destroy(_poolRoot); }
                else { DestroyImmediate(_poolRoot); }
            }

            if (Application.isPlaying) { Destroy(_shark); Destroy(_blades); }
            else { DestroyImmediate(_shark); DestroyImmediate(_blades); }
            _activeEffectCount = 0;
            _initialized = false;
        }

        /// <summary>Prewarms every visual once so ability use does not instantiate or destroy.</summary>
        public void Initialize()
        {
            if (_initialized) { return; }
            _shark = AbilityProjectileMesh.Shark();
            _blades = AbilityProjectileMesh.Blades();
            _properties ??= new MaterialPropertyBlock();
            _poolRoot = new GameObject("CombatEffects");
            _poolRoot.transform.SetParent(transform, false);
            _actor = GetComponent<CatCombatant>();
            _combat = GetComponent<CatPlayerCombat>();
            for (var i = 0; i < _effects.Length; i++)
            {
                _volleys[i] = new Volley();
                var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                visual.name = $"CombatEffect_{i:00}";
                visual.transform.SetParent(_poolRoot.transform, false);
                var collider = visual.GetComponent<Collider>();
                collider.enabled = false;
                visual.SetActive(false);
                _effects[i] = new Effect(visual, visual.GetComponent<Renderer>());
            }
            _initialized = true;
            enabled = false;
        }

        /// <summary>Launches a pooled projectile; returns false only when all slots are busy.</summary>
        public bool SpawnProjectile(CatCombatant owner, Vector3 position, Vector3 velocity, float radius, float life, float damage, float impulse)
        {
            return Spawn(owner, position, velocity, radius, life, damage, impulse, false) != null;
        }

        /// <summary>Creates a pooled slippery zone without applying direct damage.</summary>
        public bool SpawnPuddle(CatCombatant owner, Vector3 position, float radius, float life)
        {
            position.y += .05f;
            return Spawn(owner, position, Vector3.zero, radius, life, 0, 0, true) != null;
        }

        // A volley shares hit ownership across its blades, including when several
        // colliders on the same ragdoll overlap during one physics step.
        private sealed class Volley
        {
            public int Flying;
            private int _count;
            private readonly Object[] _targets = new Object[12];
            public bool FirstHit(Object id)
            {
                for (int i = 0; i < _count; i++) { if (_targets[i] == id) { return false; } }
                _targets[_count++] = id;
                return true;
            }
            public void Reset()
            {
                System.Array.Clear(_targets, 0, _count);
                _count = 0;
            }
        }

        internal void Fire(CatCombatant owner, CatAbilityTuning tuning, Vector3 origin, Vector3 direction, bool second)
        {
            Initialize();
            if (direction.sqrMagnitude < .001f) { direction = owner.transform.forward; }
            if (tuning is WindShurikensTuning wind)
            {
                Volley group = null;
                foreach (var slot in _volleys)
                {
                    if (slot.Flying == 0) { group = slot; group.Reset(); break; }
                }
                if (group == null) { return; }
                origin.y += wind.LaunchHeight;
                int count = Mathf.Clamp(wind.Blades, 1, 12);
                for (int i = 0; i < count; i++)
                {
                    float angle = count == 1 ? 0 : wind.FanDegrees * ((float)i / (count - 1) - .5f);
                    var ray = Quaternion.AngleAxis(angle + (second ? wind.SecondOffset : 0), Vector3.up) * direction;
                    var blade = Spawn(owner, origin, ray * wind.Speed, wind.Radius, wind.Range / wind.Speed,
                        wind.Damage, wind.Power, false);
                    if (blade == null) { break; }
                    blade.Group = group;
                    group.Flying++;
                    blade.Tuning = wind;
                    blade.Lift = wind.Lift;
                    blade.Spin = wind.SpinDegreesPerSecond;
                    blade.Filter.sharedMesh = wind.ProjectileMesh != null ? wind.ProjectileMesh : _blades;
                    Paint(blade, wind.ProjectileColor, wind.ProjectileScale, ray);
                }
            }
            else if (tuning is SharkAttackTuning shark)
            {
                origin.y += shark.LaunchHeight;
                var shot = Spawn(owner, origin, direction * shark.Speed, shark.Radius, shark.Range / shark.Speed,
                    shark.Damage, shark.Power, false);
                if (shot != null)
                {
                    shot.Tuning = shark;
                    shot.Lift = shark.Lift;
                    if (shark is CandyHookTuning) shot.Filter.sharedMesh = null;
                    else if (shark is NoelAbilityTuning) shot.Filter.sharedMesh = shot.Sphere;
                    else shot.Filter.sharedMesh = shark.ProjectileMesh != null ? shark.ProjectileMesh : _shark;
                    Paint(shot, shark.ProjectileColor, shark.ProjectileScale, direction);
                }
            }
            else if (tuning is HairballTuning ball && owner.Motor.PhysicalActor.TryGetFootContact(out var foot))
            {
                origin.y += ball.LaunchHeight;
                float time = ball.FlightTime;
                Vector3 gravity = Vector3.up * (Physics.gravity.y * ball.GravityScale);
                var velocity = (direction * ball.Range + Vector3.up * (foot.y - origin.y)) / time - gravity * (.5f * time);
                var shot = Spawn(owner, origin, velocity, ball.Radius, time, 0, 0, false);
                if (shot != null)
                {
                    shot.Tuning = ball;
                    shot.Ball = ball;
                    if (ball.ProjectileMesh != null) { shot.Filter.sharedMesh = ball.ProjectileMesh; }
                    shot.Gravity = gravity;
                    Paint(shot, ball.ProjectileColor, ball.ProjectileScale, direction);
                }
            }
            PlayAbilityCue(owner, tuning.Ability, origin, direction);
        }

        private void Paint(Effect effect, Color color, Vector3 scale, Vector3 direction)
        {
            effect.Visual.transform.rotation = Quaternion.LookRotation(direction);
            effect.Visual.transform.localScale = scale * (effect.Radius * 2);
            _properties.SetColor(BaseColorId, color);
            effect.Renderer.SetPropertyBlock(_properties);
        }

        private void Land(PhysicsScene scene, Effect effect, Vector3 point)
        {
            var ball = effect.Ball;
            var origin = point + Vector3.up * ball.Radius;
            int count = scene.Raycast(origin, Vector3.down, _sweep, ball.Radius + ball.LaunchHeight + 1,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var floor = _sweep[i];
                if (floor.distance >= best || floor.normal.y < .65f ||
                    floor.collider.GetComponentInParent<CatCombatant>() != null) { continue; }
                best = floor.distance;
                effect.Position = floor.point + Vector3.up * (ball.ZoneThickness * .5f);
            }
            if (float.IsPositiveInfinity(best)) { Release(effect); return; }
            Flash(ball, effect.Position, Vector3.forward, true);
            effect.Puddle = true;
            effect.Filter.sharedMesh = effect.Sphere;
            effect.Velocity = effect.Gravity = Vector3.zero;
            effect.Radius = ball.ZoneRadius;
            effect.Remaining = ball.Duration;
            effect.Visual.transform.SetPositionAndRotation(effect.Position, Quaternion.identity);
            effect.Visual.transform.localScale = new Vector3(effect.Radius * 2, ball.ZoneThickness, effect.Radius * 2);
            _properties.SetColor(BaseColorId, ball.ZoneColor);
            effect.Renderer.SetPropertyBlock(_properties);
        }

        /// <summary>Advances active effects and performs segment collision checks.</summary>
        public void Step(float delta)
        {
            if (!_initialized || !float.IsFinite(delta) || delta <= 0) { return; }
            AdvancePresentation(delta);
            if (_activeEffectCount <= 0)
            {
                SleepIfIdle();
                return;
            }

            var scene = gameObject.scene.GetPhysicsScene();
            foreach (var effect in _effects)
            {
                if (!effect.Active) { continue; }
                float step = Mathf.Min(effect.Remaining, delta);
                var travel = (effect.Velocity + effect.Gravity * (.5f * step)) * step;
                effect.Velocity += effect.Gravity * step;
                effect.Remaining -= delta;
                if (effect.Cosmetic)
                {
                    if (effect.Remaining <= 0) { Release(effect); continue; }
                    effect.Position += travel;
                    effect.Visual.transform.SetPositionAndRotation(effect.Position, effect.Rotation);
                    effect.Visual.transform.localScale = effect.Size * Mathf.Clamp01(effect.Remaining / effect.Fade);
                    continue;
                }
                if (effect.Puddle)
                {
                    var count = scene.OverlapBox(effect.Position, new Vector3(effect.Radius, effect.Ball != null ? effect.Ball.ZoneThickness * .5f : .05f, effect.Radius),
                        _overlaps, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (var i = 0; i < count; i++)
                    {
                        var collider = _overlaps[i];
                        var body = CatLocomotion.ResolveActorBody(collider.attachedRigidbody);
                        if (body == null || body == effect.Owner.Body || !body.TryGetComponent<CatCombatant>(out var target)) { continue; }
                        if ((collider.ClosestPoint(effect.Position) - effect.Position).sqrMagnitude <= effect.Radius * effect.Radius)
                        {
                            if (effect.Ball == null) { target.ApplySlip(effect.Owner, .35f); }
                            else if (target.Motor.PhysicalActor.TryGetFootContact(out _) &&
                                !ZoneBlocked(scene, effect, collider.ClosestPoint(effect.Position), body))
                            { target.ApplySlip(effect.Owner, effect.Ball.SlowSeconds, effect.Ball.SpeedScale); }
                        }
                    }
                }
                else if (FindImpact(scene, effect, travel, out var hit, out var point))
                {
                    if (effect.Ball != null) { Land(scene, effect, point); continue; }
                    if (effect.Tuning != null) { Flash(effect.Tuning, point, effect.Velocity.normalized, true); }
                    var impulse = effect.Velocity.normalized * effect.Impulse + Vector3.up * effect.Lift;
                    var body = CatLocomotion.ResolveActorBody(hit.attachedRigidbody);
                    Object key = body != null ? body : hit.transform.root;
                    if (effect.Group != null && !effect.Group.FirstHit(key)) { Release(effect); continue; }
                    if (body != null && body.TryGetComponent<CatCombatant>(out var target))
                    {
                        if (effect.Tuning is CandyHookTuning && effect.Owner)
                        {
                            var pull = Vector3.ProjectOnPlane(effect.Owner.transform.position - point, Vector3.up);
                            impulse = Vector3.ClampMagnitude(pull * 4f, effect.Impulse) + Vector3.up * effect.Lift;
                        }
                        target.ReceiveHit(effect.Owner, effect.Damage, impulse);
                    }
                    else { hit.GetComponentInParent<ICombatImpactReceiver>()?.ApplyImpact(point, impulse, effect.Damage); }
                    Release(effect);
                    continue;
                }
                if (effect.Remaining <= 0) { Release(effect); continue; }
                effect.Position += travel;
                effect.Visual.transform.position = effect.Position;
                if (effect.Spin != 0) { effect.Visual.transform.Rotate(Vector3.up, effect.Spin * step); }
            }
            SleepIfIdle();
        }

        private bool ZoneBlocked(PhysicsScene scene, Effect effect, Vector3 point, Rigidbody target)
        {
            var path = point - effect.Position;
            var count = scene.Raycast(effect.Position, path.normalized, _sweep, path.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var wall = _sweep[i];
                if (CatLocomotion.ResolveActorBody(wall.rigidbody) == target || wall.collider.transform.IsChildOf(effect.Owner.transform)) { continue; }
                return true;
            }
            return false;
        }

        // A sweep can miss initial overlaps. Check them first, then stop at the nearest solid surface.
        private bool FindImpact(PhysicsScene scene, Effect effect, Vector3 travel, out Collider hit, out Vector3 point)
        {
            hit = null;
            point = effect.Position;
            var count = scene.OverlapSphere(effect.Position, effect.Radius, _overlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var collider = _overlaps[i];
                if (collider.transform.IsChildOf(effect.Owner.transform)) { continue; }
                hit = collider;
                point = collider.ClosestPoint(effect.Position);
                if (collider.GetComponentInParent<CatCombatant>() == null) { break; }
            }
            if (hit != null) { return true; }
            count = scene.SphereCast(effect.Position, effect.Radius, travel.normalized, _sweep,
                travel.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var best = float.PositiveInfinity;
            for (var i = 0; i < count; i++)
            {
                var candidate = _sweep[i];
                if (candidate.distance >= best || candidate.collider.transform.IsChildOf(effect.Owner.transform)) { continue; }
                best = candidate.distance;
                hit = candidate.collider;
                point = candidate.point;
            }
            return hit != null;
        }

        // A short filtered noise burst with a soft attack. Keep it positional and local to the rig.
        internal void Trail(CatCombatant owner, TravelAbilityTuning skill, Vector3 origin, Vector3 direction)
        {
            var offset = Vector3.Cross(Vector3.up, direction) * skill.TrailWidth;
            origin += Vector3.up * skill.TrailHeight - direction * (skill.TrailSize.z * .5f);
            for (int side = -1; side <= 1; side += 2)
            {
                var streak = Spawn(owner, origin + offset * side, Vector3.zero, .01f, skill.TrailLife, 0, 0, false, true);
                if (streak == null) { return; }
                streak.Fade = skill.TrailLife;
                streak.Size = skill.TrailSize;
                streak.Rotation = Quaternion.LookRotation(direction);
                streak.Visual.transform.rotation = streak.Rotation;
                streak.Visual.transform.localScale = streak.Size;
                _properties.SetColor(BaseColorId, skill.TrailTint);
                streak.Renderer.SetPropertyBlock(_properties);
            }
        }

        private void PlaySound(AbilityCue cue)
        {
            if (cue.Sound == null || !Application.isPlaying || cue.Volume <= 0) { return; }
            float mix = CombatAudio.Mix;
            if (mix <= 0) { return; }
            if (_audio == null)
            {
                _audio = _poolRoot.AddComponent<AudioSource>();
                _audio.playOnAwake = false;
                _audio.dopplerLevel = 0;
                _audio.rolloffMode = AudioRolloffMode.Linear;
            }
            _audio.spatialBlend = cue.SpatialBlend;
            _audio.minDistance = cue.Near;
            _audio.maxDistance = Mathf.Max(cue.Near, cue.Far);
            _audio.volume = mix;
            _audio.PlayOneShot(cue.Sound, cue.Volume);
            enabled = true;
        }

        public void PlayAbilityCue(CatCombatant owner, CatCombatAbility skill, Vector3 origin, Vector3 direction)
        {
            Initialize();
            var tuning = owner.Settings.Ability(skill);
            Flash(tuning, origin, direction, false);
            var cue = tuning.Effects;
            PlaySound(cue);
            var facing = direction.sqrMagnitude > .01f ? direction.normalized : owner.transform.forward;
            float speed = cue.Speed;
            if (skill == CatCombatAbility.Stomp) { speed *= owner.Settings.Stomp.Range / cue.Life; }
            origin.y += cue.Height;
            for (int i = 0; i < cue.Count; i++)
            {
                float angle = cue.Arc >= 360 ? i * 360f / cue.Count :
                    cue.Count == 1 ? 0 : cue.Arc * ((float)i / (cue.Count - 1) - .5f);
                Vector3 ray = Quaternion.AngleAxis(angle, Vector3.up) * facing;
                float variation = (i % 3) * .5f;
                var velocity = ray * speed + Vector3.up * (cue.Rise + variation * cue.RiseVariation);
                var effect = Spawn(owner, origin + ray * cue.Radius, velocity, .04f, cue.Life, 0, 0, false, true);
                if (effect == null) { break; }
                effect.Rotation = Quaternion.LookRotation(ray) * Quaternion.Euler(cue.PitchDegrees, 0, i * cue.SpinStep);
                effect.Fade = cue.FadeSeconds;
                effect.Size = cue.Size;
                effect.Visual.transform.rotation = effect.Rotation;
                effect.Visual.transform.localScale = effect.Size;
                _properties.SetColor(BaseColorId, Color.Lerp(cue.Tint, cue.TintEnd, variation));
                effect.Renderer.SetPropertyBlock(_properties);
            }
        }

        public void ClearEffects()
        {
            if (!_initialized) { return; }
            if (_audio != null) { _audio.Stop(); }
            ResetPresentation();
            foreach (var effect in _effects) { Release(effect); }
            enabled = false;
        }

        private Effect Spawn(CatCombatant owner, Vector3 position, Vector3 velocity, float radius, float life,
            float damage, float impulse, bool puddle, bool cosmetic = false)
        {
            Initialize();
            if (!_initialized || owner == null) { return null; }
            for (var i = 0; i < _effects.Length; i++)
            {
                var effect = _effects[i];
                if (effect.Active)
                {
                    // A fading visual can never deny a gameplay projectile its slot.
                    if (cosmetic || !effect.Cosmetic) { continue; }
                    Release(effect);
                }
                effect.Cosmetic = cosmetic;
                effect.Lift = 1.2f;
                effect.Gravity = Vector3.zero;
                effect.Active = true;
                effect.Owner = owner;
                effect.Position = position;
                effect.Velocity = velocity;
                effect.Radius = radius;
                effect.Remaining = life;
                effect.Damage = damage;
                effect.Impulse = impulse;
                effect.Puddle = puddle;
                effect.Visual.transform.position = position;
                effect.Visual.transform.localScale = puddle
                    ? new Vector3(radius * 2, .08f, radius * 2) : Vector3.one * radius * 2;
                effect.Visual.SetActive(true);
                _properties.Clear();
                _properties.SetColor(BaseColorId, puddle ? new Color(.35f, .8f, .25f, .75f) : new Color(.2f, .75f, 1, 1));
                effect.Renderer.SetPropertyBlock(_properties);
                _activeEffectCount++;
                enabled = true;
                return effect;
            }
            return null;
        }

        private void Release(Effect effect)
        {
            if (!effect.Active) { return; }
            effect.Active = false;
            effect.Owner = null;
            if (effect.Group != null)
            {
                if (--effect.Group.Flying == 0) { effect.Group.Reset(); }
                effect.Group = null;
            }
            effect.Ball = null;
            effect.Tuning = null;
            effect.Spin = 0;
            if (effect.Filter.sharedMesh != effect.Sphere) { effect.Filter.sharedMesh = effect.Sphere; }
            effect.Cosmetic = false;
            effect.Visual.transform.localRotation = Quaternion.identity;
            effect.Visual.SetActive(false);
            _activeEffectCount = Mathf.Max(0, _activeEffectCount - 1);
        }

        private sealed class Effect
        {
            public Effect(GameObject visual, Renderer renderer)
            {
                Visual = visual;
                Renderer = renderer;
                Filter = visual.GetComponent<MeshFilter>();
                Sphere = Filter.sharedMesh;
            }

            public readonly GameObject Visual;
            public readonly Renderer Renderer;
            public readonly MeshFilter Filter;
            public readonly Mesh Sphere;
            public float Spin;
            public CatCombatant Owner;
            public Vector3 Position;
            public Vector3 Velocity;
            public float Radius;
            public float Remaining;
            public float Damage;
            public float Impulse;
            public bool Active;
            public bool Puddle, Cosmetic;
            public float Fade, Lift;
            public Vector3 Gravity;
            public HairballTuning Ball;
            public CatAbilityTuning Tuning;
            public Volley Group;
            public Quaternion Rotation;
            public Vector3 Size;
        }
    }
}
