using UnityEngine;
using static PawArena.Gameplay.Combat.AbilityInk;

namespace PawArena.Gameplay.Combat
{
    public sealed partial class CatCombatEffects
    {
        private struct Accent
        {
            public CatAbilityTuning Skill;
            public Vector3 Point, Forward;
            public float Age, Life;
            public bool Impact;
        }

        // Impact accents never reserve a physical projectile slot.
        private readonly Accent[] _accents = new Accent[16];
        private int _nextAccent, _activeAccents;
        private float _clock;
        private AbilityInk _ink;
        private CatCombatant _actor;
        private CatPlayerCombat _combat;
        private static readonly Vector3 Up = Vector3.up;

        internal void BeginPresentation()
        {
            Initialize();
            if (_actor == null || _actor.Settings == null || _actor.Settings.AbilityInk == null) { return; }
            _ink ??= new AbilityInk(_poolRoot, _actor.Settings.AbilityInk);
            enabled = true;
        }

        internal void Flash(CatAbilityTuning skill, Vector3 point, Vector3 forward, bool impact)
        {
            if (!skill.Presentation.Enabled) { return; }
            BeginPresentation();
            forward.y = 0;
            if (_accents[_nextAccent].Skill == null) { _activeAccents++; }
            _accents[_nextAccent] = new Accent
            {
                Skill = skill, Point = point, Impact = impact,
                Forward = forward.sqrMagnitude > .001f ? forward.normalized : transform.forward,
                Life = Mathf.Max(.05f, skill.Presentation.BurstSeconds * (impact ? .72f : 1))
            };
            _nextAccent = (_nextAccent + 1) % _accents.Length;
        }

        private void AdvancePresentation(float dt)
        {
            _clock += dt;
            for (int i = 0; i < _accents.Length; i++)
            {
                ref var a = ref _accents[i];
                if (a.Skill == null) { continue; }
                a.Age += dt;
                if (a.Age < a.Life) { continue; }
                a = default;
                _activeAccents--;
            }
        }

        private void SleepIfIdle()
        {
            if (_activeEffectCount > 0 || _activeAccents > 0 || (_audio != null && _audio.isPlaying) ||
                (_combat != null && _combat.IsCasting) ||
                (_actor != null && (_actor.Anchored || _actor.CatnipBlend > 0 || _actor.FluffReady))) { return; }
            if (_finish) _finish.enabled = false;
            _ink?.Hide();
            enabled = false;
        }

        private void ResetPresentation()
        {
            if (_finish) _finish.enabled = false;
            _ink?.Hide();
            System.Array.Clear(_accents, 0, _accents.Length);
            _activeAccents = _nextAccent = 0;
            _clock = 0;
        }

        // Physics supplies the event times. Build the mesh only once per rendered frame.
        private void LateUpdate()
        {
            if (_audio != null && _audio.isPlaying) { _audio.volume = CombatAudio.Mix; }
            if (_ink == null || _actor == null || _actor.Motor.PhysicalActor == null) { return; }
            if (_finish) _finish.enabled = false;
            _ink.Begin();
            var rig = _actor.Motor.PhysicalActor;
            var center = rig.Pelvis.position;
            var face = _actor.Motor.Aim;
            if (_combat != null && _combat.IsCasting)
            {
                var skill = _actor.Settings.Ability(_combat.CastingAbility);
                if (skill != null && skill.Presentation.Enabled)
                { DrawCast(skill, center, _combat.CastTime, face); }
            }
            if (_actor.Anchored) { DrawAnchor(center, face); }
            if (_actor.CatnipBlend > 0) { DrawCatnip(center, face); }
            if (_actor.FluffReady) { DrawGauntlets(_actor.Settings.FluffUp.Presentation, 1); }
            foreach (var accent in _accents)
            {
                if (accent.Skill != null && accent.Skill.Presentation.Enabled) { DrawAccent(accent); }
            }
            foreach (var shot in _effects)
            {
                if (shot.Active && shot.Tuning != null && shot.Tuning.Presentation.Enabled) { DrawShot(shot); }
            }
            _ink.End();
        }

