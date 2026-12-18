using System;
using UnityEngine;

namespace SommyartGT.Racing
{
    /// <summary>
    /// The racing line of a circuit: centre-line samples (from the Blender track export),
    /// distances along the lap, grid slots and drivable width. Answers "how far round the lap
    /// is this point" for lap timing, race positions, AI, the mini-map and respawns.
    /// </summary>
    public class TrackLayout : MonoBehaviour
    {
        [Serializable]
        public struct GridSlot
        {
            public Vector3 position;
            public float yaw;
        }

        public string trackId = "LagosGrandExpressway";
        public string displayName = "Lagos Grand Expressway";
        [Tooltip("Credit the track's data needs on screen, such as the OpenStreetMap licence line")]
        public string attribution = "";
        public float roadWidth = 16f;
        public float drivableHalfWidth = 10.5f;
        public Vector3[] centre = Array.Empty<Vector3>();
        public GridSlot[] grid = Array.Empty<GridSlot>();
        [Tooltip("Number of checkpoints a lap is split into")] public int checkpointCount = 24;

        public float Length { get; private set; }
        public int Count => centre.Length;
        private float[] _distance;

        private void Awake() => Build();

        /// <summary>Precomputes distances. Called automatically; tests call it directly.</summary>
        public void Build()
        {
            int n = centre.Length;
            _distance = new float[n + 1];
            for (int i = 1; i <= n; i++)
            {
                _distance[i] = _distance[i - 1] + Vector3.Distance(centre[i - 1], centre[i % n]);
            }
            Length = _distance[n];
        }

        private void EnsureBuilt()
        {
            if (_distance == null || _distance.Length != centre.Length + 1) Build();
        }

        public float DistanceAtIndex(int i)
        {
            EnsureBuilt();
            return _distance[((i % Count) + Count) % Count];
        }

        /// <summary>
        /// Nearest point on the centre line. Searches near <paramref name="hint"/> (the last known
        /// sample index) when it is valid, else the whole lap. Returns the lap distance, the signed
        /// lateral offset (positive = right of the centre line) and the segment index.
        /// </summary>
        public float Project(Vector3 position, ref int hint, out float lateral)
        {
            EnsureBuilt();
            int n = Count;
            int start = 0, count = n;
            if (hint >= 0 && hint < n)
            {
                start = hint - 25;
                count = 50;
            }
            float best = float.MaxValue;
            int bestIndex = 0;
            float bestT = 0f;
            for (int k = 0; k < count; k++)
            {
                int i = ((start + k) % n + n) % n;
                Vector3 a = centre[i], b = centre[(i + 1) % n];
                Vector3 ab = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(position - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                float d = (a + ab * t - position).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    bestIndex = i;
                    bestT = t;
                }
            }
            hint = bestIndex;
            Vector3 p0 = centre[bestIndex], p1 = centre[(bestIndex + 1) % n];
            Vector3 dir = (p1 - p0).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 onLine = Vector3.Lerp(p0, p1, bestT);
            lateral = Vector3.Dot(position - onLine, right);
            return _distance[bestIndex] + (_distance[bestIndex + 1] - _distance[bestIndex]) * bestT;
        }

        /// <summary>Point on the centre line at a lap distance (wraps).</summary>
        public Vector3 PointAt(float distance)
        {
            EnsureBuilt();
            int i = IndexAt(distance, out float t);
            return Vector3.Lerp(centre[i], centre[(i + 1) % Count], t);
        }

        /// <summary>Unit direction of travel at a lap distance.</summary>
        public Vector3 DirectionAt(float distance)
        {
            int i = IndexAt(distance, out _);
            return (centre[(i + 1) % Count] - centre[i]).normalized;
        }

        /// <summary>Horizontal turn rate in radians per metre around a lap distance (+ = right).</summary>
        public float CurvatureAt(float distance, float span = 12f)
        {
            Vector3 a = DirectionAt(distance - span);
            Vector3 b = DirectionAt(distance + span);
            a.y = 0f; b.y = 0f;
            float angle = Vector3.SignedAngle(a, b, Vector3.up) * Mathf.Deg2Rad;
            return angle / (2f * span);
        }

        public int IndexAt(float distance, out float t)
        {
            EnsureBuilt();
            distance = Mathf.Repeat(distance, Length);
            int lo = 0, hi = Count;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (_distance[mid] <= distance) lo = mid; else hi = mid;
            }
            float seg = Mathf.Max(1e-4f, _distance[lo + 1] - _distance[lo]);
            t = (distance - _distance[lo]) / seg;
            return lo;
        }

        /// <summary>Signed distance from a to b along the lap, in (-L/2, L/2].</summary>
        public float Delta(float a, float b)
        {
            float d = Mathf.Repeat(b - a, Length);
            return d > Length * 0.5f ? d - Length : d;
        }

        /// <summary>Safe pose on the centre line for respawning a car at a lap distance.</summary>
        public Pose RespawnPose(float distance, float lateral = 0f)
        {
            Vector3 dir = DirectionAt(distance);
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 p = PointAt(distance) + right * Mathf.Clamp(lateral, -roadWidth * 0.35f, roadWidth * 0.35f);
            return new Pose(p + Vector3.up * 0.6f, Quaternion.LookRotation(dir, Vector3.up));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            for (int i = 0; i < centre.Length; i++) Gizmos.DrawLine(centre[i], centre[(i + 1) % centre.Length]);
            Gizmos.color = Color.green;
            foreach (GridSlot g in grid) Gizmos.DrawWireCube(g.position, new Vector3(2f, 1f, 4.5f));
        }
    }
}
