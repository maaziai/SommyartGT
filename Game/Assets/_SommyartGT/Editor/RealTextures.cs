using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// Photo-scanned surfaces and a real photographed sky from Poly Haven (CC0, public domain:
    /// https://polyhaven.com/license), stored under Art/ThirdParty/PolyHaven. When the files are
    /// there, the track uses them; without them it falls back to the procedural textures.
    /// </summary>
    public static class RealTextures
    {
        public const string Dir = "Assets/_SommyartGT/Art/ThirdParty/PolyHaven";
        public const string SkyHdr = Dir + "/kloofendal_48d_partly_cloudy_puresky_2k.hdr";
        public const string SkyMaterialPath = "Assets/_SommyartGT/Art/Materials/Environment/M_Sky_PolyHaven.mat";
        public const string AsphaltDetailPath = Dir + "/T_AsphaltTrack_Detail.png";

        public static bool Available => File.Exists(Path.GetFullPath(SkyHdr)) && File.Exists(Path.GetFullPath(Tex("asphalt_track", "diff")));

        public static string Tex(string asset, string map) => $"{Dir}/{asset}_{map}_1k.jpg";

        /// <summary>Loads a Poly Haven map, making sure normal maps import as normal maps.</summary>
        public static Texture2D Load(string asset, string map)
        {
            string path = Tex(asset, map);
            if (map == "nor_gl" && AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// A grey-centred copy of the photo asphalt for URP's detail map (multiply x2): the
        /// painted lane texture keeps its lines and colour, the photo adds real stone and wear.
        /// </summary>
        public static Texture2D AsphaltDetail()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(AsphaltDetailPath);
            if (existing != null) return existing;
            var src = new Texture2D(2, 2);
            src.LoadImage(File.ReadAllBytes(Path.GetFullPath(Tex("asphalt_track", "diff"))));
            Color[] px = src.GetPixels();
            float mean = 0f;
            foreach (Color c in px) mean += c.grayscale;
            mean /= px.Length;
            for (int i = 0; i < px.Length; i++)
            {
                float g = Mathf.Clamp01(0.5f + (px[i].grayscale - mean) * 0.7f);
                px[i] = new Color(g, g, g, 1f);
            }
            var outTex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true);
            outTex.SetPixels(px);
            outTex.Apply();
            File.WriteAllBytes(Path.GetFullPath(AsphaltDetailPath), outTex.EncodeToPNG());
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(outTex);
            AssetDatabase.ImportAsset(AsphaltDetailPath);
            if (AssetImporter.GetAtPath(AsphaltDetailPath) is TextureImporter ti) { ti.sRGBTexture = false; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(AsphaltDetailPath);
        }

        /// <summary>Adds photo asphalt as a detail layer on the lane-marked road material.</summary>
        public static void DressRoad(Material road)
        {
            road.SetTexture("_DetailAlbedoMap", AsphaltDetail());
            road.SetTexture("_DetailNormalMap", Load("asphalt_track", "nor_gl"));
            road.SetTextureScale("_DetailAlbedoMap", new Vector2(12f, 28f));
            road.SetFloat("_DetailAlbedoMapScale", 1f);
            road.SetFloat("_DetailNormalMapScale", 0.6f);
            road.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(road);
        }

        /// <summary>Photo grass, with broad light and dark patches so its repeat does not show from the road.</summary>
        public static void DressGrass(Material m, Texture2D patches)
        {
            Dress(m, "sparse_grass", new Vector2(2f, 2f), new Color(0.80f, 1f, 0.50f));
            // A multiply-by-two detail map holds plain numbers: read as colour, its mid-grey would darken the grass by half.
            if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(patches)) is TextureImporter ti && ti.sRGBTexture) { ti.sRGBTexture = false; ti.SaveAndReimport(); }
            m.SetTexture("_DetailAlbedoMap", patches);
            m.SetTextureScale("_DetailAlbedoMap", new Vector2(0.13f, 0.13f));
            m.SetFloat("_DetailAlbedoMapScale", 1f);
            m.EnableKeyword("_DETAIL_MULX2");
        }

        /// <summary>Puts a photo surface (colour and normal) on a material.</summary>
        public static void Dress(Material m, string asset, Vector2 tiling, Color tint)
        {
            m.SetTexture("_BaseMap", Load(asset, "diff"));
            m.SetTextureScale("_BaseMap", tiling);
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BumpMap", Load(asset, "nor_gl"));
            m.SetTextureScale("_BumpMap", tiling);
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
        }

        /// <summary>
        /// The photographed sky as the skybox, and the direction of its sun (the brightest
        /// pixel), so shadows in the scene fall the same way as in the photo.
        /// </summary>
        public static Material Sky(out Vector3 sunDirection)
        {
            if (AssetImporter.GetAtPath(SkyHdr) is TextureImporter ti && (!ti.isReadable || ti.mipmapEnabled || !ti.ignoreMipmapLimit))
            {
                ti.isReadable = true;
                ti.mipmapEnabled = false;
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                // The sky fills half the screen: full size and no block compression on phones, whatever the preset.
                ti.ignoreMipmapLimit = true;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                    { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.RGB9E5 });
                ti.SaveAndReimport();
            }
            var hdr = AssetDatabase.LoadAssetAtPath<Texture2D>(SkyHdr);
            sunDirection = FindSun(hdr);

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(SkyMaterialPath)));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("Skybox/Panoramic")) { name = "M_Sky_PolyHaven" };
            mat.SetTexture("_MainTex", hdr);
            mat.SetFloat("_Mapping", 1f);      // latitude-longitude
            mat.SetFloat("_ImageType", 0f);    // full 360 degrees
            mat.SetFloat("_Exposure", 1.2f);
            mat.SetFloat("_Rotation", 0f);
            if (created) AssetDatabase.CreateAsset(mat, SkyMaterialPath);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// A sky photo for another hour or weather, with its exposure set so the sky above the horizon
        /// averages the given brightness. Returns null when the photo is not there.
        /// </summary>
        public static Material SkyFor(string file, string materialName, float brightness, out Vector3 sunDirection)
        {
            sunDirection = new Vector3(0.6f, 0.25f, 0.6f).normalized;
            string path = $"{Dir}/{file}.hdr";
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return null;
            if (!ti.isReadable || ti.mipmapEnabled || !ti.ignoreMipmapLimit)
            {
                ti.isReadable = true;
                ti.mipmapEnabled = false;
                ti.wrapModeU = TextureWrapMode.Repeat;
                ti.wrapModeV = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.ignoreMipmapLimit = true;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                    { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.RGB9E5 });
                ti.SaveAndReimport();
            }
            var hdr = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            sunDirection = FindSun(hdr);
            Color[] px = hdr.GetPixels();
            double sum = 0;
            int half = px.Length / 2;
            for (int i = half; i < px.Length; i++) sum += Mathf.Min(px[i].grayscale, 4f);      // the sun itself must not set the level
            float mean = Mathf.Max(1e-5f, (float)(sum / (px.Length - half)));

            string matPath = $"Assets/_SommyartGT/Art/Materials/Environment/{materialName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            bool created = mat == null;
            if (created) mat = new Material(Shader.Find("Skybox/Panoramic")) { name = materialName };
            mat.SetTexture("_MainTex", hdr);
            mat.SetFloat("_Mapping", 1f);
            mat.SetFloat("_ImageType", 0f);
            mat.SetFloat("_Rotation", 0f);
            mat.SetFloat("_Exposure", Mathf.Clamp(brightness / mean, 0.01f, 8f));
            if (created) AssetDatabase.CreateAsset(mat, matPath);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>See-through rain streaks, as an asset so a build keeps the transparent shader.</summary>
        public static Material Rain()
        {
            const string path = "Assets/_SommyartGT/Art/Materials/Environment/M_Rain.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_Rain" };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(0.82f, 0.86f, 0.92f, 0.55f));
            if (created) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>World direction towards the brightest pixel of a lat-long panorama.</summary>
        public static Vector3 FindSun(Texture2D pano)
        {
            Color[] px = pano.GetPixels();
            int w = pano.width, h = pano.height, best = 0;
            float max = -1f;
            for (int i = 0; i < px.Length; i++)
            {
                float l = px[i].r + px[i].g + px[i].b;
                if (l > max) { max = l; best = i; }
            }
            float u = (best % w + 0.5f) / w, v = (best / w + 0.5f) / h;
            return PanoDirection(u, v);
        }

        /// <summary>
        /// Inverse of Unity's Skybox/Panoramic lat-long lookup (rotation 0):
        /// u = 0.5 - atan2(z, x) / 2pi, v = 1 - acos(y) / pi.
        /// </summary>
        public static Vector3 PanoDirection(float u, float v)
        {
            float phi = (0.5f - u) * 2f * Mathf.PI;
            float y = Mathf.Cos(Mathf.PI * (1f - v));
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            return new Vector3(Mathf.Cos(phi) * r, y, Mathf.Sin(phi) * r).normalized;
        }
    }
}
