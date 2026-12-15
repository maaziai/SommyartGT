using System.IO;
using NUnit.Framework;
using SommyartGT.EditorTools;
using UnityEditor;
using UnityEngine;

namespace SommyartGT.Tests.EditMode
{
    public class ImportRulesTests
    {
        private const string MusicPath = "Assets/_SommyartGT/Audio/Music/__ImportRuleTest.wav";
        private const string EffectPath = "Assets/_SommyartGT/Audio/Effects/__ImportRuleTest.wav";
        private const string TexturePath = "Assets/_SommyartGT/Art/Textures/__ImportRuleTest.png";

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(MusicPath);
            AssetDatabase.DeleteAsset(EffectPath);
            AssetDatabase.DeleteAsset(TexturePath);
        }

        [TestCase("Assets/_SommyartGT/Audio/Music/Theme.ogg", AudioClipLoadType.Streaming)]
        [TestCase("Assets/_SommyartGT/Audio/Effects/Horn.wav", AudioClipLoadType.DecompressOnLoad)]
        [TestCase("Assets/_SommyartGT/Audio/Engines/V8_Idle.wav", AudioClipLoadType.DecompressOnLoad)]
        public void AudioLoadType_DependsOnFolder(string path, AudioClipLoadType expected)
        {
            Assert.AreEqual(expected, ImportRules.AudioLoadTypeFor(path));
        }

        [TestCase("Assets/_SommyartGT/Art/Vehicles/Car.fbx", true)]
        [TestCase("Assets/Settings/PC_RPAsset.asset", false)]
        [TestCase("Assets/ThirdParty/Tree.fbx", false)]
        public void Rules_OnlyApplyUnderSommyartGT(string path, bool expected)
        {
            Assert.AreEqual(expected, ImportRules.IsOurs(path));
        }

        [Test]
        public void ImportedMusic_Streams_AndEffects_DecompressOnLoad()
        {
            WriteSilentWav(MusicPath);
            WriteSilentWav(EffectPath);
            AssetDatabase.ImportAsset(MusicPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(EffectPath, ImportAssetOptions.ForceSynchronousImport);

            var music = (AudioImporter)AssetImporter.GetAtPath(MusicPath);
            var effect = (AudioImporter)AssetImporter.GetAtPath(EffectPath);
            Assert.AreEqual(AudioClipLoadType.Streaming, music.defaultSampleSettings.loadType);
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, effect.defaultSampleSettings.loadType);
        }

        [Test]
        public void ImportedTexture_HasSeparatePcAndAndroidCompression()
        {
            var texture = new Texture2D(8, 8);
            File.WriteAllBytes(TexturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceSynchronousImport);

            var importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            Assert.AreEqual(ImportRules.PcMaxTextureSize, importer.maxTextureSize);
            Assert.AreEqual(TextureImporterCompression.CompressedHQ, importer.textureCompression);

            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            Assert.IsTrue(android.overridden, "Android override missing");
            Assert.AreEqual(ImportRules.AndroidFormat, android.format);
            Assert.AreEqual(ImportRules.AndroidMaxTextureSize, android.maxTextureSize);
        }

        /// <summary>Writes a 0.1 s mono 16-bit silent WAV file.</summary>
        private static void WriteSilentWav(string path)
        {
            const int sampleRate = 22050;
            const int samples = sampleRate / 10;
            using var writer = new BinaryWriter(File.Create(path));
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + samples * 2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(samples * 2);
            writer.Write(new byte[samples * 2]);
        }
    }
}
