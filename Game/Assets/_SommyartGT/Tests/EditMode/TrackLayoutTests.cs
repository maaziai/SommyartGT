using NUnit.Framework;
using SommyartGT.Racing;
using UnityEngine;

namespace SommyartGT.Tests.EditMode
{
    /// <summary>TrackLayout maths on a 100 m radius circle, driven clockwise seen from above.</summary>
    public class TrackLayoutTests
    {
        private GameObject _go;
        private TrackLayout _track;
        private const float Radius = 100f;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("Track");
            _track = _go.AddComponent<TrackLayout>();
            const int n = 360;
            _track.centre = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                // Clockwise from above: start at +Z heading +X.
                float a = i / (float)n * Mathf.PI * 2f;
                _track.centre[i] = new Vector3(Mathf.Sin(a) * Radius, 0f, Mathf.Cos(a) * Radius);
            }
            _track.roadWidth = 16f;
            _track.drivableHalfWidth = 10f;
            _track.Build();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        [Test]
        public void Length_IsTheCircumference()
        {
            Assert.That(_track.Length, Is.EqualTo(2f * Mathf.PI * Radius).Within(0.5f));
        }

        [Test]
        public void Project_GivesDistanceAndSide()
        {
            int hint = -1;
            // A quarter of the way round, 3 m outside the circle (left of travel when going clockwise).
            Vector3 p = new Vector3(Radius + 3f, 0f, 0f);
            float d = _track.Project(p, ref hint, out float lateral);
            Assert.That(d, Is.EqualTo(_track.Length * 0.25f).Within(1f));
            Assert.That(lateral, Is.EqualTo(-3f).Within(0.2f), "outside of a right-hand circle is the left side");
            // Inside the circle is to the right.
            _track.Project(new Vector3(Radius - 4f, 0f, 0f), ref hint, out lateral);
            Assert.That(lateral, Is.EqualTo(4f).Within(0.2f));
        }

        [Test]
        public void Project_WithHintMatchesFullSearch()
        {
            int hint = -1;
            Vector3 p = _track.PointAt(200f) + Vector3.right * 0.5f;
            float full = _track.Project(p, ref hint, out _);
            int near = hint;
            float local = _track.Project(p, ref near, out _);
            Assert.That(local, Is.EqualTo(full).Within(0.01f));
        }

        [Test]
        public void Delta_WrapsAcrossTheLine()
        {
            float L = _track.Length;
            Assert.That(_track.Delta(L - 5f, 5f), Is.EqualTo(10f).Within(0.01f));
            Assert.That(_track.Delta(5f, L - 5f), Is.EqualTo(-10f).Within(0.01f));
        }

        [Test]
        public void CurvatureIsPositiveForRightTurns()
        {
            Assert.That(_track.CurvatureAt(100f), Is.EqualTo(1f / Radius).Within(0.002f));
        }

        [Test]
        public void RespawnPose_IsOnTheRoadFacingTravel()
        {
            Pose pose = _track.RespawnPose(50f);
            Assert.That(Vector3.Dot(pose.forward, _track.DirectionAt(50f)), Is.GreaterThan(0.99f));
            int hint = -1;
            _track.Project(pose.position, ref hint, out float lateral);
            Assert.That(Mathf.Abs(lateral), Is.LessThan(0.5f));
        }
    }
}
