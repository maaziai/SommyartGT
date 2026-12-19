using UnityEditor;
using UnityEngine;

namespace SommyartGT.EditorTools
{
    /// <summary>Music streams from disk as compressed audio; unpacked, each track would take about 35 MB of memory.</summary>
    public class MusicImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/_SommyartGT/Resources/Music/")) return;
            var importer = (AudioImporter)assetImporter;
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
            importer.defaultSampleSettings = s;
        }
    }
}