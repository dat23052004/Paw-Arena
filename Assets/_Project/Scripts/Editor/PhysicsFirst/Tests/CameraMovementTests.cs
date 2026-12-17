using NUnit.Framework;
using PawArena.Gameplay.Player;
using UnityEngine;

namespace PawArena.Editor.PhysicsFirst.Tests
{
    public sealed class CameraMovementTests
    {
        [Test]
        public void CameraRelativeMovement_PreservesFourDirectionsAtAnyYaw_AndCapsDiagonals()
        {
            foreach (var yaw in new[] { 0f, 90f, 180f, 270f })
            {
                var rotation = Quaternion.Euler(0, yaw, 0);
                foreach (var input in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right, Vector2.one, new Vector2(.2f, .3f) })
                {
                    var expected = rotation * new Vector3(input.x, 0, input.y).normalized * Mathf.Min(1, input.magnitude);
                    var actual = CatPlayerController.CameraRelativeInput(input, rotation * Quaternion.Euler(75, 0, 0) * Vector3.forward);
                    Assert.That(Vector2.Distance(actual, new Vector2(expected.x, expected.z)), Is.LessThan(.0001f));
                    Assert.That(actual.magnitude, Is.LessThanOrEqualTo(1.0001f));
                }
            }
            Assert.That(CatPlayerController.CameraRelativeInput(Vector2.up, Vector3.up), Is.EqualTo(Vector2.up));
        }
    }
}
