using System.Collections.Generic;
using UnityEngine;

namespace PawArena.Bootstrap
{
    /// <summary>Display-only posing for the R06 mannequin. Uses the bind pose as its local reference.</summary>
    public sealed class WinterPerformer : MonoBehaviour
    {
        public enum Routine { Snowfall, Beats, Krampus }
        [SerializeField] private Routine _routine;
        [SerializeField] private Transform _parcel;
        [SerializeField] private Transform[] _links;
        [SerializeField] private Transform _burst;
        [SerializeField] private Transform _shock;

        public void BindChain(Transform[] links, Transform burst, Transform shock)
        {
            _links = links;
            _burst = burst;
            _shock = shock;
        }

        private readonly Dictionary<string, Transform> _bones = new();
        private readonly Dictionary<string, Quaternion> _rest = new();
        private Vector3 _origin;

        public void Configure(Routine routine, Transform parcel = null)
        {
            if (_routine == Routine.Beats && routine != _routine)
            {
                foreach (var bone in _bones) { bone.Value.localRotation = _rest[bone.Key]; }
            }
            _routine = routine;
            _parcel = parcel;
        }

        private void Awake()
        {
            _origin = transform.localPosition;
            foreach (var bone in GetComponentInChildren<SkinnedMeshRenderer>(true).bones)
            {
                if (!bone) { continue; }
                _bones[bone.name] = bone;
                _rest[bone.name] = bone.localRotation;
            }
        }

        private void Offset(string id, float pitch, float yaw, float roll)
        {
            if (!_bones.TryGetValue(id, out var bone)) { return; }
            var q = Quaternion.Inverse(bone.parent.rotation) * transform.rotation;
            bone.localRotation = q * Quaternion.Euler(pitch, yaw, roll) * Quaternion.Inverse(q) * _rest[id];
        }

        private void Aim(string id, string child, Vector3 direction)
        {
            var bone = _bones[id];
            bone.localRotation = _rest[id];
            var axis = _bones[child].position - bone.position;
            bone.rotation = Quaternion.FromToRotation(axis, transform.TransformDirection(direction)) * bone.rotation;
        }

        internal Vector3 Paw => _bones["RightHand"].position;

        internal void Act(float t, float wind, float reach, bool display)
        {
            float wave = Mathf.Sin(t * 4.49f);
            Offset("Chest", 5*wave + 10*reach, -30*wind + 23*reach, 5*wave);
            Offset("Head", 6*wave-12*wind, 19*wind-11*reach, -7*wave);
            Offset("Tail_01", 12*wave, 29*Mathf.Sin(t*2.99f), 0);
            Offset("Tail_02", 4*wave, 21*Mathf.Sin(t*2.99f-.5f), 0);
            foreach (var side in Sides)
            {
                bool right=side>0;
                float thrust=display ? 0 : right ? reach : -reach*.4f;
                var upper=new Vector3(side*(.42f+(display?.65f*reach:.09f*wave)),
                    -.89f+wind*.53f+reach*(display?1.33f:.94f),.14f+thrust*1.5f-wind*.92f);
                var lower=new Vector3(.18f*side,-.66f+wind*1.47f+reach*(display?1.55f:.6f),.41f+thrust);
                Aim(right?"RightUpperArm":"LeftUpperArm",right?"RightLowerArm":"LeftLowerArm",upper);
                Aim(right?"RightLowerArm":"LeftLowerArm",right?"RightHand":"LeftHand",lower);
                Offset(right?"RightUpperLeg":"LeftUpperLeg",-12*wind+side*(reach*12+4),0,side*6);
                Offset(right?"RightLowerLeg":"LeftLowerLeg",19*wind+7*reach,0,0);
            }
        }
        private static readonly int[] Sides = { -1, 1 };

        private void LateUpdate()
        {
            Pose(Time.time);
        }

