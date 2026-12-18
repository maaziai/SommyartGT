using UnityEngine;

namespace SommyartGT.Environment
{
    /// <summary>
    /// Moves the lagoon's wave texture so the water ripples. The material carries a tiling wave
    /// normal map; URP Lit moves every map with _BaseMap_ST, so the waves drift with the offset.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class WaterSurface : MonoBehaviour
    {
        public Vector2 flow = new Vector2(0.03f, 0.015f);
        private Renderer _renderer;
        private MaterialPropertyBlock _block;
        private Vector2 _tiling = Vector2.one;
        private static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int BumpMap = Shader.PropertyToID("_BumpMap");

        public bool HasWaves { get; private set; }

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _block = new MaterialPropertyBlock();
            Material m = _renderer.sharedMaterial;
            if (m != null && m.HasProperty(BaseMapSt))
            {
                Vector4 st = m.GetVector(BaseMapSt);
                _tiling = new Vector2(st.x, st.y);
            }
            HasWaves = m != null && m.HasProperty(BumpMap) && m.GetTexture(BumpMap) != null;
            if (!HasWaves) Debug.LogWarning($"{name}: water material has no wave normal map, so it will not ripple", this);
        }

        private void Update()
        {
            Vector2 offset = flow * Time.time;
            _renderer.GetPropertyBlock(_block);
            _block.SetVector(BaseMapSt, new Vector4(_tiling.x, _tiling.y, offset.x, offset.y));
            _renderer.SetPropertyBlock(_block);
        }
    }
}
