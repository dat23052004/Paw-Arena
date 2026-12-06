using System;
using System.Collections.Generic;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Source-equivalent XYZ drivers evaluated after actual visual mapping, never from desired physics targets.</summary>
    public sealed class RuntimeCorrectives
    {
        [Serializable] public sealed class Source { public string version, mappingHash, basisHash; public Driver[] drivers; }
        [Serializable] public sealed class Driver
        { public string name, bone, expression, fcurve; public int axis; public float minimum, maximum; public float[] basis; }
        private readonly SkinnedMeshRenderer _skin;
        private readonly Driver[] _drivers;
        private readonly CorrectiveExpression[] _expressions;
        private readonly Transform[] _bones;
        private readonly Quaternion[] _rest;
        private readonly Matrix4x4[] _basis, _inverseBasis;
        private readonly int[] _indices;
        public int ActiveCount { get; private set; }
        public int Count => _indices.Length;

        public RuntimeCorrectives(TextAsset source, SkinnedMeshRenderer skin, ExperimentalPhysicsPresentation.Binding[] bindings)
        {
            if (source == null) { throw new ArgumentNullException(nameof(source)); }
            _drivers = JsonUtility.FromJson<Source>(source.text).drivers;
            if (_drivers == null || _drivers.Length != 72 || skin.sharedMesh.blendShapeCount != 72)
            { throw new InvalidOperationException("Expected 72 source drivers and imported shapes."); }
            _skin = skin; _expressions = new CorrectiveExpression[72]; _bones = new Transform[72];
            _rest = new Quaternion[72]; _basis = new Matrix4x4[72]; _inverseBasis = new Matrix4x4[72]; _indices = new int[72];
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < 72; i++)
            {
                var driver = _drivers[i];
                if (!names.Add(driver.name) || driver.axis < 0 || driver.axis > 2 || driver.basis.Length != 9 ||
                    driver.fcurve != "VERIFIED_IDENTITY_BEZIER_LINEAR_EXTRAPOLATION")
                { throw new InvalidOperationException("Unsupported or duplicate corrective source."); }
                _indices[i] = skin.sharedMesh.GetBlendShapeIndex(driver.name);
                if (_indices[i] < 0) { throw new InvalidOperationException("Missing corrective: " + driver.name); }
                foreach (var binding in bindings)
                { if (binding.Bone.name == driver.bone) { _bones[i] = binding.Bone; _rest[i] = binding.LocalRotation; break; } }
                if (_bones[i] == null) { throw new InvalidOperationException("Missing driver bone: " + driver.bone); }
                _basis[i] = Matrix4x4.identity;
                for (var r = 0; r < 3; r++) { for (var c = 0; c < 3; c++) { _basis[i][r, c] = driver.basis[r * 3 + c]; } }
                _inverseBasis[i] = _basis[i].inverse; _expressions[i] = new CorrectiveExpression(driver.expression);
                if (skin.sharedMesh.GetBlendShapeFrameCount(_indices[i]) != 1 ||
                    Mathf.Abs(skin.sharedMesh.GetBlendShapeFrameWeight(_indices[i], 0) - 100) > .001f)
                { throw new InvalidOperationException("Unsupported imported corrective frame convention."); }
            }
        }

        /// <summary>Blender XYZ decomposition of a proper rotation matrix (Rz * Ry * Rx); principal branch.</summary>
        public static Vector3 SourceXyz(Matrix4x4 m)
        {
            var cy = Mathf.Sqrt(m.m00 * m.m00 + m.m10 * m.m10);
            return cy > 1e-6f ? new Vector3(Mathf.Atan2(m.m21, m.m22), Mathf.Atan2(-m.m20, cy), Mathf.Atan2(m.m10, m.m00)) :
                new Vector3(Mathf.Atan2(-m.m12, m.m11), Mathf.Atan2(-m.m20, cy), 0);
        }
        public void Evaluate()
        {
            ActiveCount = 0;
            for (var i = 0; i < 72; i++)
            {
                var delta = Matrix4x4.Rotate(Quaternion.Inverse(_rest[i]) * _bones[i].localRotation);
                var angles = SourceXyz(_inverseBasis[i] * delta * _basis[i]);
                var value = Mathf.Clamp(_expressions[i].Evaluate(angles[_drivers[i].axis]), _drivers[i].minimum, _drivers[i].maximum);
                _skin.SetBlendShapeWeight(_indices[i], value * 100);
                if (value > .0001f) { ActiveCount++; }
            }
        }
    }
}
