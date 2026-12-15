using UnityEngine;

namespace SommyartGT.Environment
{
    /// <summary>Switches a street light's lamps on for sunset and night races.</summary>
    public class StreetLamp : MonoBehaviour
    {
        public float intensity = 3.5f;
        private Light[] _lights;

        public void SetOn(bool on)
        {
            _lights ??= GetComponentsInChildren<Light>(true);
            foreach (Light l in _lights)
            {
                l.intensity = on ? intensity : 0f;
                l.enabled = on;
            }
        }

        private void Awake() => SetOn(false);
    }

    /// <summary>Gently scrolls and ripples the lagoon surface by moving its UVs.</summary>
    [RequireComponent(typeof(Renderer))]
    public class WaterSurface : MonoBehaviour
    {
        public Vector2 flow = new Vector2(0.004f, 0.002f);
        private Renderer _renderer;
        private MaterialPropertyBlock _block;
        private static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _block = new MaterialPropertyBlock();
        }

        private void Update()
        {
            Vector2 offset = flow * Time.time;
            _renderer.GetPropertyBlock(_block);
            _block.SetVector(BaseMapSt, new Vector4(40f, 40f, offset.x, offset.y));
            _renderer.SetPropertyBlock(_block);
        }
    }
}
