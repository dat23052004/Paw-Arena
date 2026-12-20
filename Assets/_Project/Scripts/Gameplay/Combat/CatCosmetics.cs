using PawArena.Core.Inventory;
using PawArena.Gameplay.Inventory;
using UnityEngine;
using static PawArena.Gameplay.Combat.AbilityInk;

namespace PawArena.Gameplay.Combat
{
    // Local presentation follows physical contacts. No forces, teleports or attack windows.
    [DisallowMultipleComponent, RequireComponent(typeof(CatCombatant))]
    public sealed partial class CatCosmetics : MonoBehaviour
    {
        private struct Mark
        {
            public EffectDefinition Item;
            public Vector3 Point, Forward, Travel, Normal;
            public float Age;
            public int Side;
        }

        private readonly Mark[] _marks = new Mark[32];
        private readonly EffectDefinition[] _equipped = new EffectDefinition[6];
        private Vector3 _lastStamp;
        private int _nextFoot;
        private bool _hasStamp;
        private int _nextMark, _count;
        private IInventoryService _inventory;
        private ItemCatalog _catalog;
        private CatCombatant _actor;
        private AbilityInk _ink;
        private GameObject _root;
        private static readonly Vector3 Up = Vector3.up;
        private Vector3 _viewRight, _viewUp, _head;
        private const int History = 20;
        private readonly Vector3[,] _paws = new Vector3[2, History];
        private int _cursor, _samples;
        private float _time;
        private uint _jumps;
        public EmoteDefinition Emote { get; private set; }
        public float Progress => Emote == null ? 0 : Mathf.Clamp01(_time / Mathf.Max(.1f, Emote.Duration));
        public float Weight => Emote == null ? 0 : Mathf.SmoothStep(0, 1,
            Mathf.Min(_time, Emote.Duration - _time) / Mathf.Max(.04f, Emote.BlendSeconds));

        private EmoteDefinition.Pose _outgoingPose;
        private float _outgoingWeight, _outgoingDrive;
        private float Transition => Emote == null ? 1 : Ease(_time / Mathf.Max(.04f,
            Mathf.Min(Emote.Duration * .35f, Emote.BlendSeconds)));
        public float GestureDrive => Emote == null ? 0 :
            Mathf.Max(Weight * Emote.ArmDrive, _outgoingDrive * (1 - Transition));

        public EmoteDefinition.Pose SampleGesture(out float weight)
        {
            var pose = Emote.Sample(Progress);
            var trailing = Emote.Sample(Progress - Emote.FollowThrough / Mathf.Max(.1f, Emote.Duration));
            pose.Left.y = trailing.Left.y;
            pose.Right.y = trailing.Right.y;
            pose.Head = trailing.Head;
            float old = _outgoingWeight * (1 - Transition);
            float current = Mathf.Clamp01(Weight * Emote.Amplitude);
            weight = Mathf.Clamp01(old + current);
            if (old <= 0) { return pose; }

            // A new emote can take over a raised arm without going through idle.
            float blend = current / (old + current);
            pose.Left = Vector3.Lerp(_outgoingPose.Left, pose.Left, blend);
            pose.Right = Vector3.Lerp(_outgoingPose.Right, pose.Right, blend);
            pose.Chest = Vector3.Lerp(_outgoingPose.Chest, pose.Chest, blend);
            pose.Head = Vector3.Lerp(_outgoingPose.Head, pose.Head, blend);
            pose.Knees = Vector2.Lerp(_outgoingPose.Knees, pose.Knees, blend);
            return pose;
        }

        public Quaternion TailOffset(int link)
        {
            float t = Progress - link * .035f;
            float swing = Mathf.Sin(t * (Emote.Gesture == CatGesture.NineLives ? 15 : 8) - .5f);
            float curl = Mathf.Sin(t * 11);
            switch (Emote.Gesture)
            {
                case CatGesture.NapAttack:
                    swing *= .34f;
                    curl = -.62f + 1.6f * Beat(t, .83f, .09f);
                    break;
                case CatGesture.Wave: swing = .5f + .63f * Mathf.Sin(t * 31); break;
                case CatGesture.Stretch: curl = 1.2f * Beat(t, .47f, .33f); break;
                case CatGesture.TeaCeremony: swing *= .41f; curl *= .36f; break;
                case CatGesture.BeamMeUp: curl = -Beat(t, .52f, .26f); break;
            }
            float scale = Emote.TailMotion * Weight;
            return Quaternion.Euler(curl * 7 * scale, swing * (16 - link * 3) * scale, swing * -5 * scale);
        }

