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
        public static Texture2D Ensure(string path, int width, int height, Func<float, float, Color> pixel, bool normalMap = false, bool cutout = false)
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
            importer.maxTextureSize = Mathf.Clamp(Mathf.Max(width, height), 256, 2048);
            if (cutout)
            {
                // Leaf shapes: keep them full at a distance instead of thinning away in the smaller mip levels.
                importer.alphaIsTransparency = true;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = MaterialLibrary.LeafCutoff;
                importer.wrapMode = TextureWrapMode.Clamp;
            }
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

        /// <summary>2 m tile of interlocking concrete pavers (20 x 10 cm, running bond), grey with a few red bands.</summary>
        public static Color Paving(float u, float v)
        {
            const int rows = 20;
            int row = Mathf.FloorToInt(v * rows);
            float shifted = u * 10f + (row % 2) * 0.5f;
            int col = Mathf.FloorToInt(shifted);
            float fu = shifted - col, fv = v * rows - row;
            if (fu < 0.04f || fv < 0.08f) return new Color(0.28f, 0.27f, 0.25f);                   // joints
            bool red = Noise(col * 0.91f, row * 0.77f, 2.1f) > 0.72f;                                  // the odd red paver
            float tone = 0.85f + 0.15f * Noise(col * 0.37f + row * 1.7f, row * 0.53f, 1.3f) + 0.06f * Grain(u, v, 90f);
            Color baseC = red ? new Color(0.58f, 0.3f, 0.24f) : new Color(0.6f, 0.58f, 0.54f);
            return baseC * tone;
        }

        /// <summary>Tiling wave normal map for the lagoon: whole-number frequencies so it repeats seamlessly.</summary>
        public static Color WaterNormal(float u, float v)
        {
            // (kx, ky, amplitude, phase): a few long swells plus short chop.
            float[,] waves = { { 1, 2, 0.5f, 0.3f }, { 3, -1, 0.35f, 1.7f }, { -2, 5, 0.22f, 4.1f }, { 7, 4, 0.12f, 2.2f },
                               { -9, 6, 0.08f, 5.3f }, { 13, -11, 0.05f, 0.9f }, { 17, 19, 0.035f, 3.3f } };
            float dx = 0f, dy = 0f;
            for (int i = 0; i < waves.GetLength(0); i++)
            {
                float kx = waves[i, 0], ky = waves[i, 1], a = waves[i, 2];
                float c = Mathf.Cos(2f * Mathf.PI * (kx * u + ky * v) + waves[i, 3]) * a * 2f * Mathf.PI;
                dx += c * kx;
                dy += c * ky;
            }
            var n = new Vector3(-dx * 0.008f, -dy * 0.008f, 1f).normalized;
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

        /// <summary>
        /// Ground-floor shop bay, 4 m wide by 4.3 m high: dark glazing with a door, a painted
        /// signboard band above (colour varies per bay), and a concrete plinth.
        /// </summary>
        public static Color Shopfront(float u, float v)
        {
            if (v < 0.08f) return new Color(0.46f, 0.45f, 0.43f);                                  // plinth
            if (v > 0.74f)
            {
                if (v > 0.93f) return new Color(0.7f, 0.68f, 0.64f);                                // slab
                // Signboard: bright painted panel with a darker lettering stripe.
                Color[] boards = { new Color(0.85f, 0.15f, 0.1f), new Color(0.1f, 0.35f, 0.75f),
                                   new Color(0.95f, 0.75f, 0.1f), new Color(0.1f, 0.55f, 0.3f), new Color(0.92f, 0.92f, 0.9f) };
                Color b = boards[(int)(Noise(Mathf.Floor(u * 2f), 0.5f, 3.7f) * 50f) % boards.Length];
                bool letters = v > 0.8f && v < 0.87f && u % 0.5f > 0.08f && u % 0.5f < 0.42f && (u * 37f % 1f) < 0.6f;
                return letters ? b * 0.35f : b * (0.9f + 0.1f * Grain(u, v, 30f));
            }
            bool frame = (u % 0.5f) < 0.025f || v < 0.1f || v > 0.72f;
            if (frame) return new Color(0.2f, 0.2f, 0.21f);
            bool door = u % 0.5f > 0.3f && u % 0.5f < 0.46f;
            float glass = Mathf.Lerp(0.08f, 0.3f, (v - 0.1f) / 0.6f);
            return door ? new Color(glass * 0.6f, glass * 0.6f, glass * 0.65f) : new Color(glass * 0.8f, glass * 0.9f, glass);
        }

        /// <summary>Residential bay with a balcony: rail, slab lip, a recessed door and a shade under the slab.</summary>
        public static Color FacadeBalcony(float u, float v)
        {
            float wall = 0.84f + 0.08f * Grain(u, v, 40f);
            if (v < 0.06f) return new Color(wall * 0.7f, wall * 0.7f, wall * 0.7f);                  // balcony slab lip
            if (v > 0.94f) return new Color(wall * 0.55f, wall * 0.55f, wall * 0.56f);               // shade under the slab above
            bool rail = v < 0.36f && u > 0.08f && u < 0.92f && (v > 0.32f || (u * 20f % 1f) < 0.18f);
            if (rail) return new Color(0.2f, 0.2f, 0.21f);
            bool opening = u > 0.15f && u < 0.85f && v > 0.06f && v < 0.82f;
            if (opening)
            {
                bool door = u > 0.55f && u < 0.78f;
                float dark = door ? 0.1f : Mathf.Lerp(0.14f, 0.34f, (v - 0.06f) / 0.76f);
                bool frame = Mathf.Abs(u - 0.55f) < 0.015f || v > 0.79f;
                return frame ? new Color(0.3f, 0.3f, 0.31f) : new Color(dark * 0.78f, dark * 0.86f, dark);
            }
            return new Color(wall, wall, wall * 0.98f);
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
