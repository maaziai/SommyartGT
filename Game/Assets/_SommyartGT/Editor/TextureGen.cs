using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// Procedural textures written as PNG assets: asphalt with Lagos lane markings, asphalt
    /// normal map, concrete, ground and building windows. Generated once; delete to regenerate.
    /// </summary>
    public static class TextureGen
    {
        public static Texture2D Ensure(string path, int width, int height, Func<float, float, Color> pixel, bool normalMap = false)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var px = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    px[y * width + x] = pixel((x + 0.5f) / width, (y + 0.5f) / height);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), path);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 8;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static float Noise(float x, float y, float scale) => Mathf.PerlinNoise(x * scale + 13.1f, y * scale + 7.7f);

        private static float Grain(float u, float v, float scale = 400f)
        {
            return Noise(u, v, scale) * 0.5f + Noise(u, v, scale * 2.3f) * 0.3f + Noise(u, v, scale * 0.08f) * 0.2f;
        }

        /// <summary>16 m wide, 10 m long tile: four lanes, solid edge lines, dashed lane lines.</summary>
        public static Color Road(float u, float v)
        {
            float g = Grain(u * 1.6f, v);
            float shade = 0.15f + 0.06f * g;
            // Darker tyre tracks in each lane.
            for (int lane = 0; lane < 4; lane++)
            {
                float c = (lane + 0.5f) / 4f;
                float d1 = Mathf.Abs(u - (c - 0.055f)), d2 = Mathf.Abs(u - (c + 0.055f));
                shade -= 0.025f * Mathf.Clamp01(1f - Mathf.Min(d1, d2) / 0.02f);
            }
            var asphalt = new Color(shade, shade, shade * 1.03f, 1f);
            const float line = 0.15f / 16f;   // 15 cm lines on a 16 m road
            bool edge = Mathf.Abs(u - 0.035f) < line || Mathf.Abs(u - 0.965f) < line;
            bool dash = false;
            for (int k = 1; k < 4; k++)
            {
                if (Mathf.Abs(u - k / 4f) < line * 0.8f && v % 1f < 0.3f) dash = true;
            }
            if (edge || dash)
            {
                float wear = 0.75f + 0.25f * Noise(u, v, 90f);
                Color paint = edge ? new Color(0.95f, 0.85f, 0.25f) : new Color(0.92f, 0.92f, 0.9f);
                return Color.Lerp(asphalt, paint, wear);
            }
            return asphalt;
        }

        public static Color AsphaltNormal(float u, float v)
        {
            const float e = 1f / 256f;
            float h = Grain(u, v, 60f);
            float dx = Grain(u + e, v, 60f) - h;
            float dy = Grain(u, v + e, 60f) - h;
            var n = new Vector3(-dx * 6f, -dy * 6f, 1f).normalized;
            return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
        }

        public static Color Concrete(float u, float v)
        {
            float g = 0.78f + 0.12f * Grain(u, v, 30f) - 0.05f * Noise(u, v, 4f);
            return new Color(g, g * 0.99f, g * 0.96f, 1f);
        }

        public static Color Ground(float u, float v)
        {
            float patch = Noise(u, v, 3f);
            var grass = new Color(0.26f, 0.36f, 0.14f);
            var dirt = new Color(0.55f, 0.42f, 0.28f);   // laterite red earth
            Color c = Color.Lerp(grass, dirt, Mathf.SmoothStep(0.45f, 0.7f, patch));
            return c * (0.85f + 0.3f * Grain(u, v, 40f));
        }

        public static Color Windows(float u, float v)
        {
            float cu = u * 4f % 1f, cv = v * 1f % 1f;
            bool frame = cu < 0.08f || cu > 0.92f || cv < 0.1f || cv > 0.9f;
            if (frame) return new Color(0.2f, 0.2f, 0.22f);
            float lit = Noise(Mathf.Floor(u * 4f), Mathf.Floor(v * 8f), 0.9f);
            return lit > 0.62f ? new Color(0.95f, 0.85f, 0.6f) : new Color(0.12f, 0.17f, 0.22f) * (0.8f + 0.4f * cv);
        }

        /// <summary>
        /// One window bay of a rendered Lagos block, one floor high (4 m by 3.4 m when tiled):
        /// light wall (tinted by the material), a dark window with a sky reflection, a sill,
        /// a floor-slab line and a little rain staining. Neutral so one texture suits every paint.
        /// </summary>
        public static Color FacadeBay(float u, float v)
        {
            float wall = 0.86f + 0.08f * Grain(u, v, 40f) - 0.07f * Mathf.Clamp01(0.3f - v) * 3f;
            if (v < 0.07f) return new Color(wall * 0.72f, wall * 0.72f, wall * 0.72f);           // slab edge
            bool window = u > 0.2f && u < 0.8f && v > 0.3f && v < 0.86f;
            if (window)
            {
                bool frame = u < 0.23f || u > 0.77f || v < 0.33f || v > 0.83f || Mathf.Abs(u - 0.5f) < 0.012f;
                if (frame) return new Color(0.24f, 0.24f, 0.25f);
                float sky = Mathf.Lerp(0.16f, 0.42f, (v - 0.33f) / 0.5f);                      // brighter at the top
                return new Color(sky * 0.75f, sky * 0.85f, sky);
            }
            if (v > 0.25f && v < 0.3f && u > 0.17f && u < 0.83f) return new Color(wall * 1.05f, wall * 1.05f, wall * 1.03f);   // sill
            float stain = (u > 0.25f && u < 0.75f && v < 0.3f) ? 0.06f * Noise(u, v, 30f) : 0f;
            return new Color(wall - stain, wall - stain, wall - stain * 1.2f);
        }

        /// <summary>Curtain-wall glass for towers: tinted panels, slim mullions, a spandrel band per floor.</summary>
        public static Color CurtainWall(float u, float v)
        {
            bool mullion = (u * 2f % 1f) < 0.04f;
            if (mullion || v < 0.05f) return new Color(0.55f, 0.57f, 0.6f);
            if (v < 0.2f) return new Color(0.2f, 0.24f, 0.28f);                                      // spandrel
            float refl = Mathf.Lerp(0.45f, 0.85f, v) * (0.92f + 0.08f * Noise(Mathf.Floor(u * 2f), 0f, 1f));
            return new Color(0.42f * refl, 0.55f * refl, 0.66f * refl);
        }
    }
}