        public void Bind(IInventoryService inventory, ItemCatalog catalog)
        {
            Unbind();
            _actor = GetComponent<CatCombatant>();
            _actor.Initialize();
            _actor.Cosmetics = this;
            _inventory = inventory;
            _catalog = catalog;
            if (_root == null)
            {
                _root = new GameObject("Emote and effect visuals");
                _root.transform.SetParent(transform, false);
                _ink = new AbilityInk(_root, _actor.Settings.AbilityInk);
            }
            _inventory.ItemEquipped += RefreshSlot;
            _inventory.ItemUnequipped += RefreshSlot;
            _actor.KnockedOut += OnKnockout;
            _actor.Motor.Warped += Clear;
            RefreshSlot(default, null);
        }

        public void Unbind()
        {
            if (_inventory != null)
            {
                _inventory.ItemEquipped -= RefreshSlot;
                _inventory.ItemUnequipped -= RefreshSlot;
            }
            if (_actor != null)
            {
                _actor.KnockedOut -= OnKnockout;
                if (_actor.Motor != null) { _actor.Motor.Warped -= Clear; }
                if (_actor.Cosmetics == this) { _actor.Cosmetics = null; }
            }
            _inventory = null;
            _catalog = null;
            System.Array.Clear(_equipped, 0, _equipped.Length);
            Clear();
        }

        private void OnDisable() => Clear();
        private void OnDestroy()
        {
            Unbind();
            _ink?.Dispose();
            if (_root != null) { Destroy(_root); }
        }

        private void Clear()
        {
            StopGesture();
            _stepSilence = 0;
            for (int i = 1; i < _voices.Length; i++)
            {
                if (_voices[i] != null) { _voices[i].Stop(); }
            }
            _nextMark = _count = 0;
            System.Array.Clear(_marks, 0, _marks.Length);
            _hasStamp = false;
            _nextFoot = 0;
            if (_root != null) { _ink?.Hide(); }
        }

        private void RefreshSlot(EquipmentSlotId slot, string itemId)
        {
            // Re-read the final slot state on swaps and unequips.
            for (int i = 0; i < _equipped.Length; i++)
            {
                var key = new EquipmentSlotId((EquipmentSlotType)((int)EquipmentSlotType.EffectWin + i));
                _equipped[i] = _inventory.TryGetEquipped(key, out string id) &&
                    _catalog.TryGetDefinition(id, out var def) && def is EffectDefinition fx &&
                    (int)fx.TriggerType == i ? fx : null;
            }
        }

        private bool CanPose()
        {
            var motor = _actor.Motor;
            var rig = motor.PhysicalActor;
            return isActiveAndEnabled && _actor.CanAct && !_actor.Anchored && !motor.Suspended &&
                rig != null && !rig.Fallen && !rig.PunchActive && rig.ActiveGripCount == 0 &&
                motor.MoveIntent.sqrMagnitude < .01f;
        }

        public bool TryPlay(string id)
        {
            if (_inventory == null || !_inventory.IsOwned(id) || !_catalog.TryGetDefinition(id, out var item) ||
                item is not EmoteDefinition emote || !CanPose() || !_actor.Motor.PhysicalActor.TryGetFootContact(out _) ||
                (Emote != null && (Emote == emote || _time < .35f))) { return false; }
            if (Emote != null)
            {
                _outgoingDrive = GestureDrive;
                _outgoingPose = SampleGesture(out float weight);
                _outgoingWeight = weight;
            }
            else { _outgoingWeight = _outgoingDrive = 0; }
            _samples = _cursor = 0;
            _time = 0;
            _jumps = _actor.Motor.PhysicalActor.AcceptedJumps;
            StopGesture();
            Emote = emote;
            Voice(0, emote.Media);
            return true;
        }

        private void OnKnockout(CatCombatant actor)
        {
            StopGesture();
            PlayEffect(EffectTriggerType.Knockout);
        }

        internal void ShowHit(CatCombatant target)
        {
            var rig = target.Motor.PhysicalActor;
            if (rig == null) { return; }
            var direction = Vector3.ProjectOnPlane(transform.position - target.transform.position, Up).normalized;
            Add(_equipped[(int)EffectTriggerType.Hit], rig.Pelvis.position + Up * .33f + direction * .31f);
        }

        public void PlayEffect(EffectTriggerType trigger)
        {
            if (_inventory == null || _actor.Motor.PhysicalActor == null) { return; }
            Add(_equipped[(int)trigger], _actor.Motor.PhysicalActor.Pelvis.position);
        }

