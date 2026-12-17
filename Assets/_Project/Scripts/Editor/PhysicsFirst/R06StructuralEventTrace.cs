using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEngine;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Read-only completed-step telemetry. Allocations are confined to opt-in Editor diagnostics.</summary>
    public sealed class R06StructuralEventTrace : IDisposable
    {
        [Serializable] private sealed class JointSample
        {
            public string joint, parent, child, actorName, bodyState, locomotion, angularXMode, angularYMode, angularZMode;
            public int actor, grips, childContactIndex, parentContactIndex; public ulong physicsTick;
            public Vector3 parentAnchor, childAnchor, parentVelocity, childVelocity, parentOmega, childOmega;
            public Vector3 parentInertia, childInertia, force, torque, motorRequest, balanceRequest;
            public Vector3 childIntegrationResidual;
            public Quaternion actualRelative, desiredRelative, parentInertiaRotation, childInertiaRotation;
            public float separation, parentMass, childMass, stiffness, damping, forceCap, trackingError, limitViolation;
            public float twistLow, twistHigh, swingY, swingZ, estimatedDriveDemand;
            public float projectionDistance, projectionAngle, massScale, connectedMassScale;
            public bool driveDemandExceedsCap, projectionEnabled, gravity, dynamic, contactsEnabled;
        }
        [Serializable] private sealed class Frame { public int step; public float seconds; public JointSample[] joints; }
        [Serializable] private sealed class JointSummary
        {
            public string joint, parent;
            public int firstFailureStep = -1, worstStep, failedSamples, longestFailureTicks, worstAngularStep;
            public float peakAnchor, settledAnchor, peakLogicalLimitViolation;
        }
        [Serializable] private sealed class Report
        {
            public string scenario, firstJoint, worstJoint, worstAngularJoint;
            public string[] firstJoints;
            public string semantics = "Post-PhysX body poses and just-applied targets/requests; contacts in sibling CSV. Limit violation is quaternion distance to logical physical envelope (not a PhysX internal solver residual). Drive demand is a conservative PD estimate, not measured drive torque. currentTorque includes constraint reactions.";
            public int firstStep = -1, firstTransientStep = -1, worstStep = -1, samples, worstAngularStep = -1;
            public string firstTransientJoint;
            public float maximumLogicalLimitViolation;
            public float transientGateMetres = .03f, maximumSeparation, stepSeconds;
            public float maximumIntegrationResidual;
            public string projectionCaveat = "Native projection frequency/magnitude is not exposed by Unity. Integration residual = delta position - final velocity * dt; solver/contact velocity changes can also contribute, so this is not a direct projection measurement.";
            public Frame[] firstWindow, firstTransientWindow, worstWindow, angularWorstWindow;
            public JointSummary[] perJoint;
            public float initialPenetration;
            public string initialPenetrationPair;
            public string failureDurationSemantics = "Per-joint anchor >30mm before 15s, >10mm from 15s. Counts and longest contiguous duration use post-step samples. Angular violation reported separately.";
        }
        private readonly string _path;
        private readonly ConfigurableJoint[] _joints;
        private readonly Rigidbody[] _children;
        private readonly CharacterSimulation[] _actors;
        private readonly Quaternion[] _frames;
        private readonly Vector3[] _previousPositions;
        private readonly List<Frame> _samples = new();
        private readonly StreamWriter _contacts;
        private readonly R06ContactTrace[] _listeners;
        private readonly Report _report;
        private readonly int[] _failureDurations;

        public R06StructuralEventTrace(string directory, string scenario, ConfigurableJoint[] joints, float dt)
        {
            Directory.CreateDirectory(directory);
            _path = directory + "/" + scenario + "_Structural_Joint_Worst_Events.json";
            _report = new Report { scenario = scenario, stepSeconds = dt };
            _joints = joints; _children = new Rigidbody[joints.Length];
            _failureDurations = new int[joints.Length]; _report.perJoint = new JointSummary[joints.Length];
            _actors = new CharacterSimulation[joints.Length]; _frames = new Quaternion[joints.Length];
            _previousPositions = new Vector3[joints.Length];
            for (var i = 0; i < joints.Length; i++)
            {
                _children[i] = joints[i].GetComponent<Rigidbody>();
                _previousPositions[i] = _children[i].position;
                _actors[i] = joints[i].GetComponentInParent<CharacterSimulation>();
                _frames[i] = JointTargetMath.Frame(joints[i].axis, joints[i].secondaryAxis);
                _report.perJoint[i] = new JointSummary { joint = joints[i].name, parent = joints[i].connectedBody.name };
            }
            var colliders = joints[0].gameObject.scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Collider>()).ToArray();
            for (var a = 0; a < colliders.Length; a++)
            for (var b = a + 1; b < colliders.Length; b++)
            {
                var ca = colliders[a]; var cb = colliders[b];
                if (ca.attachedRigidbody == cb.attachedRigidbody || Physics.GetIgnoreCollision(ca, cb)) { continue; }
                if (Physics.ComputePenetration(ca, ca.transform.position, ca.transform.rotation, cb, cb.transform.position, cb.transform.rotation, out _, out var depth) && depth > _report.initialPenetration)
                { _report.initialPenetration = depth; _report.initialPenetrationPair = ca.name + "/" + cb.name; }
            }
            _contacts = new StreamWriter(directory + "/" + scenario + "_Contacts.csv");
            _contacts.WriteLine("step,bodyIndex,body,otherIndex,other,impulseNs,relativeSpeed,contactDepth");
            var bodies = _children.Concat(joints.Select(j => j.connectedBody)).Distinct().ToArray();
            _listeners = new R06ContactTrace[bodies.Length];
            for (var i = 0; i < bodies.Length; i++)
            { _listeners[i] = bodies[i].gameObject.AddComponent<R06ContactTrace>(); _listeners[i].Configure(_contacts, i); }
        }

        public void PrepareStep(int step)
        { foreach (var listener in _listeners) { listener.Step = step; } }

        public void Sample(int step)
        {
            var frame = new Frame { step = step, seconds = (step + 1) * _report.stepSeconds, joints = new JointSample[_joints.Length] };
            for (var i = 0; i < _joints.Length; i++)
            {
                var j = _joints[i]; var child = _children[i]; var parent = j.connectedBody; var actor = _actors[i];
                var actual = Quaternion.Inverse(parent.rotation) * child.rotation;
                var desired = _frames[i] * Quaternion.Inverse(j.targetRotation) * Quaternion.Inverse(_frames[i]);
                var limits = new Vector4(-j.highAngularXLimit.limit, -j.lowAngularXLimit.limit, j.angularYLimit.limit, j.angularZLimit.limit);
                var bounded = JointTargetMath.Clamp(actual, Quaternion.identity, _frames[i], limits,
                    j.angularYMotion == ConfigurableJointMotion.Locked, 0, out _);
                var drive = j.rotationDriveMode == RotationDriveMode.Slerp ? j.slerpDrive : j.angularXDrive;
                var row = new JointSample
                {
                    joint = child.name, child = child.name, parent = parent.name, actor = actor == null ? child.transform.root.GetInstanceID() : actor.GetInstanceID(), physicsTick = actor?.PhysicsTick ?? (ulong)(step + 1),
                    actorName = actor == null ? child.transform.root.name : actor.name,
                    childContactIndex = child.GetComponent<R06ContactTrace>().BodyIndex, parentContactIndex = parent.GetComponent<R06ContactTrace>().BodyIndex,
                    bodyState = actor == null ? "PurePhysX" : actor.BodyCondition.ToString(), locomotion = actor?.Motion?.State.ToString() ?? "Passive", grips = actor?.ActiveGripCount ?? 0,
                    parentAnchor = parent.position + parent.rotation * j.connectedAnchor, childAnchor = child.position + child.rotation * j.anchor,
                    parentVelocity = parent.linearVelocity, childVelocity = child.linearVelocity, parentOmega = parent.angularVelocity, childOmega = child.angularVelocity,
                    parentMass = parent.mass, childMass = child.mass, parentInertia = parent.inertiaTensor, childInertia = child.inertiaTensor,
                    parentInertiaRotation = parent.inertiaTensorRotation, childInertiaRotation = child.inertiaTensorRotation,
                    actualRelative = actual, desiredRelative = desired, stiffness = drive.positionSpring, damping = drive.positionDamper, forceCap = drive.maximumForce,
                    force = j.currentForce, torque = j.currentTorque, motorRequest = actor?.Motion?.MotorForce ?? Vector3.zero,
                    balanceRequest = actor?.Motion?.BalanceTorque ?? Vector3.zero, trackingError = Quaternion.Angle(actual, desired),
                    limitViolation = Quaternion.Angle(actual, bounded), twistLow = limits.x, twistHigh = limits.y, swingY = limits.z, swingZ = limits.w,
                    projectionEnabled = j.projectionMode != JointProjectionMode.None, gravity = child.useGravity && parent.useGravity,
                    contactsEnabled = child.detectCollisions && parent.detectCollisions,
                    angularXMode = j.angularXMotion.ToString(), angularYMode = j.angularYMotion.ToString(), angularZMode = j.angularZMotion.ToString(),
                    projectionDistance = j.projectionDistance, projectionAngle = j.projectionAngle, massScale = j.massScale, connectedMassScale = j.connectedMassScale,
                    dynamic = !child.isKinematic && !parent.isKinematic
                };
                row.separation = Vector3.Distance(row.parentAnchor, row.childAnchor);
                row.childIntegrationResidual = child.position - _previousPositions[i] - child.linearVelocity * _report.stepSeconds;
                _previousPositions[i] = child.position;
                _report.maximumIntegrationResidual = Mathf.Max(_report.maximumIntegrationResidual, row.childIntegrationResidual.magnitude);
                row.estimatedDriveDemand = drive.positionSpring * row.trackingError * Mathf.Deg2Rad + drive.positionDamper * (row.childOmega - row.parentOmega).magnitude;
                row.driveDemandExceedsCap = drive.maximumForce > 0 && row.estimatedDriveDemand > drive.maximumForce;
                var gate = step * _report.stepSeconds >= 15 ? .01f : _report.transientGateMetres;
                var summary = _report.perJoint[i];
                if (row.separation > summary.peakAnchor) { summary.peakAnchor = row.separation; summary.worstStep = step; }
                if (step * _report.stepSeconds >= 15) { summary.settledAnchor = Mathf.Max(summary.settledAnchor, row.separation); }
                if (row.limitViolation > summary.peakLogicalLimitViolation)
                { summary.peakLogicalLimitViolation = row.limitViolation; summary.worstAngularStep = step; }
                if (row.limitViolation > _report.maximumLogicalLimitViolation)
                { _report.maximumLogicalLimitViolation = row.limitViolation; _report.worstAngularStep = step; _report.worstAngularJoint = row.joint; }
                _failureDurations[i] = row.separation > gate ? _failureDurations[i] + 1 : 0;
                if (row.separation > gate)
                {
                    summary.failedSamples++;
                    if (summary.firstFailureStep < 0) { summary.firstFailureStep = step; }
                    summary.longestFailureTicks = Mathf.Max(summary.longestFailureTicks, _failureDurations[i]);
                }
                if (_report.firstStep < 0 && row.separation > gate)
                { _report.firstStep = step; _report.firstJoint = row.joint; }
                if (_report.firstTransientStep < 0 && row.separation > _report.transientGateMetres)
                { _report.firstTransientStep = step; _report.firstTransientJoint = row.actorName + "/" + row.joint; }
                if (row.separation > _report.maximumSeparation)
                { _report.maximumSeparation = row.separation; _report.worstStep = step; _report.worstJoint = row.joint; }
                frame.joints[i] = row;
            }
            if (_report.firstStep == step)
            { _report.firstJoints = frame.joints.Where(j => j.separation > (step * _report.stepSeconds >= 15 ? .01f : _report.transientGateMetres)).Select(j => j.joint).ToArray(); }
            _samples.Add(frame);
        }

        public void Dispose()
        {
            foreach (var listener in _listeners) { if (listener != null) { listener.Configure(null, -1); } }
            _contacts.Dispose();
            _report.samples = _samples.Count;
            _report.firstWindow = Window(_report.firstStep); _report.worstWindow = Window(_report.worstStep);
            _report.firstTransientWindow = Window(_report.firstTransientStep);
            _report.angularWorstWindow = Window(_report.worstAngularStep);
            File.WriteAllText(_path, JsonUtility.ToJson(_report, true));
        }
        private Frame[] Window(int step) => step < 0 ? Array.Empty<Frame>() : _samples.Where(f => Math.Abs(f.step - step) <= 10).ToArray();
    }
}