        private void Pose(float t)
        {
            if (_routine == Routine.Krampus)
            {
                PullGift(t);
                return;
            }
            float wave = Mathf.Sin(t * 2.35f);
            float beat = Mathf.Sin(t * Mathf.PI * 4f);
            float sway = Mathf.Sin(t * Mathf.PI * 2f);
            bool beats = _routine == Routine.Beats;
            float raise = Mathf.SmoothStep(0, 1, Mathf.Clamp01(.48f + .8f * Mathf.Sin(t * 1.26f)));
            float lift = beats ? .054f*(beat+1) : .075f + .064f*wave;
            transform.localPosition = _origin + Vector3.up * lift;
            Offset("Chest", beats ? 6*beat : -4*raise, beats ? 18*sway : 9*wave, beats ? 9*sway : 4*wave);
            Offset("Head", beats ? 8*beat : 6*wave, -10*wave, beats ? -14*sway : -7*wave);
            Offset("Tail_01", 8*wave, 24*Mathf.Sin(t*2.7f), 0);
            Offset("Tail_02", 5*sway, 16*Mathf.Sin(t*2.7f-.65f), 0);
            Offset("Tail_03", 4*wave, 13*Mathf.Sin(t*2.7f-1.1f), 0);
            for (int side = -1; side <= 1; side += 2)
            {
                bool left = side < 0;
                float action = beats ? .5f+.5f*side*sway : left ? raise : .14f;
                var upper = new Vector3(side*(.35f + action*.45f), -.96f+action*1.3f, .14f+.46f*action);
                var lower = new Vector3(side*(.17f + .52f*Mathf.Sin(t*8f)*action),
                    -.69f+action*1.78f, .32f+action*.13f);
                Aim(left ? "LeftUpperArm" : "RightUpperArm",left ? "LeftLowerArm" : "RightLowerArm",upper);
                Aim(left ? "LeftLowerArm" : "RightLowerArm",left ? "LeftHand" : "RightHand",lower);
                if (beats)
                {
                    float step = Mathf.Max(0, side * sway);
                    Offset(left ? "LeftUpperLeg" : "RightUpperLeg", -27*step,0,side*5);
                    Offset(left ? "LeftLowerLeg" : "RightLowerLeg", 48*step,0,0);
                }
            }
        }

