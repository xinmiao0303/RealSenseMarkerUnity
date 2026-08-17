using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RealSenseMarker.Tests
{
    public sealed class DemoSceneTests
    {
        private const string ScenePath = "Assets/RealSenseMarker/Scenes/RealSenseMarkerDemo.unity";

        [Test]
        public void DemoScene_HasReceiverFollowerAndExplicitTargetReference()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Assert.That(scene.IsValid(), Is.True);

            var system = GameObject.Find("RealSense Tracking System");
            Assert.That(system, Is.Not.Null);

            var receiver = system.GetComponent<PoseTcpClient>();
            var follower = system.GetComponent<MarkerPoseFollower>();
            var overlay = system.GetComponent<PoseStatusOverlay>();
            Assert.That(receiver, Is.Not.Null);
            Assert.That(follower, Is.Not.Null);
            Assert.That(overlay, Is.Not.Null);

            var followerSerialized = new SerializedObject(follower);
            Assert.That(
                followerSerialized.FindProperty("receiver").objectReferenceValue,
                Is.SameAs(receiver));

            var target = followerSerialized.FindProperty("target").objectReferenceValue as Transform;
            Assert.That(target, Is.Not.Null);
            Assert.That(target.name, Is.EqualTo("Tracked Panel (ID 8 - 80 mm)"));
            Assert.That(target.localScale.x, Is.EqualTo(0.08f).Within(0.000001f));
            Assert.That(target.localScale.y, Is.EqualTo(0.003f).Within(0.000001f));
            Assert.That(target.localScale.z, Is.EqualTo(0.08f).Within(0.000001f));

            var tablePositiveY = GameObject.Find("Table +Y");
            Assert.That(tablePositiveY, Is.Not.Null);
            Assert.That(tablePositiveY.transform.localPosition.z, Is.GreaterThan(0f));
        }
    }
}
