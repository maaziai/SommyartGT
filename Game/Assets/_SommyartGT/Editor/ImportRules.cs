using UnityEditor;
using UnityEngine;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// Import settings for files placed under Assets/_SommyartGT, chosen by folder.
    /// Applied on the first import only, so a deliberate change in the Inspector is kept.
    ///
    /// Models (FBX/OBJ): 1 unit = 1 m, Blender axes converted so +Z is forward, no cameras or lights.
    /// Textures: PC uses high-quality compression (BC7) up to 2048; Android uses ASTC 6x6 up to 1024.
    ///           Art/UI becomes sprites without mipmaps; files ending _Normal or _N become normal maps.
    /// Audio: Audio/Music streams from disk (Vorbis); everything else decompresses on load.
    /// GLB/glTF: imported by the glTFast package, which already uses 1 unit = 1 m, +Y up and
    /// +Z forward, so no settings are needed here (see GlbImportTests).
    /// </summary>
    public class ImportRules : AssetPostprocessor
    {
        public const string Root = ProjectSetup.Root + "/";
        public const int PcMaxTextureSize = 2048;
        public const int AndroidMaxTextureSize = 1024;
        public const TextureImporterFormat AndroidFormat = TextureImporterFormat.ASTC_6x6;

        public static bool IsOurs(string assetPath) =>
            assetPath.Replace('\\', '/').StartsWith(Root, System.StringComparison.OrdinalIgnoreCase);

        public static bool IsMusic(string assetPath) =>
            assetPath.Replace('\\', '/').StartsWith(Root + "Audio/Music/", System.StringComparison.OrdinalIgnoreCase);

        public static bool IsUiTexture(string assetPath) =>
            assetPath.Replace('\\', '/').StartsWith(Root + "Art/UI/", System.StringComparison.OrdinalIgnoreCase);

        public static bool IsNormalMap(string assetPath)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            return name.EndsWith("_Normal", System.StringComparison.OrdinalIgnoreCase)
                || name.EndsWith("_N", System.StringComparison.Ordinal);
        }

        public static AudioClipLoadType AudioLoadTypeFor(string assetPath) =>
            IsMusic(assetPath) ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;

        private bool ShouldApply => IsOurs(assetPath) && assetImporter.importSettingsMissing;

        private void OnPreprocessModel()
        {
            if (!ShouldApply) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
        }

        private void OnPreprocessTexture()
        {
            if (!ShouldApply) return;
            var importer = (TextureImporter)assetImporter;

            if (IsUiTexture(assetPath))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.mipmapEnabled = false;
            }
            else if (IsNormalMap(assetPath))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }

            importer.maxTextureSize = PcMaxTextureSize;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;

            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = AndroidMaxTextureSize,
                format = AndroidFormat,
                compressionQuality = 50
            });
        }

        private void OnPreprocessAudio()
        {
            if (!ShouldApply) return;
            var importer = (AudioImporter)assetImporter;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioLoadTypeFor(assetPath);

            if (IsMusic(assetPath))
            {
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.7f;
                importer.loadInBackground = true;
            }
            else
            {
                // Short effects and engine loops: decoded once, cheap to play many at a time.
                settings.compressionFormat = AudioCompressionFormat.ADPCM;
            }
            importer.defaultSampleSettings = settings;
        }
    }
}
