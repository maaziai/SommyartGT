using SommyartGT.Core;
using UnityEngine;

namespace SommyartGT.Vehicles
{
    /// <summary>
    /// Visual feedback for one car: skid marks and tyre smoke when the tyres slide, sparks when
    /// the body hits something. All built from code; skid marks share one
    /// pooled mesh per car so they stay cheap on low-end PCs and phones.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class CarEffects : MonoBehaviour
    {
        public int maxSkidQuads = 600;
        public float skidWidth = 0.24f;
        [Tooltip("Hits on this car shake the camera (players' cars only)")]
        public bool shakesCamera;

        private VehicleController _car;
        private ParticleSystem _smoke, _sparks;
        private Mesh _skidMesh;
        private Vector3[] _verts;
        private Color32[] _colours;
        private int _next;

        /// <summary>Skid mark segments laid so far (for tests and debugging).</summary>
        public int SkidSegments { get; private set; }

        /// <summary>Sparks emitted so far.</summary>
        public int SparkBursts { get; private set; }
        private readonly Vector3[] _lastPos = new Vector3[4];
        private readonly bool[] _wasSkidding = new bool[4];
        private static Material _skidMaterial, _particleMaterial;

        private void Awake()
        {
            _car = GetComponent<VehicleController>();
        }

        private void Start()
        {
            _smoke = MakeSmoke();
            _sparks = MakeSparks();
            BuildSkidMesh();
            _car.Impact += OnImpact;
        }

        private void OnDestroy()
        {
            if (_car != null) _car.Impact -= OnImpact;
            if (_skidMesh != null) Destroy(_skidMesh);
        }

        private static Material ParticleMaterial()
        {
            if (_particleMaterial == null)
            {
                // The shader ships with the game through Resources/Effects/M_ParticleUnlit (see TrackBuilder).
                var template = Resources.Load<Material>("Effects/M_ParticleUnlit");
                _particleMaterial = template != null ? new Material(template)
                    : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                _particleMaterial.SetFloat("_Surface", 1f);
                _particleMaterial.SetFloat("_Blend", 0f);
                _particleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _particleMaterial.renderQueue = 3000;
                _particleMaterial.SetTexture("_BaseMap", SoftDot());
            }
            return _particleMaterial;
        }

        private static Texture2D SoftDot()
        {
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
            }
            t.Apply();
            return t;
        }

        private ParticleSystem MakeSmoke()
        {
            var go = new GameObject("TyreSmoke");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = 1.6f;
            main.startSpeed = 0.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            main.startColor = new Color(0.85f, 0.85f, 0.85f, 0.35f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Application.isMobilePlatform ? 60 : 160;
            main.gravityModifier = -0.02f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(0f, 1f) });
            colour.color = g;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = ParticleMaterial();
            ps.Play();
            return ps;
        }

        private ParticleSystem MakeSparks()
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = 0.45f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 9f);
            main.startSize = 0.06f;
            main.startColor = new Color(1f, 0.75f, 0.3f, 1f);
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.sharedMaterial = ParticleMaterial();
            ps.Play();
            return ps;
        }

        private void OnImpact(float deltaV, Vector3 point)
        {
            if (deltaV < 3f) return;
            _sparks.transform.position = point;
            _sparks.Emit(Mathf.Clamp((int)(deltaV * 4f), 6, 60));
            SparkBursts++;
            if (shakesCamera && GameSettings.CameraShake) CameraShake.Kick(Mathf.Clamp01(deltaV / 15f));
        }

        // --- Skid marks -----------------------------------------------------------------
        private void BuildSkidMesh()
        {
            if (_skidMaterial == null)
            {
                // Particle shader: transparent and uses the vertex colours the marks fade with.
                _skidMaterial = new Material(ParticleMaterial());
                _skidMaterial.SetTexture("_BaseMap", Texture2D.whiteTexture);
                _skidMaterial.renderQueue = 2990;
                _skidMaterial.SetColor("_BaseColor", Color.white);
            }
            var go = new GameObject($"SkidMarks_{name}");
            go.AddComponent<MeshFilter>().sharedMesh = _skidMesh = new Mesh { name = "SkidMarks" };
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _skidMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _verts = new Vector3[maxSkidQuads * 4];
            _colours = new Color32[maxSkidQuads * 4];
            var tris = new int[maxSkidQuads * 6];
            for (int q = 0; q < maxSkidQuads; q++)
            {
                int v = q * 4, t = q * 6;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v + 2; tris[t + 4] = v + 3; tris[t + 5] = v + 1;
            }
            _skidMesh.MarkDynamic();
            _skidMesh.vertices = _verts;
            _skidMesh.colors32 = _colours;
            _skidMesh.triangles = tris;
            _skidMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        }

        private void LateUpdate()
        {
            bool changed = false;
            float speed = _car.SpeedKmh;
            float smokeAmount = 0f;
            Vector3 smokePos = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                VehicleController.WheelTelemetry w = _car.Telemetry[i];
                float slip = Mathf.Max(Mathf.Abs(w.SidewaysSlip) * 1.3f, Mathf.Abs(w.ForwardSlip));
                bool skid = w.Grounded && speed > 8f && slip > 0.45f;
                if (skid)
                {
                    Vector3 p = w.ContactPoint + Vector3.up * 0.02f;
                    if (_wasSkidding[i] && (p - _lastPos[i]).sqrMagnitude > 0.09f)
                    {
                        AddQuad(_lastPos[i], p, Mathf.Clamp01((slip - 0.45f) * 2f));
                        _lastPos[i] = p;
                        changed = true;
                    }
                    else if (!_wasSkidding[i]) _lastPos[i] = p;
                    smokeAmount += slip;
                    smokePos = w.ContactPoint;
                }
                _wasSkidding[i] = skid;
            }
            if (changed)
            {
                _skidMesh.vertices = _verts;
                _skidMesh.colors32 = _colours;
            }
            if (smokeAmount > 0.8f && Time.deltaTime > 0f)
            {
                _smoke.transform.position = smokePos + Vector3.up * 0.3f;
                _smoke.Emit(Mathf.Clamp(Mathf.RoundToInt(smokeAmount * 40f * Time.deltaTime + Random.value), 0, 4));
            }
        }

        private void AddQuad(Vector3 a, Vector3 b, float strength)
        {
            Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized) * skidWidth * 0.5f;
            int v = _next * 4;
            _verts[v] = a - side;
            _verts[v + 1] = a + side;
            _verts[v + 2] = b - side;
            _verts[v + 3] = b + side;
            var c = new Color32(18, 18, 18, (byte)(60 + 140 * strength));
            _colours[v] = _colours[v + 1] = _colours[v + 2] = _colours[v + 3] = c;
            _next = (_next + 1) % maxSkidQuads;
            SkidSegments++;
        }
    }

    /// <summary>Small camera shake on impacts, applied by the camera rig.</summary>
    public static class CameraShake
    {
        public static float Amount { get; private set; }
        public static void Kick(float strength) => Amount = Mathf.Max(Amount, strength);
        public static void Decay(float dt) => Amount = Mathf.MoveTowards(Amount, 0f, dt * 2.5f);
    }
}
