using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEngine;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Read-only native-joint lifecycle/load observations; no changes to simulation scheduling.</summary>
    public sealed class R06GripEventTrace : IDisposable
    {
        private sealed class Entry { public ConfigurableJoint Joint; public int Id, Side; public bool Removed; }
        private readonly CharacterSimulation _holder;
        private readonly CharacterSimulation _target;
        private readonly List<Entry> _entries = new();
        private readonly StreamWriter _events, _loads;
        public R06GripEventTrace(string directory, CharacterSimulation holder, CharacterSimulation target)
        {
            _holder = holder; _target = target;
            _events = new StreamWriter(directory + "/Grip_Native_Lifecycle.csv");
            _loads = new StreamWriter(directory + "/Grip_Loads.csv");
            _events.WriteLine("holderTick,targetTick,frame,event,side,nativeId,driveInert,disconnected,holderActivation,targetActivation");
            _loads.WriteLine("holderTick,side,nativeId,target,handAnchorX,handAnchorY,handAnchorZ,targetAnchorX,targetAnchorY,targetAnchorZ,separation,relativePointSpeed,pdEstimateN,reactionN,driveCapPerAxis");
            // FirstObservedRemoved is an observation bound, not a claimed PhysX internal removal timestamp.
            holder.GripClosed += Released;
        }
        private void Released(int side, uint id, string reason)
        {
            foreach (var entry in _entries)
            {
                if (entry.Removed || entry.Side != side) { continue; }
                var j = entry.Joint;
                Event("Release_" + reason, entry, j == null || (j.xDrive.maximumForce == 0 && j.yDrive.maximumForce == 0 && j.zDrive.maximumForce == 0), j == null || j.connectedBody == null);
            }
        }
        public void Sample()
        {
            foreach (var j in _holder.GetComponentsInChildren<ConfigurableJoint>())
            {
                if (j.xMotion != ConfigurableJointMotion.Free || j.connectedBody == null) { continue; }
                if (_entries.Exists(e => e.Joint == j)) { continue; }
                var entry = new Entry { Joint = j, Id = j.GetInstanceID(), Side = j.name == "LeftHand" ? 0 : 1 };
                _entries.Add(entry); Event("FirstObservedCreated", entry, false, false);
            }
            foreach (var entry in _entries)
            {
                if (entry.Removed) { continue; }
                var j = entry.Joint;
                if (j == null) { entry.Removed = true; Event("FirstObservedRemoved", entry, true, true); continue; }
                if (j.connectedBody == null) { continue; }
                var hand = j.GetComponent<Rigidbody>(); var body = j.connectedBody;
                var a = hand.position + hand.rotation * j.anchor; var b = body.position + body.rotation * j.connectedAnchor;
                var relative = hand.GetPointVelocity(a) - body.GetPointVelocity(b);
                var force = Quaternion.Inverse(hand.rotation) * ((b - a) * j.xDrive.positionSpring - relative * j.xDrive.positionDamper);
                var cap = j.xDrive.maximumForce;
                force = new Vector3(Mathf.Clamp(force.x, -cap, cap), Mathf.Clamp(force.y, -cap, cap), Mathf.Clamp(force.z, -cap, cap));
                _loads.WriteLine(string.Join(",", _holder.PhysicsTick, entry.Side, entry.Id, body.name,
                    F(a.x), F(a.y), F(a.z), F(b.x), F(b.y), F(b.z), F(Vector3.Distance(a, b)), F(relative.magnitude),
                    F(force.magnitude), F(j.currentForce.magnitude), F(cap)));
            }
        }
        private void Event(string name, Entry entry, bool inert, bool disconnected) => _events.WriteLine(string.Join(",",
            _holder.PhysicsTick, _target.PhysicsTick, Time.frameCount, name, entry.Side, entry.Id, inert, disconnected,
            F(_holder.MuscleActivation), F(_target.MuscleActivation)));
        private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);
        public void Dispose() { _holder.GripClosed -= Released; _events.Dispose(); _loads.Dispose(); }
    }
}
