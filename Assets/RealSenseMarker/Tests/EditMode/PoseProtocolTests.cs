using NUnit.Framework;
using UnityEngine;

namespace RealSenseMarker.Tests
{
    public sealed class PoseProtocolTests
    {
        [Test]
        public void ParseTrackedPacket_ReadsAllProtocolFields()
        {
            const string json = "{\"protocol_version\":1,\"sequence\":12,\"timestamp_ms\":34,\"marker_id\":8,\"tracked\":true,\"position_mm\":[100,200,300],\"rotation_row_major\":[1,0,0,0,1,0,0,0,1],\"reprojection_error_px\":0.25}";

            Assert.That(PosePacket.TryParse(json, out var packet, out var error), Is.True, error);
            Assert.That(packet.sequence, Is.EqualTo(12));
            Assert.That(packet.marker_id, Is.EqualTo(8));
            Assert.That(packet.position_mm, Has.Length.EqualTo(3));
            Assert.That(packet.rotation_row_major, Has.Length.EqualTo(9));
        }

        [Test]
        public void ParseLostPacket_DoesNotRequirePoseArrays()
        {
            const string json = "{\"protocol_version\":1,\"sequence\":13,\"timestamp_ms\":35,\"marker_id\":8,\"tracked\":false}";

            Assert.That(PosePacket.TryParse(json, out var packet, out var error), Is.True, error);
            Assert.That(packet.tracked, Is.False);
        }

        [Test]
        public void PositionMapping_TablePositiveYBecomesUnityPositiveZ()
        {
            var unity = PoseCoordinateConverter.TableMillimetresToUnityMetres(
                new[] { 100f, 200f, 300f });

            Assert.That(unity.x, Is.EqualTo(0.1f).Within(0.000001f));
            Assert.That(unity.y, Is.EqualTo(0.3f).Within(0.000001f));
            Assert.That(unity.z, Is.EqualTo(0.2f).Within(0.000001f));
        }

        [Test]
        public void IdentityTableRotation_BecomesIdentityUnityRotation()
        {
            var identity = new[] { 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f };

            Assert.That(
                PoseCoordinateConverter.TryTableRotationToUnity(identity, out var rotation, out var error),
                Is.True,
                error);

            AssertVector(rotation * Vector3.right, Vector3.right);
            AssertVector(rotation * Vector3.up, Vector3.up);
            AssertVector(rotation * Vector3.forward, Vector3.forward);
        }

        [Test]
        public void PositiveNinetyDegreeTableZRotation_MapsToUnityYRotation()
        {
            // Python 桌面坐标绕 +Z 正转 90°：局部 +X 会转到桌面 +Y。
            var tableRotationZ90 = new[] { 0f, -1f, 0f, 1f, 0f, 0f, 0f, 0f, 1f };

            Assert.That(
                PoseCoordinateConverter.TryTableRotationToUnity(
                    tableRotationZ90,
                    out var rotation,
                    out var error),
                Is.True,
                error);

            // Table +Y 对应 Unity +Z，因此 Unity 物体的局部 +X 也必须转到 +Z。
            AssertVector(rotation * Vector3.right, Vector3.forward);
            AssertVector(rotation * Vector3.up, Vector3.up);
            AssertVector(rotation * Vector3.forward, Vector3.left);
        }

        [Test]
        public void InvalidRotationMatrix_IsRejected()
        {
            var invalid = new[] { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f };

            Assert.That(
                PoseCoordinateConverter.TryTableRotationToUnity(invalid, out _, out _),
                Is.False);
        }

        private static void AssertVector(Vector3 actual, Vector3 expected)
        {
            Assert.That(Vector3.Distance(actual, expected), Is.LessThan(0.0001f));
        }
    }
}