        private static Vector3 Radial(Vector3 right, Vector3 forward, float angle)
        {
            float r = angle * Mathf.Deg2Rad;
            return right * Mathf.Cos(r) + forward * Mathf.Sin(r);
        }

        private void DrawAccent(Accent a)
        {
            var art = a.Skill.Presentation;
            float t = a.Age / a.Life;
            float ease = 1 - (1 - t) * (1 - t);
            float size = art.Scale;
            Vector3 p = a.Point, f = a.Forward, r = Vector3.Cross(Up, f);
            Color c = art.Primary, h = art.Highlight;
            _ink.Style(art, Mathf.SmoothStep(1, 0, (t - .45f) / .55f));
            if (!a.Impact && a.Skill is NoelAbilityTuning wave)
            {
                if (wave.Ability == CatCombatAbility.FrostBreath)
                {
                    for (int j = 0; j < 11; j++)
                    {
                        var dir = Quaternion.AngleAxis(wave.HalfAngle * (j / 5f - 1), Up) * f;
                        float travel = wave.Range * ease * (1 - .06f * (j % 3));
                        var tip = p + dir * travel;
                        _ink.Kite(p + dir * (travel * t) + Up * .54f, tip,
                            r * (.16f * size), c, h, .32f);
                        var ice = tip - Up * .9f;
                        _ink.Kite(ice, ice + Up * (Mathf.Sin(t * Mathf.PI) * (1.2f + .37f * (j % 3))) +
                            dir * .55f, r * .22f * size, c, h, .22f);
                    }
                }
                else if (wave.Ability == CatCombatAbility.BassDrop)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        var radius = wave.Range * Mathf.Max(.02f, ease - j * .13f);
                        _ink.Arc(p - Up * (.69f - .19f * j), r, f, radius, size * .13f, 0, 360, j == 1 ? h : c, h);
                    }
                    for (int j = 0; j < 32; j++)
                    {
                        var dir = Radial(r, f, j * 11.25f);
                        var low = p + dir * (wave.Range * ease) - Up * .85f;
                        _ink.Kite(low, low + Up * (.34f + .68f * Mathf.Abs(Mathf.Sin(13*t + j))),
                            Vector3.Cross(Up, dir) * size * .14f, j % 2 == 0 ? h : c, h, .38f);
                    }
                }
                else
                {
                    _ink.Arc(p + f * .84f, r, Up, size * (.26f + ease * .68f), .11f, 0, 360, c, h);
                }
                return;
            }
            if (a.Impact)
            {
                float distance = size * (.16f + ease * .58f);
                _ink.Arc(p, r, Up, distance, .13f * size, 0, 360, c, h);
                for (int i = 0; i < 9; i++)
                {
                    var dir = Radial(r, Up, i * 40 + 12);
                    var side = Vector3.Cross(f, dir);
                    _ink.Kite(p + dir * (distance * t), p + dir * distance * (1 + (i % 3) * .27f),
                        side * (.078f * size), c, h, .22f);
                }
                return;
            }

