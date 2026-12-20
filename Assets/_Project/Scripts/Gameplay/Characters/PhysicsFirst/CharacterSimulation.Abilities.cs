using PawArena.Gameplay.Combat;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    public sealed partial class CharacterSimulation
    {
        // Blend from the live gait before the existing arm IK, joint slew and torque limits.
        // A planted foot, held prop or collision can still oppose the requested pose.
        private void ApplyAbilityPose()
        {
            if (_combat == null || _combatant == null) { return; }
            bool cast = _combat.IsCasting;
            float boost = _combatant.CatnipBlend;
            if (!cast && !_combatant.Anchored && boost <= 0) { return; }
            var settings = _combatant.Settings;
            if (!cast && !_combatant.Anchored)
            {
                var cat = settings.Catnip;
                // The original .18 s breath follows the speed ramp, including the exit.
                float breath = Mathf.Sin(Mathf.PI * Mathf.Clamp01(boost * .18f / Mathf.Max(.01f, cat.CastSeconds)));
                float sprint = cat.Presentation.Motion * boost * Mathf.Clamp01(_motion.DesiredSpeed / MaxSpeed);
                float inhale = cat.Presentation.FollowThrough * breath;
                RotateGoal(1, Quaternion.Euler(cat.Lean * boost + cat.BreathLean * breath + 4 * sprint, 0, 0));
                RotateGoal(2, Quaternion.Euler(cat.Head * boost, 0, 0));
                if (!PunchActive && ActiveGripCount == 0)
                {
                    for (int side = 0; side < 2; side++)
                    {
                            float sign = side == 0 ? -1 : 1;
                            RotateGoal(_motionAnatomy.UpperArm[side], Quaternion.Euler(
                                cat.Shoulder * boost + 15 * sprint - 21 * inhale, 0, sign * (13 * sprint + 24 * inhale)));
                        }
                }
                return;
            }

            var skill = cast ? _combat.CastingAbility : CatCombatAbility.Anchor;
            if (settings.Ability(skill) is not PoseAbilityTuning pose) { return; }
            float t = _combat.CastTime;
            float lean = 0, roll = 0, twist = 0, head = 0, shoulder = 0, spread = 0, elbow = 0, bend = 0, lift = 0;
            float sweep = 0, weight, armOffset = 0, handFan = 0;
            float motion = pose.Presentation.Motion;
            float follow = pose.Presentation.FollowThrough;
            float fade = Mathf.SmoothStep(0, 1, (pose.ActionSeconds - t) / Mathf.Max(.001f, pose.FadeOut));
            float Ramp(float start, float seconds) => Mathf.SmoothStep(0, 1, (t - start) / Mathf.Max(.001f, seconds));
            float Pulse(float start, float length) =>
                Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - start) / Mathf.Max(.001f, length)));

            switch (pose)
            {
                case DashTuning d:
                    float sideTravel = Vector3.Dot(_combat.CastDirection, Vector3.Cross(Vector3.up, _motion.Heading));
                    float drive = Ramp(d.DriveStart, d.DriveTime);
                    weight = Ramp(0, d.BlendIn) * fade;
                    lean = d.Lean * Vector3.Dot(_combat.CastDirection, _motion.Heading);
                    roll = sideTravel * Mathf.Lerp(d.LoadRoll, d.DriveRoll, drive);
                    shoulder = d.Shoulder * drive; spread = d.Spread; elbow = d.Elbow;
                    bend = Mathf.Lerp(d.Knee, d.DriveKnee, drive);
                    float brake = Pulse(d.Windup + d.Duration * .58f, d.Duration * .65f) * follow;
                    armOffset = (sideTravel >= 0 ? 1 : -1) * (motion * drive * 20 - 24 * brake);
                    shoulder += 18 * motion * (1 - drive) - 10 * motion * drive;
                    twist = -armOffset * .31f;
                    lean *= 1 + .42f * motion - .75f * brake;
                    spread += brake * 14;
                    elbow += (1 - drive) * motion * 29;
                    break;
                case PounceTuning p:
                    float launch = Ramp(p.LaunchStart, p.LaunchTime);
                    float land = Ramp(p.LandStart, p.LandTime);
                    weight = Ramp(0, p.BlendIn) * fade;
                    lean = p.Lean + p.LandLean * land; spread = p.Spread + p.LandSpread * land;
                    shoulder = Mathf.Lerp(p.Shoulder, p.Reach, launch) + p.LandShoulder * land;
                    elbow = Mathf.Lerp(p.Elbow, p.ReachElbow, launch) + p.LandElbow * land;
                    bend = Mathf.Lerp(p.Knee, p.LaunchKnee, launch) + p.LandKnee * land;
                    float spring = Pulse(p.LaunchStart, p.LaunchTime * 1.9f) * motion;
                    float absorb = Pulse(p.LandStart, p.LandTime * 1.8f) * follow;
                    shoulder += 15 * spring - 22 * (1 - launch) * motion;
                    spread += 17 * motion * (1 - launch) + 13 * absorb;
                    head += 12 * motion * (1 - launch) - 9 * spring + 6 * absorb;
                    armOffset = 11 * absorb;
                    break;
                case HissTuning h:
                    float burst = Ramp(h.BurstStart, h.BurstTime);
                    weight = Ramp(0, h.BlendIn) * fade;
                    lean = h.Lean + h.BurstLean * burst; shoulder = h.Shoulder + h.BurstShoulder * burst;
                    spread = h.Spread + h.BurstSpread * burst; elbow = h.Elbow + h.BurstElbow * burst;
                    bend = h.Knee + h.BurstKnee * burst;
                    float recoil = Pulse(h.ReleaseTime, h.ActionSeconds - h.ReleaseTime) * follow;
                    spread += 23 * motion * burst;
                    shoulder -= 37 * recoil;
                    head = 18 * motion * (1 - burst) - 14 * recoil;
                    twist = 11 * recoil;
                    armOffset = 21 * recoil;
                    break;
                case AnchorTuning a:
                    weight = cast ? Ramp(0, a.BlendIn) : Mathf.Min(1, _combatant.AnchorRemaining / Mathf.Max(.001f, a.FadeOut));
                    bend = cast ? a.Knee : Mathf.Lerp(a.Knee, a.WalkKnee, _motion.DesiredSpeed / MaxSpeed);
                    shoulder = a.Shoulder; elbow = a.Elbow; spread = a.Spread; lean = a.Lean;
                    float brace = cast ? Pulse(0, a.CastSeconds) * motion : 0;
                    // Raise both paws, then close the elbows into a low guard.
                    float lockIn = cast ? Ramp(0, a.BlendIn) : 1;
                    shoulder += 27 * brace + 12 * lockIn * follow;
                    spread += 35 * brace;
                    elbow += 16 * follow * lockIn;
                    head += 9 * brace;
                    armOffset = 9 * motion * lockIn;
                    break;
                case StompTuning s:
                    weight = Ramp(0, s.BlendIn) * fade;
                    lift = Ramp(0, s.RaiseTime) * (1 - Ramp(s.DropStart, s.DropTime));
                    lean = s.Lean + s.RaiseLean * lift; roll = s.Roll * lift;
                    spread = s.Spread + s.RaiseSpread * lift; elbow = s.Elbow; shoulder = s.Shoulder;
                    bend = s.Knee + s.RaiseKnee * lift;
                    float slam = Pulse(s.DropStart, s.DropTime * 2.25f) * follow;
                    shoulder += 12 * lift * motion - 8 * slam;
                    armOffset = -6 * lift * motion;
                    elbow += 6 * motion * lift;
                    head = -4 * motion * lift + 6 * slam;
                    twist = 2 * motion * lift - 2 * slam;
                    break;
                case FluffUpTuning f:
                    weight = Ramp(0, f.BlendIn) * fade;
                    lean = f.Lean; shoulder = f.Shoulder; spread = f.Spread; elbow = f.Elbow; bend = f.Knee;
                    float expand = Pulse(0, f.ActionSeconds * .73f) * motion;
                    float flex = Ramp(f.ActionSeconds * .48f, f.ActionSeconds * .24f) * follow;
                    spread += 23 * expand - 44 * flex;
                    shoulder += 26 * flex;
                    elbow += 28 * flex - 17 * expand;
                    head = -14 * expand + 18 * flex;
                    lean += 21 * flex;
                    break;
                case HairballTuning ball:
                    weight = Ramp(0, ball.BlendIn) * fade;
                    float charge = Mathf.Clamp01(t / Mathf.Max(.001f, ball.ReleaseTime));
                    head = -ball.HeadBob * Mathf.Abs(Mathf.Sin(charge * Mathf.PI * 2));
                    lean = ball.Lean * charge; shoulder = ball.Shoulder; spread = ball.Spread;
                    elbow = ball.Elbow; bend = ball.Knee;
                    float cough = Pulse(ball.ReleaseTime * .72f, ball.ActionSeconds * .43f) * follow;
                    float gulp = Mathf.Abs(Mathf.Sin(charge * Mathf.PI * 2)) * motion;
                    head += 22 * cough;
                    elbow += 39 * gulp - 18 * cough;
                    shoulder += 32 * gulp - 46 * cough;
                    spread += 25 * cough;
                    lean -= 9 * gulp;
                    break;
                case NineLivesTuning n:
                    weight = Ramp(0, n.BlendIn) * fade;
                    lean = n.Lean; shoulder = n.Shoulder; spread = n.Spread; elbow = n.Elbow; bend = n.Knee;
                    float revive = Ramp(n.ActionSeconds * .24f, n.ActionSeconds * .45f);
                    shoulder += motion * (revive * 110 - 51);
                    spread += 44 * follow * Pulse(0, n.ActionSeconds);
                    elbow += 58 * motion * (1 - revive);
                    lean -= 27 * follow * revive;
                    head = 14 * motion * (1 - revive) - 15 * follow * revive;
                    bend *= 1 - .76f * revive;
                    break;
                case SharkAttackTuning shark:
                    weight = Ramp(0, shark.BlendIn) * fade;
                    float push = Ramp(shark.ReleaseTime - shark.ThrustTime, shark.ThrustTime);
                    lean = shark.Lean * push; twist = shark.Twist * (1 - push);
                    shoulder = Mathf.Lerp(shark.Shoulder, shark.Reach, push);
                    elbow = Mathf.Lerp(shark.Elbow, shark.ReachElbow, push);
                    bend = shark.Knee; spread = shark.Spread;
                    float crash = Pulse(shark.ReleaseTime, shark.ActionSeconds - shark.ReleaseTime) * follow;
                    spread += 32 * motion * (1 - push) - 17 * push * motion + 15 * crash;
                    lean -= 10 * motion * (1 - push) + 13 * crash;
                    armOffset = -28 * motion * (1 - push);
                    twist -= 13 * crash;
                    shoulder += 14 * push * motion - 41 * crash;
                    if (shark.Ability == CatCombatAbility.BassDrop)
                    {
                        bend = 46 * (1 - push) + 17 * crash;
                        shoulder = 149 - 115 * push;
                        spread = 20 + 57 * push;
                        lean = 22 * push - 8 * crash;
                    }
                    else if (shark.Ability == CatCombatAbility.FrostBreath)
                    {
                        head = -16 * (1 - push) + 13 * push;
                        spread = 38 + push * 35;
                        shoulder = 35 - 61 * push;
                        lean = 26 * push;
                    }
                    else if (shark.Ability == CatCombatAbility.SnowballCannon)
                    {
                        lean -= crash * 18;
                        armOffset = 17 + 19 * crash;
                        spread = 12;
                    }
                    break;
                case WindShurikensTuning w:
                    weight = Ramp(0, w.BlendIn) * fade;
                    float first = Ramp(w.ReleaseTime - w.SweepTime, w.SweepTime);
                    float second = Ramp(w.ReleaseTime + w.VolleyGap - w.SweepTime, w.SweepTime);
                    sweep = 1 - 2 * (first - second);
                    twist = w.Twist * sweep; lean = w.Lean;
                    shoulder = w.Shoulder; spread = w.Spread; elbow = w.Elbow; bend = w.Knee;
                    float slashLeft = Pulse(w.ReleaseTime - w.SweepTime * .64f, w.SweepTime * 1.3f);
                    float slashRight = Pulse(w.ReleaseTime + w.VolleyGap - w.SweepTime * .64f, w.SweepTime * 1.3f);
                    armOffset = 45 * motion * (slashRight - slashLeft);
                    handFan = 39 * follow * (slashLeft - slashRight);
                    roll = 8 * motion * (slashLeft - slashRight);
                    sweep *= .72f;
                    break;
                default: return;
            }
            RotateGoal(1, Quaternion.Euler(lean * weight, twist * weight, roll * weight));
            RotateGoal(2, Quaternion.Euler((head - lean * pose.HeadCounter) * weight, 0, 0));
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1 : 1;
                int upper = _motionAnatomy.UpperArm[side], lower = _motionAnatomy.LowerArm[side];
                Vector3 bind = _profile.Bodies[lower].Position - _profile.Bodies[upper].Position;
                float reach = shoulder * (1 - sign * sweep) + sign * armOffset;
                var direction = Quaternion.Euler(-reach, 0, 0) *
                    (Quaternion.Euler(0, 0, sign * spread + handFan) * Vector3.down);
                PoseGoal(upper, Quaternion.FromToRotation(bind, direction), weight);
                PoseGoal(lower, Quaternion.AngleAxis(elbow, _profile.Bodies[lower].Axis), weight);
                int hip = _motionAnatomy.Hip[side], knee = _motionAnatomy.Knee[side];
                float raised = side == 1 ? lift : 0;
                float legWeight = !cast && _motion.DesiredSpeed > settings.Anchor.WalkThreshold
                    ? settings.Anchor.WalkLegWeight * weight : weight;
                PoseGoal(hip, Quaternion.Euler(-bend * pose.LegFlex - raised * settings.Stomp.HipLift, 0, sign * pose.LegSpread), legWeight);
                PoseGoal(knee, Quaternion.AngleAxis(bend + raised * settings.Stomp.KneeLift, _profile.Bodies[knee].Axis), legWeight);
                PoseGoal(_motionAnatomy.Foot[side], Quaternion.Euler(-bend * pose.LegFlex - raised * settings.Stomp.FootLift, 0, 0), legWeight);
            }
        }

        private void RotateGoal(int index, Quaternion offset) =>
            PoseGoal(index, offset * _motion.DesiredRelative[index], 1);

        private void PoseGoal(int index, Quaternion rotation, float weight)
        {
            var spec = _profile.Bodies[index];
            var target = Quaternion.Slerp(_motion.DesiredRelative[index], rotation, weight);
            _motion.DesiredRelative[index] = JointTargetMath.Clamp(target, Quaternion.identity,
                _jointFrames[index - 1], spec.Limits, spec.Hinge, 3, out _);
        }
    }
}
