using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SommyartGT.Tests.EditMode
{
    public class RenderingSettingsTests
    {
        [Test]
        public void QualityLevels_AreLowMediumHighUltra()
        {
            CollectionAssert.AreEqual(new[] { "Low", "Medium", "High", "Ultra" }, QualitySettings.names);
        }

        [TestCase("Low", "URP_Mobile")]
        [TestCase("Medium", "URP_Mobile")]
        [TestCase("High", "URP_PC")]
        [TestCase("Ultra", "URP_PC")]
        public void QualityLevel_UsesExpectedPipelineAsset(string level, string expectedAsset)
        {
            int index = System.Array.IndexOf(QualitySettings.names, level);
            Assert.GreaterOrEqual(index, 0, $"Quality level {level} missing");

            var pipeline = QualitySettings.GetRenderPipelineAssetAt(index);
            Assert.IsNotNull(pipeline, $"Quality level {level} has no render pipeline asset");
            Assert.AreEqual(expectedAsset, pipeline.name);
        }

        [Test]
        public void ColorSpace_IsLinear()
        {
            Assert.AreEqual(ColorSpace.Linear, PlayerSettings.colorSpace);
        }
    }
}