        private void Add(EffectDefinition item, Vector3 point, int side = 0, Vector3 travel = default, Vector3 normal = default)
        {
            if (item == null || !isActiveAndEnabled) { return; }
            if (_marks[_nextMark].Item == null) { _count++; }
            _marks[_nextMark] = new Mark { Item = item, Point = point, Forward = _actor.Motor.Aim, Side = side,
                Travel = travel.sqrMagnitude > .01f ? travel : -_actor.Motor.Aim,
                Normal = normal.sqrMagnitude > .01f ? normal.normalized : Up };
            EffectSound(item);
            _nextMark = (_nextMark + 1) % _marks.Length;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private int _preview;
        public void PreviewNextEffect()
        {
            if (_catalog == null || _actor.Motor.PhysicalActor == null) { return; }
            var items = _catalog.Items;
            for (int i = 0; i < items.Count; i++)
            {
                _preview %= items.Count;
                var entry = items[_preview++];
                if (entry.Category != ItemCategory.Effect || !_inventory.IsOwned(entry.ItemId) ||
                    !_catalog.TryGetDefinition(entry.ItemId, out var item) || item is not EffectDefinition fx) { continue; }
                var rig = _actor.Motor.PhysicalActor;
                if (fx.TriggerType is EffectTriggerType.Footsteps or EffectTriggerType.Trail)
                {
                    for (int side = 0; side < 2; side++)
                    {
                        if (rig.TryGetFootContact(out var floor))
                        {
                            var f = _actor.Motor.Aim;
                            var mid = rig.Pelvis.position;
                            mid.y = floor.y;
                            Add(fx, mid - f * (.55f + side * .35f) + Vector3.Cross(Up, f) * (.18f * (2 * side - 1)), side);
                        }
                    }
                }
                else
                {
                    var aim = _actor.Motor.Aim;
                    var offset = fx.TriggerType == EffectTriggerType.Hit ? Vector3.Cross(Up, aim) * .68f + Up * .29f : Vector3.zero;
                    Add(fx, rig.Pelvis.position - aim * .55f + offset);
                }
                return;
            }
        }
#endif

        // Called by the same fixed step that supplies physical foot contacts and joint targets.
        public void Tick(float dt, bool interrupt, int supportMask, Vector3 left, Vector3 right, Vector3 head,
            Vector3 leftNormal, Vector3 rightNormal)
        {
            _head = head;
            _stepSilence -= dt;
            if (_inventory == null || !isActiveAndEnabled) { return; }
            var rig = _actor.Motor.PhysicalActor;
            if (Emote != null)
            {
                _time += dt;
                if (_time >= Emote.Duration || interrupt || !CanPose() || rig.AcceptedJumps != _jumps)
                { StopGesture(); }
                else if (Emote.PawTrail > 0)
                {
                    _cursor = (_cursor + 1) % History;
                    _samples = Mathf.Min(History, _samples + 1);
                    _paws[0, _cursor] = rig.PawPosition(0);
                    _paws[1, _cursor] = rig.PawPosition(1);
                }
            }
            for (int i = 0; i < _marks.Length && _count > 0; i++)
            {
                ref var mark = ref _marks[i];
                if (mark.Item == null) { continue; }
                mark.Age += dt;
                if (mark.Age < mark.Item.Duration) { continue; }
                mark = default;
                _count--;
            }
            var steps = _equipped[(int)EffectTriggerType.Footsteps];
            var trail = _equipped[(int)EffectTriggerType.Trail];
            if ((steps == null && trail == null) || rig == null || rig.Fallen ||
                _actor.Motor.MoveIntent.sqrMagnitude < .01f || supportMask == 0) { return; }

            // Contacts can persist across strides. Space stamps by actual travel and
            // prefer alternating feet, even when only one foot has continuous support.
            var center = rig.Pelvis.position;
            var delta = center - _lastStamp;
            float travel = delta.x * delta.x + delta.z * delta.z;
            if (_hasStamp && travel < .52f * .52f) { return; }
            int side = _nextFoot;
            if ((supportMask & (1 << side)) == 0)
            {
                if (_hasStamp && travel < .86f * .86f) { return; }
                side = 1 - side;
            }
            var point = side == 0 ? left : right;
            _lastStamp = center;
            _hasStamp = true;
            _nextFoot = 1 - side;
            var normal = side == 0 ? leftNormal : rightNormal;
            var travelDirection = -Vector3.ProjectOnPlane(_actor.Motor.MoveIntent, normal).normalized;
            Add(steps, point, side, travelDirection, normal);
            Add(trail, point, side, travelDirection, normal);
        }

        private void LateUpdate()
        {
            if (_inventory == null || _ink == null) { return; }
            if (_lastMix >= 0) { RefreshMix(); }
            if (_count == 0 && Emote == null) { _ink.Hide(); return; }
            // Face small glyphs and smoke toward the active camera even in orbit view.
            var camera = Camera.main;
            var rotation = camera != null ? camera.transform.rotation : transform.rotation;
            _viewRight = rotation * Vector3.right;
            _viewUp = rotation * Up;
            _ink.Begin();
            foreach (var mark in _marks)
            {
                if (mark.Item != null) { DrawMark(mark); }
            }
            if (Emote != null) { DrawGesture(); }
            _ink.End();
        }
    }
}
