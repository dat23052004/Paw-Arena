using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Shared, bounded world-space bursts. Particles never participate in gameplay physics.</summary>
    public sealed class ArenaEventEffects : MonoBehaviour
    {
        private ParticleSystem _dust, _motes;
        private Material _material;
        private Texture2D _disc;
        private uint _seed = 0x31415926;
        private float Next()
        {
            _seed = unchecked(_seed * 1664525u + 1013904223u);
            return (_seed >> 8) / 16777216f;
        }

        private void Awake()
        {
            _disc = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[64 * 64];
            for (int i = 0; i < pixels.Length; i++)
            {
                float x = (i % 64 - 31.5f) / 32, y = (i / 64 - 31.5f) / 32;
                float r = Mathf.Sqrt(x * x + y * y);
                float a = .7f * Mathf.SmoothStep(1, 0, (r - .36f) * 3) + .3f * (1 - Mathf.Clamp01(r));
                pixels[i] = new Color(1, 1, 1, a);
            }
            _disc.SetPixels32(pixels);
            _disc.Apply(false, true);
            _material = new Material(Shader.Find("Sprites/Default")) { mainTexture = _disc };
            _dust = MakePool("Smoke and spray", false);
            _motes = MakePool("Sparks and drops", true);
        }

        private ParticleSystem MakePool(string label, bool streak)
        {
            var root = new GameObject(label);
            root.transform.SetParent(transform, false);
            var pool = root.AddComponent<ParticleSystem>();
            pool.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = pool.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = streak ? 384 : 264;
            main.gravityModifier = streak ? .85f : 0;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = pool.emission;
            emission.enabled = false;
            var shape = pool.shape;
            shape.enabled = false;
            var size = pool.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, streak
                ? AnimationCurve.EaseInOut(0, 1, 1, .02f)
                : new AnimationCurve(new Keyframe(0, .4f), new Keyframe(.35f, 1), new Keyframe(1, 1.45f)));
            var fade = pool.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.92f, .25f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
            var renderer = pool.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _material;
            if (streak)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 1.6f;
                renderer.velocityScale = .035f;
            }
            pool.Play();
            return pool;
        }

        private Vector3 Spray(float speed)
        {
            float a = Next() * 2 * Mathf.PI;
            return new Vector3(Mathf.Cos(a), .3f + Next() * 1.35f, Mathf.Sin(a)) * (speed * (.35f + .65f * Next()));
        }

        private static void Emit(ParticleSystem pool, Vector3 point, Vector3 velocity, Color color, float width, float life)
        {
            pool.Emit(new ParticleSystem.EmitParams { position = point, velocity = velocity, startColor = color,
                startSize = width, startLifetime = life }, 1);
        }

        public void Sparks(Vector3 point, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Emit(_motes, point, Spray(4.3f), Color.Lerp(new Color(1, .27f, .025f), Color.yellow, Next()), .095f, .23f + Next() * .3f);
            }
        }

        public void ShadowGrip(Vector3 point)
        {
            var hot = new Color(1, .96f, .68f);
            Emit(_dust, point, Vector3.up * .4f, hot, 1.35f, .15f);
            for (int i = 0; i < 18; i++)
            {
                var ray = Spray(3.2f);
                Emit(_motes, point + ray * .13f, ray, Color.Lerp(hot, Color.yellow, Next() * .6f),
                    .075f + Next() * .07f, .32f + Next() * .39f);
            }
        }

        public void Grind(Vector3 point)
        {
            Sparks(point, 8);
            Emit(_dust, point, Vector3.up * .4f, new Color(1, .04f, .008f, .88f), 2.1f, .26f);
            Emit(_dust, point + Vector3.up * .36f, Spray(1.1f), new Color(.065f, .03f, .08f, .82f), 1.12f, .57f);
        }

        private double _nextPulse;
        private BoxCollider _floor;

        public void PulseBoundary(Transform geometry, double elapsed)
        {
            if (elapsed < _nextPulse || !geometry) { return; }
            _nextPulse = elapsed + .19;
            if (!_floor) { _floor = geometry.GetComponentInChildren<BoxCollider>(); }
            if (!_floor) { return; }
            var half = _floor.size * .5f;
            var origin = _floor.center + Vector3.up * half.y;
            var tint = Color.Lerp(new Color(1, .12f, .025f, .82f), new Color(1, .69f, .03f, .75f),
                .5f + .5f * Mathf.Sin((float)elapsed * 5));
            for (int i = 0; i < 32; i++)
            {
                var d = (i + .5f) / 16 - 1;
                for (int edge = 0; edge < 4; edge++)
                {
                    var local = edge < 2 ? new Vector3(d, 0, edge == 0 ? 1 : -1)
                        : new Vector3(edge == 2 ? 1 : -1, 0, d);
                    var point = _floor.transform.TransformPoint(origin + Vector3.Scale(local, half));
                    Emit(_dust, point, Vector3.up * .24f, tint, 1.24f, .37f);
                    if (Next() < .1f) { Emit(_motes, point, Spray(2.2f), tint, .09f, .4f); }
                }
            }
        }

        public void Splash(Vector3 point, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var v = Spray(count > 8 ? 4.4f : 1.65f);
                Emit(_motes, point, v, Color.Lerp(Color.cyan, Color.white, Next()), .09f + .14f * Next(), .29f + Next() * .36f);
                if (i % 4 == 0) { Emit(_dust, point, v * .36f, new Color(.69f, .94f, 1, .7f), .36f, .42f); }
            }
        }

        public void Trail(Vector3 point) =>
            Emit(_dust, point, Vector3.up * .4f, new Color(.34f, .31f, .27f, .55f), .27f, .31f);

        // The central flash is visual only. Cannon damage remains a single direct hit.
        internal const float CannonFlashRadius = 1.7f;

        public void Blast(Vector3 point, Vector3 direction, bool muzzle)
        {
            float scale = muzzle ? .58f : 1;
            Sparks(point, muzzle ? 12 : 28);
            for (int i = 0; i < 14; i++)
            {
                var v = (Spray(2.9f) + direction * 2) * scale;
                Emit(_dust, point, v, new Color(.16f, .13f, .13f, .76f), scale * (1 + Next()), .65f + Next() * .36f);
                Emit(_dust, point, v * 1.15f, Color.Lerp(new Color(1, .2f, .01f), new Color(1,.81f,.15f), Next()),
                    scale * (1.3f + Next()), .2f + Next() * .22f);
            }
            Emit(_dust, point + direction * .16f, direction, new Color(1, .95f, .55f), 2 * CannonFlashRadius * scale, .16f);
        }

        public void Tile(Vector3 point)
        {
            for (int i = 0; i < 5; i++)
            {
                var v = Spray(1.4f);
                Emit(_motes, point + new Vector3(v.x, 0, v.z) * .42f, v, Color.white, .115f, .38f);
            }
        }

        public void Thruster(Vector3 point)
        {
            var v = Vector3.down * 8 + Spray(2);
            Emit(_dust, point, v, new Color(1, .49f, .055f), 1.7f, .43f);
            Emit(_dust, point, v * .65f, new Color(1, .92f, .65f), 1.35f, .26f);
            Emit(_dust, point + Vector3.down * 1.6f, v * .45f, new Color(.9f, .93f, .98f, .63f), 2.8f, 1f);
        }

        private void OnDestroy()
        {
            if (_material) { Destroy(_material); }
            if (_disc) { Destroy(_disc); }
        }
    }
}
