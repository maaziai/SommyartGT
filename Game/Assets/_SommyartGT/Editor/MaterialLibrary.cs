using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SommyartGT.EditorTools
{
    /// <summary>Creates URP Lit materials from code. Existing materials are updated in place.</summary>
    public static class MaterialLibrary
    {
        public const float LeafCutoff = 0.4f;

        /// <summary>Leaves: two-sided, with the gaps between the leaf shapes cut out.</summary>
        public static Material Leaf(string path, Texture2D shapes, Color tint)
        {
            Material m = Lit(path, tint, 0f, 0.22f, baseMap: shapes);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", LeafCutoff);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Lit(string path, Color color, float metallic = 0f, float smoothness = 0.5f,
            bool transparent = false, Color? emission = null, Texture2D baseMap = null, Vector2? tiling = null,
            Texture2D normalMap = null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Path.GetDirectoryName(Application.dataPath), path)));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (baseMap != null)
            {
                mat.SetTexture("_BaseMap", baseMap);
                mat.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            }
            if (normalMap != null)
            {
                mat.SetTexture("_BumpMap", normalMap);
                mat.SetTextureScale("_BumpMap", tiling ?? Vector2.one);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                // Without the direct flag URP switches the glow off again the next time it re-imports the material.
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive
                                            | MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            }

            mat.enableInstancing = true;
            if (created) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
