using PawArena.Gameplay.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PawArena.Gameplay.Combat
{
    /// <summary>Small prewarmed pool for player projectiles and Hairball ground hazards.</summary>
    [DisallowMultipleComponent]
    public sealed class CatCombatEffects : MonoBehaviour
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

        private void Awake() => Initialize();
        private void FixedUpdate()
        {
            if (_activeEffectCount <= 0)
            {
                enabled = false;
                return;
            }

            Step(Time.fixedDeltaTime);
        }

        private void OnDestroy()
        {
            if (_poolRoot != null)
            {
                if (Application.isPlaying) { Destroy(_poolRoot); }
                else { DestroyImmediate(_poolRoot); }
            }

            _activeEffectCount = 0;
            _initialized = false;
        }

        /// <summary>Prewarms every visual once so ability use does not instantiate or destroy.</summary>
        public void Initialize()
        {
            if (_initialized) { return; }
            _properties ??= new MaterialPropertyBlock();
            _poolRoot = new GameObject("CombatEffects");
            _poolRoot.transform.SetParent(transform, false);
            for (var i = 0; i < _effects.Length; i++)
            {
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
            return Spawn(owner, position, velocity, radius, life, damage, impulse, false);
        }

        /// <summary>Creates a pooled slippery zone without applying direct damage.</summary>
        public bool SpawnPuddle(CatCombatant owner, Vector3 position, float radius, float life)
        {
            position.y += .05f;
            return Spawn(owner, position, Vector3.zero, radius, life, 0, 0, true);
        }

        /// <summary>Advances active effects and performs segment collision checks.</summary>
        public void Step(float delta)
        {
            if (!_initialized || !float.IsFinite(delta) || delta <= 0) { return; }
            if (_activeEffectCount <= 0)
            {
                enabled = false;
                return;
            }

            var scene = gameObject.scene.GetPhysicsScene();
            foreach (var effect in _effects)
            {
                if (!effect.Active) { continue; }
                var travel = effect.Velocity * Mathf.Min(effect.Remaining, delta);
                effect.Remaining -= delta;
                if (effect.Puddle)
                {
                    var count = scene.OverlapBox(effect.Position, new Vector3(effect.Radius, .05f, effect.Radius),
                        _overlaps, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (var i = 0; i < count; i++)
                    {
                        var collider = _overlaps[i];
                        var body = CatLocomotion.ResolveActorBody(collider.attachedRigidbody);
                        if (body == null || body == effect.Owner.Body || !body.TryGetComponent<CatCombatant>(out var target)) { continue; }
                        if ((collider.ClosestPoint(effect.Position) - effect.Position).sqrMagnitude <= effect.Radius * effect.Radius)
                        { target.ApplySlip(effect.Owner, .35f); }
                    }
                }
                else if (FindImpact(scene, effect, travel, out var hit, out var point))
                {
                    var impulse = effect.Velocity.normalized * effect.Impulse + Vector3.up * 1.2f;
                    var body = CatLocomotion.ResolveActorBody(hit.attachedRigidbody);
                    if (body != null && body.TryGetComponent<CatCombatant>(out var target))
                    { target.ReceiveHit(effect.Owner, effect.Damage, impulse); }
                    else { hit.GetComponentInParent<ICombatImpactReceiver>()?.ApplyImpact(point, impulse, effect.Damage); }
                    Release(effect);
                    continue;
                }
                if (effect.Remaining <= 0) { Release(effect); continue; }
                effect.Position += travel;
                effect.Visual.transform.position = effect.Position;
            }
            if (_activeEffectCount == 0) { enabled = false; }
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

        public void ClearEffects()
        {
            if (!_initialized) { return; }
            foreach (var effect in _effects) { Release(effect); }
            enabled = false;
        }

        private bool Spawn(CatCombatant owner, Vector3 position, Vector3 velocity, float radius, float life,
            float damage, float impulse, bool puddle)
        {
            Initialize();
            if (!_initialized || owner == null) { return false; }
            for (var i = 0; i < _effects.Length; i++)
            {
                var effect = _effects[i];
                if (effect.Active) { continue; }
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
                return true;
            }
            return false;
        }

        private void Release(Effect effect)
        {
            if (!effect.Active) { return; }
            effect.Active = false;
            effect.Owner = null;
            effect.Visual.SetActive(false);
            _activeEffectCount = Mathf.Max(0, _activeEffectCount - 1);
        }

        private sealed class Effect
        {
            public Effect(GameObject visual, Renderer renderer)
            {
                Visual = visual;
                Renderer = renderer;
            }

            public readonly GameObject Visual;
            public readonly Renderer Renderer;
            public CatCombatant Owner;
            public Vector3 Position;
            public Vector3 Velocity;
            public float Radius;
            public float Remaining;
            public float Damage;
            public float Impulse;
            public bool Active;
            public bool Puddle;
        }
    }
}