            switch (a.Skill)
            {
                case DashTuning:
                    for (int i = 0; i < 2; i++)
                    {
                        var origin = p + Up * .65f + f * (i * .22f);
                        _ink.Arc(origin, r, Up, (.36f + .45f * ease) * size, .09f * size,
                            15 + i * 180, 148, c, h);
                    }
                    break;
                case PounceTuning:
                    for (int side = -1; side <= 1; side += 2)
                    for (int j = 0; j < 3; j++)
                    {
                        var basePoint = p + r * (side * (.15f + j * .11f)) + Up * .045f;
                        _ink.Kite(basePoint, basePoint + (r * (side * .44f) - f * 1.25f + Up * .28f) * (size * ease),
                            r * (.075f * size), h, c);
                    }
                    break;
                case HissTuning:
                    // Concentric sound fronts expand toward the actual holder.
                    for (int i = 0; i < 3; i++)
                    {
                        float pulse = Mathf.Clamp01(t * 1.55f - i * .27f);
                        if (pulse <= 0 || pulse >= 1) { continue; }
                        float radius = (.28f + .94f * pulse) * size;
                        var mouth = p + Up * .52f + f * (pulse * 1.32f);
                        _ink.Arc(mouth, r, Up, radius, .14f * size, 0, 360, c, h);
                        for (int j = 0; j < 8; j++)
                        {
                            var dir = Radial(r, Up, j * 45 + i * 15);
                            _ink.Kite(mouth + dir * (radius * .86f), mouth + dir * (radius * 1.23f),
                                Vector3.Cross(f, dir) * (.085f * size), c, h);
                        }
                    }
                    break;
                case StompTuning stomp:
                    DrawQuake(stomp, p + Up * .05f, r, f, t);
                    break;
                case NineLivesTuning:
                    var halo = p + Up * (.36f + ease * 1.55f);
                    _ink.Arc(halo, r, f, .48f * size, .085f * size, 0, 360, c, h);
                    _ink.Heart(halo + Up * .26f, r * (.29f * size), Up * (.29f * size), c, h);
                    for (int i = 0; i < 9; i++)
                    {
                        var ray = Radial(r, f, i * 40 + t * 110 * art.Spin);
                        var spark = p + ray * (.7f * size) + Up * (ease * (1.2f + .23f * (i % 3)) - .36f);
                        _ink.Star(spark, r * .093f, Up * .18f, h, Color.white);
                        _ink.Kite(spark - Up * (.6f * size), spark, r * .04f, Alpha(c, 0), h, .75f);
                    }
                    break;
                case AnchorTuning:
                case CatnipTuning:
                case FluffUpTuning:
                    _ink.Arc(p + Up * .05f, r, f, (.24f + ease * .77f) * size, .12f * size, 0, 360, c, h);
                    break;
                default:
                    // Muzzle flash. The moving mesh has its own wake.
                    _ink.Arc(p + f * .45f, r, Up, (.2f + ease * .42f) * size, .102f * size,
                        25 + 90 * t, 300, c, h);
                    break;
            }
        }

        private void DrawQuake(StompTuning stomp, Vector3 p, Vector3 r, Vector3 f, float t)
        {
            var art = stomp.Presentation;
            Color c = art.Primary, h = art.Highlight;
            float wave = Mathf.Clamp01(t * 1.45f);
            float radius = stomp.Range * (1 - (1 - wave) * (1 - wave));
            _ink.Arc(p, r, f, radius, .19f * art.Scale, 0, 360, c, h, 0, 56);
            _ink.Arc(p, r, f, radius * .82f, .05f, 0, 360, c, h, 0, 48);
            for (int i = 0; i < 13; i++)
            {
                var dir = Radial(r, f, i * 360f / 13);
                var side = Vector3.Cross(Up, dir);
                var outer = p + dir * (radius * (.7f + .08f * (i % 4)));
                var joint = Vector3.Lerp(p, outer, .54f) + side * .13f;
                _ink.Kite(p, joint + dir * .08f, side * .066f, c, h);
                _ink.Kite(joint - dir * .08f, outer, side * .044f, h, c);
                var rock = outer + Up * (.72f * Mathf.Sin(t * Mathf.PI) * (.5f + .21f * (i % 3)));
                _ink.Kite(rock - dir * .1f, rock + dir * .12f + Up * .16f, side * .105f, c * .45f, h);
            }
        }

        // One visual-only prop per caster, reused across skills and hidden on interrupt.
        private MeshFilter _prop;
        private MeshRenderer _finish;

        private void StageProp(NoelAbilityTuning skill, Vector3 p, Vector3 f, Vector3 r, float time)
        {
            if (!skill.Prop || !skill.Finish) return;
            if (!_prop)
            {
                var go = new GameObject("Cast prop");
                go.layer = gameObject.layer;
                go.transform.SetParent(_poolRoot.transform, false);
                _prop = go.AddComponent<MeshFilter>();
                _finish = go.AddComponent<MeshRenderer>();
                _finish.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (_prop.sharedMesh != skill.Prop) _prop.sharedMesh = skill.Prop;
            if (_finish.sharedMaterial != skill.Finish) _finish.sharedMaterial = skill.Finish;
            float dt = time - skill.ReleaseTime;
            float gain = Mathf.SmoothStep(0,1,time/.16f) *
                Mathf.SmoothStep(0,1,(skill.ActionSeconds-time)/.21f);
            Quaternion rotation = Quaternion.LookRotation(f);
            if (skill.Ability == CatCombatAbility.SnowballCannon)
            {
                float recoil = Mathf.Sin(Mathf.PI * Mathf.Clamp01(dt/.24f));
                p += r*.41f + f*(.54f-.25f*recoil) + Up*skill.LaunchHeight;
                rotation *= Quaternion.Euler(0,-90,15*recoil);
            }
            else if (skill.Ability == CatCombatAbility.BassDrop)
            {
                p += f*.92f;
                rotation *= Quaternion.Euler(0,180,0);
                gain *= .86f + .12f*Mathf.Sin(23*dt);
            }
            else
            {
                gain *= .67f*Mathf.SmoothStep(0,1,dt/.21f);
                p += f*(1.4f+Mathf.Clamp01(dt/.67f)*(skill.Range-1.4f)) - Up*.81f;
            }
            _prop.transform.SetPositionAndRotation(p,rotation);
            _prop.transform.localScale = Vector3.one * (skill.PropScale*gain);
            _finish.enabled = gain > .005f;
        }

        private void DrawCast(CatAbilityTuning skill, Vector3 p, float time, Vector3 face)
        {
            var art = skill.Presentation;
            var rig = _actor.Motor.PhysicalActor;
            float size = art.Scale;
            var c = art.Primary;
            var h = art.Highlight;
            var f = _combat.CastDirection;
            if (f.sqrMagnitude < .01f || skill is HissTuning) { f = face; }
            var r = Vector3.Cross(Up, f);
            float phase = time / Mathf.Max(.01f, skill.ActionSeconds);
            float fade = Mathf.Min(1, (1 - phase) * 5);
            float spin = time * 360 * art.Spin;
            _ink.Style(art, fade);
            if (skill is NoelAbilityTuning noel) StageProp(noel,p,f,r,time);
            switch (skill)
            {
                case TravelAbilityTuning travel:
                    float progress = (time - travel.Windup) / Mathf.Max(.01f, travel.Duration);
                    bool leap = travel is PounceTuning;
                    if (progress < 0)
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            _ink.Arc(rig.PawPosition(i), r, Up, size * .2f, .06f, spin, 312, c, h);
                        }
                        return;
                    }
                    if (progress > 1 || (_combat.LobbyAbilityTest ? !travel.TrailInLobby : !travel.ShowTrail)) { return; }
                    float length = Mathf.Min(1, progress * 5) * size;
                    for (int i = 0; i < 2; i++)
                    {
                        int side = i * 2 - 1;
                        var paw = rig.PawPosition(i);
                        if (leap)
                        {
                            _ink.Arc(paw, r, Up, .245f * size, .086f * size, spin, 272, c, h);
                            for (int j = -1; j <= 1; j++)
                            {
                                var claw = paw + r * (side * .14f) + Up * (j * .128f);
                                var tail = claw - (f * (1.56f - j * .24f) - r * (side * (.46f + j * .12f))
                                    + Up * (.27f - j * .08f)) * length;
                                var edge = (Up + r * (side * .46f)) * size;
                                _ink.Kite(tail, claw + f * .28f, edge * .071f, Alpha(c, .28f), h, .64f);
                                _ink.Kite(tail, claw + f * .22f, edge * .022f, Alpha(h, .3f), Color.white, .71f);
                            }
                        }
                        else
                        {
                            for (int j = 0; j < 3; j++)
                            {
                                var tip = p + r * (side * (.31f + .09f * j)) + Up * (j * .19f - .24f) + f * .13f;
                                var tail = tip - f * (length * (1.98f - .34f * j)) + r * (side * .19f);
                                _ink.Kite(tail, tip, (Up + r * side) * .066f, Alpha(c, .04f), h, .76f);
                                _ink.Kite(tail, tip - f * .06f, Up * .027f, Alpha(c, 0), Color.white, .73f);
                            }
                        }
                    }
                    break;
                case WindShurikensTuning wind:
                    for (int i = 0; i < 2; i++)
                    {
                        float sweep = (time - wind.ReleaseTime - i * wind.VolleyGap) / Mathf.Max(.01f, wind.SweepTime);
                        if (sweep < -1 || sweep > .82f) { continue; }
                        float side = i == 0 ? -1 : 1;
                        float a = Mathf.Clamp01((sweep + 1) / 1.82f);
                        _ink.Style(art, Mathf.Sin(a * Mathf.PI));
                        var center = p + Up * .41f;
                        _ink.Arc(center, r, f + Up * (.38f * side), .96f * size, .18f,
                            90 + side * (a * 148 - 164), side * 183, c, h);
                        _ink.Arc(center, r, f + Up * (.38f * side), .82f * size, .047f,
                            90 + side * (a * 148 - 161), side * 145, c, h);
                    }
                    break;
                case SharkAttackTuning shark:
                    if (time >= shark.ReleaseTime) { return; }
                    float load = time / Mathf.Max(.01f, shark.ReleaseTime);
                    for (int j = 0; j < 3; j++)
                    {
                        _ink.Arc(p - Up * .36f, r, f, size * (1.03f - load * .42f), .132f,
                            spin + 120 * j, 98, c, h, .6f);
                    }
                    break;
                case HairballTuning ball:
                    if (time >= ball.ReleaseTime) { return; }
                    var mouth = p + Up * .67f + f * .42f;
                    for (int j = 0; j < 2; j++)
                    {
                        _ink.Arc(mouth, r, Up + f * .32f, (.1f + j * .09f) * size, .064f,
                            spin * 2 + j * 165, 248, c, h);
                    }
                    break;
                case FluffUpTuning:
                    DrawGauntlets(art, Mathf.Clamp01(phase * 2));
                    break;
                case StompTuning stomp when time < stomp.ImpactTime:
                    if (rig.TryGetFootContact(0, out var foot))
                    {
                        _ink.Arc(foot + Up * .04f, r, f, .47f * size, .11f, spin, 292, c, h);
                    }
                    break;
                case HissTuning hiss when time < hiss.ReleaseTime:
                    for (int j = 0; j < 3; j++)
                    {
                        _ink.Arc(p + Up * .52f, r, Up, .63f * size, .1f, spin + 120 * j, 84, c, h);
                    }
                    break;
            }
        }

        private void DrawGauntlets(AbilityPresentation art, float power)
        {
            if (!art.Enabled) { return; }
            _ink.Style(art, power);
            var face = _actor.Motor.Aim;
            var right = Vector3.Cross(Up, face);
            for (int i = 0; i < 2; i++)
            {
                var paw = _actor.Motor.PhysicalActor.PawPosition(i);
                for (int j = 0; j < 6; j++)
                {
                    float angle = _clock * 275 * art.Spin * (2 * i - 1) + j * 60;
                    var ray = Radial(right, face, angle);
                    var p = paw + ray * (.14f * art.Scale);
                    float heat = Mathf.Sin(angle * .051f + _clock * 12);
                    _ink.Kite(p - Up * .11f, p + (Up * (.32f + heat * .1f) + ray * .09f) * art.Scale,
                        Vector3.Cross(Up, ray) * .108f, art.Primary, art.Highlight, .28f);
                }
                _ink.Arc(paw, right, Up, .207f * art.Scale, .057f, _clock * 325 * art.Spin, 290, art.Primary, art.Highlight);
            }
        }

        private void DrawAnchor(Vector3 p, Vector3 f)
        {
            var art = _actor.Settings.Anchor.Presentation;
            if (!art.Enabled || !_actor.Motor.PhysicalActor.TryGetFootContact(out var floor)) { return; }
            p.y = floor.y + .035f;
            var r = Vector3.Cross(Up, f);
            float size = art.Scale;
            var c = art.Primary;
            var h = art.Highlight;
            _ink.Style(art, Mathf.Min(1, _actor.AnchorRemaining * 5));
            _ink.Arc(p, r, f, .76f * size, .11f, 0, 360, c, h);
            for (int i = 0; i < 6; i++)
            {
                float angle = 60 * i + 30;
                var ray = Radial(r, f, angle);
                var tangent = Vector3.Cross(Up, ray);
                var mid = p + ray * (.68f * size);
                float pulse = .48f + .04f * Mathf.Sin(_clock * 5 * art.Spin + i);
                _ink.Kite(mid, mid + Up * (size * pulse), tangent * (.235f * size), Alpha(c, .25f), h, .69f);
                _ink.Kite(mid + Up * .085f, mid + Up * (size * pulse * .82f), tangent * (.145f * size), c, Alpha(c, .46f), .63f);
                _ink.Arc(p, r, f, .93f * size, .094f, angle - 25, 50, c, h);
            }
        }

        private void DrawCatnip(Vector3 p, Vector3 f)
        {
            var art = _actor.Settings.Catnip.Presentation;
            if (!art.Enabled) { return; }
            float blend = _actor.CatnipBlend;
            var r = Vector3.Cross(Up, f);
            float spin = _clock * art.Spin;
            float pace = Mathf.Clamp01(_actor.Motor.PlanarSpeed / 3);
            _ink.Style(art, blend);
            for (int i = 0; i < 2; i++)
            {
                _ink.Arc(p - Up * .52f, r, f, .62f * art.Scale, .105f, 180 * i + spin * 285, 156,
                    art.Primary, art.Highlight, .85f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int j = 0; j < 3; j++)
                {
                    var top = p + r * (side * (.44f + j * .065f)) + Up * (.15f - j * .17f);
                    var tail = top - (f * (1.25f - j * .22f) + Up * .24f) * (pace * art.Scale);
                    _ink.Kite(tail, top, (r * side + Up) * (.046f * pace), Alpha(art.Primary, .1f), art.Highlight, .75f);
                }
            }
            for (int i = 0; i < 10; i++)
            {
                float u = Mathf.Repeat(spin * .94f + i * .1f, 1);
                float angle = spin * 250 + 137 * i;
                var dir = Radial(r, f, angle);
                var leaf = p + dir * (.74f * art.Scale) + Up * (u * 1.28f - .47f) - f * (u * pace * 1.36f);
                var axis = (Up + r * Mathf.Sin(angle * .026f) - f * pace).normalized;
                float s = .205f * art.Scale * Mathf.Sin(u * Mathf.PI);
                _ink.Kite(leaf - axis * s, leaf + axis * s, Vector3.Cross(f, axis) * (s * .63f), art.Primary, art.Highlight);
                _ink.Kite(leaf - axis * s, leaf + axis * s, r * (s * .065f), art.Primary, Color.white);
            }
        }

        private void DrawShot(Effect shot)
        {
            var art = shot.Tuning.Presentation;
            var c = art.Primary;
            var h = art.Highlight;
            var p = shot.Position;
            float size = art.Scale;
            float angle = _clock * art.Spin * 360;
            _ink.Style(art, Mathf.Min(1, shot.Remaining * 9));
            if (shot.Puddle)
            {
                float radius = shot.Radius;
                p.y += shot.Ball.ZoneThickness * .5f + .012f;
                _ink.Arc(p, Vector3.right, Vector3.forward, radius, .095f, 0, 360, c, h);
                for (int i = 0; i < 9; i++)
                {
                    float u = Mathf.Repeat(_clock * .87f + .11f * i, 1);
                    var dir = Radial(Vector3.right, Vector3.forward, i * 137);
                    var bubble = p + dir * (radius * (.27f + .24f * (i % 3)));
                    float rad = (.052f + .055f * Mathf.Sin(u * Mathf.PI)) * size;
                    _ink.Arc(bubble + Up * (u * u * .22f), Vector3.right, Up, rad, .037f, angle, 324, c, h, 0, 12);
                    _ink.Arc(bubble, Vector3.right, Vector3.forward, .18f * u, .034f, 0, 360, c, h, 0, 12);
                }
                return;
            }
            var f = shot.Velocity.normalized;
            var r = Vector3.Cross(Up, f).normalized;
            if (shot.Tuning is NoelAbilityTuning)
            {
                for (int j = 0; j < 6; j++)
                {
                    var dir = Radial(r, Up, angle + j * 60);
                    var head = p + dir * shot.Radius;
                    _ink.Kite(head, head - f * (1.46f + .19f * (j % 3)) + dir * .17f,
                        Vector3.Cross(f, dir) * .10f * size, h, c, .2f);
                }
                return;
            }
            if (shot.Tuning is CandyHookTuning && shot.Owner)
            {
                var start = shot.Owner.transform.position + Up * 1.05f;
                int count = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(start,p)*6), 1, 54);
                for (int i=0; i<count; i++)
                {
                    var a = Vector3.Lerp(start,p,i/(float)count);
                    var b = Vector3.Lerp(start,p,(i+1f)/count);
                    var tint = i%2==0 ? c : Color.white;
                    _ink.Kite(a-(b-a)*.45f,b+(b-a)*.45f,Up*.063f,tint,tint);
                    _ink.Kite(a-(b-a)*.45f,b+(b-a)*.45f,r*.063f,tint,tint);
                }
                for (int i=0; i<9; i++)
                    _ink.Arc(p+Up*.21f,f,Up,.21f,.1f,-90+i*24,25,i%2==0?c:h,Color.white,0,4);
                _ink.Star(p+Up*.4f,f*.18f,Up*.22f,h,Color.white);
                return;
            }
            if (shot.Ball != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    var axis = Radial(r, Vector3.Cross(f, r), angle + i * 120);
                    _ink.Arc(p, axis, f, shot.Radius * 1.14f, .046f * size, angle, 332, c, h);
                    _ink.Kite(p - f * .65f, p + axis * shot.Radius, r * .05f, Alpha(c, 0), h);
                }
            }
            else if (shot.Group != null)
            {
                _ink.Arc(p, r, f, shot.Radius * 1.28f, .075f * size, angle * 2, 284, c, h, 0, 16);
                _ink.Kite(p - f * .95f, p, (r + Up) * (.048f * size), Alpha(c, .05f), h, .8f);
            }
            else
            {
                // Twin whitecaps and a curved bow wave follow the shark.
                _ink.Arc(p, r, f, shot.Radius * 1.68f, .13f * size, -31, 242, c, h);
                for (int side = -1; side <= 1; side += 2)
                {
                    var prow = p + r * (side * shot.Radius) + f * .25f;
                    if (shot.Tuning is SharkAttackTuning shark && shark.ProjectileMesh == null)
                    {
                        float unit = shot.Radius * 2;
                        var eye = p + (r * (side * .414f * shark.ProjectileScale.x) +
                            Up * (.105f * shark.ProjectileScale.y) + f * (.247f * shark.ProjectileScale.z)) * unit;
                        _ink.Kite(eye - f * (.14f * unit) + Up * (.09f * unit),
                            eye + f * (.125f * unit), Up * (.069f * unit), Color.black, Color.black);
                        _ink.Star(eye + Up * (.044f * unit), f * (.055f * unit), Up * (.035f * unit), Color.white, Color.white);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        float u = Mathf.Repeat(_clock * 3 + .25f * i, 1);
                        var spray = prow - f * u + r * (side * .53f * u);
                        _ink.Kite(spray, spray + (Up * .44f - f * .29f + r * (side * .22f)) * (size * Mathf.Sin(u * Mathf.PI)),
                            r * .14f, c, Color.white);
                    }
                    _ink.Kite(prow - f * 1.65f + r * (side * .64f), prow, (r + Up) * .15f, Alpha(c, 0), h, .67f);
                }
            }
        }
    }
}