        private static float Ease(float time, float start, float duration)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((time-start)/duration));
        }

        private void PullGift(float time)
        {
            float t = Mathf.Repeat(time, 6.8f);
            float wave = Mathf.Sin(time * 2.35f);
            float ready = Ease(t, .55f, .72f) - Ease(t, 1.37f, .36f);
            float cast = Ease(t, 1.32f, .35f) - Ease(t, 2.79f, .76f);
            float reel = Ease(t, 2.74f, .84f);
            float hold = reel - Ease(t, 4.54f, .57f);
            float release = Ease(t, 4.17f, .41f) - Ease(t, 5.36f, .86f);
            float turn = Ease(t, .66f, 1.05f) - Ease(t, 2.7f, .88f);
            float strain = Mathf.Sin(t * 17) * cast;
            transform.localPosition = _origin + new Vector3(.21f*hold-.14f*turn,
                .124f+.074f*wave+.24f*release, .05f*strain);
            Offset("Chest", 7*cast-9*hold+5*ready, 39*turn-32*ready-12*hold+4*wave, 8*cast-9*hold);
            Offset("Head", 4*wave-9*release, 24*ready-13*turn+9*hold, -6*wave+6*hold);
            Offset("Tail_01", 16*wave, 32*Mathf.Sin(time*2.7f), 0);
            Offset("Tail_02", 5*wave, 19*Mathf.Sin(time*2.7f-.65f), 0);
            var upper = new Vector3(.53f,-.79f+.12f*wave,.27f);
            var lower = new Vector3(.24f,-.56f,.36f);
            upper = Vector3.Lerp(upper,new Vector3(.65f,.72f,-.31f),ready);
            lower = Vector3.Lerp(lower,new Vector3(-.35f,.95f,.08f),ready);
            upper = Vector3.Lerp(upper,new Vector3(1,.072f+.03f*strain,.21f),cast);
            lower = Vector3.Lerp(lower,new Vector3(1,-.03f,.27f),cast);
            upper = Vector3.Lerp(upper,new Vector3(.56f,-.56f,.82f),hold);
            lower = Vector3.Lerp(lower,new Vector3(-.76f,.31f,.81f),hold);
            upper = Vector3.Lerp(upper,new Vector3(1,.47f,.18f),release);
            lower = Vector3.Lerp(lower,new Vector3(.12f,1,.53f),release);
            Aim("RightUpperArm","RightLowerArm",upper);
            Aim("RightLowerArm","RightHand",lower);
            Aim("LeftUpperArm","LeftLowerArm",new Vector3(-.54f-.41f*cast,
                -.86f+.66f*cast+1.26f*release,.22f-.47f*cast+.51f*hold));
            Aim("LeftLowerArm","LeftHand",new Vector3(-.18f+.93f*hold,
                -.48f+.63f*hold+1.46f*release, .36f+.46f*hold-.41f*cast));

            // Work in display coordinates so the hook stays on the animated paw during turns.
            var hand = _parcel.parent.InverseTransformPoint(_bones["RightHand"].position);
            var far = new Vector3(-4.62f,2.98f+.16f*wave,-1.32f);
            var near = new Vector3(-.37f,2.31f,-2.39f);
            float rise = Ease(t,.74f,.86f);
            var gift = Vector3.Lerp(new Vector3(-3.44f,.59f,-.81f),far,rise);
            gift = Vector3.Lerp(gift,near,reel) + Vector3.up*(.47f*Mathf.Sin(Mathf.PI*reel));
            float fly = Ease(t,4.28f,.92f);
            gift += new Vector3(-3.32f*fly,1.41f*Mathf.Sin(fly*Mathf.PI)-1.69f*fly,1.63f*fly);
            _parcel.localPosition = gift;
            _parcel.localRotation = Quaternion.Euler(9*wave,18*wave+179*reel+355*fly,13*wave+40*fly);
            _parcel.localScale = Vector3.one*(Ease(t,.75f,.44f)-Ease(t,4.82f,.46f));

            float strike = Ease(t,1.61f,.52f);
            float snap = Ease(t,2.13f,.32f);
            float vanish = Ease(t,3.37f,.33f);
            var tip = Vector3.Lerp(hand,gift+Vector3.right*.42f,strike);
            var bend = Vector3.up*(2.04f*Mathf.Sin(strike*Mathf.PI)-.24f*snap+.08f*strain);
            float chain = (1-vanish)*Ease(t,1.6f,.21f);
            for (int i=0; i<_links.Length; i++)
            {
                float u = (i+.5f)/_links.Length;
                var tangent = tip-hand + bend*(4-8*u);
                var link = _links[i];
                link.localPosition = Vector3.Lerp(hand,tip,u) + bend*(4*u*(1-u));
                link.localRotation = Quaternion.FromToRotation(Vector3.right,tangent) *
                    Quaternion.AngleAxis(i%2==0 ? 0 : 63,Vector3.right);
                link.localScale = new Vector3(tangent.magnitude/_links.Length,.109f,.109f)*chain;
            }
            float flash = t<3 ? t-2.08f : t-4.19f;
            float burst = Ease(flash,0,.12f)-Ease(flash,.15f,.42f);
            _burst.localPosition = gift+Vector3.forward*.12f;
            _burst.localScale = Vector3.one*(burst*(t<3 ? 1 : 1.25f));
            _burst.localRotation = Quaternion.Euler(0,0,flash*83);
            _shock.localPosition = gift+Vector3.back*.23f;
            _shock.localScale = Vector3.one*(Ease(flash,0,.32f)-Ease(flash,.32f,.39f));
            _shock.localRotation = Quaternion.Euler(0,0,flash*-127);
        }
    }
}
