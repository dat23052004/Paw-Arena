using System;
using System.Globalization;
using System.IO;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEngine;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Opt-in, read-only per-tick joint telemetry for disposable physics tests.</summary>
    public sealed class R06JointTrace : IDisposable
    {
        private readonly StreamWriter _writer;
        private readonly Rigidbody[] _children;
        private readonly ConfigurableJoint[] _joints;
        private readonly StreamWriter _contacts;
        private readonly R06ContactTrace[] _recorders;
        public string Path { get; }

        public R06JointTrace(string scenario, ConfigurableJoint[] joints)
        {
            Directory.CreateDirectory(R06PhysicsRigBuilder.Output);
            Path = R06PhysicsRigBuilder.Output + "/JointTrace_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "_" + scenario + ".csv";
            _writer = new StreamWriter(Path);
            _joints = joints;
            _children = new Rigidbody[joints.Length];
            for (var i = 0; i < joints.Length; i++) { _children[i] = joints[i].GetComponent<Rigidbody>(); }
            _contacts = new StreamWriter(Path.Replace(".csv", "_Contacts.csv"));
            _contacts.WriteLine("step,bodyIndex,body,otherIndex,other,impulseNs,relativeSpeed,contactDepth");
            var bodies = _children.Concat(joints.Select(j => j.connectedBody)).Distinct().ToArray();
            _recorders = new R06ContactTrace[bodies.Length];
            for (var i = 0; i < bodies.Length; i++)
            { _recorders[i] = bodies[i].gameObject.AddComponent<R06ContactTrace>(); _recorders[i].Configure(_contacts, i); }
            _writer.WriteLine("step,jointIndex,joint,anchorError,twist,swing,childOmega,parentOmega,force,torque,childX,childY,childZ,parentX,parentY,parentZ,qX,qY,qZ,qW,relativeOmegaX,relativeOmegaY,relativeOmegaZ,limitLow,limitHigh,contactDistance");
        }

        public void Sample(int step)
        {
            for (var i = 0; i < _joints.Length; i++)
            {
                var joint = _joints[i]; var child = _children[i]; var parent = joint.connectedBody;
                var relative = Quaternion.Inverse(parent.rotation) * child.rotation;
                var qv = new Vector3(relative.x, relative.y, relative.z);
                var twist = Mathf.DeltaAngle(0, 2 * Mathf.Atan2(Vector3.Dot(qv, joint.axis), relative.w) * Mathf.Rad2Deg);
                var swing = Vector3.Angle(joint.axis, relative * joint.axis);
                var omega = Quaternion.Inverse(parent.rotation) * (child.angularVelocity - parent.angularVelocity);
                var error = Vector3.Distance(child.position + child.rotation * joint.anchor, parent.position + parent.rotation * joint.connectedAnchor);
                _writer.Write(step + "," + i + "," + joint.name);
                foreach (var value in new[] { error, twist, swing, child.angularVelocity.magnitude, parent.angularVelocity.magnitude,
                    joint.currentForce.magnitude, joint.currentTorque.magnitude, child.position.x, child.position.y, child.position.z,
                    parent.position.x, parent.position.y, parent.position.z, relative.x, relative.y, relative.z, relative.w,
                    omega.x, omega.y, omega.z, -joint.highAngularXLimit.limit, -joint.lowAngularXLimit.limit, joint.lowAngularXLimit.contactDistance })
                { _writer.Write("," + value.ToString("R", CultureInfo.InvariantCulture)); }
                _writer.WriteLine();
            }
        }

        public void PrepareStep(int step) { foreach (var recorder in _recorders) { recorder.Step = step; } }
        public void Dispose() { _writer.Dispose(); _contacts.Dispose(); }
    }
}
