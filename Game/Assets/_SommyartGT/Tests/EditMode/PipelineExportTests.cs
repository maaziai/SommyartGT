using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SommyartGT.Tests.EditMode
{
    /// <summary>
    /// Checks the real Blender export (Tools/Blender/export_test_model.py) of a placeholder block:
    /// 1.8 m wide, 1.4 m tall, 4.0 m long, base on the ground, front at +Z, wheels as separate objects.
    /// Bounds are measured in world space, including every transform the importer adds.
    /// </summary>
    public class PipelineExportTests
    {
        private const string Folder = "Assets/_SommyartGT/Art/Vehicles/_PipelineTest/";
        private const float Tolerance = 0.01f; // 1 cm

        private static readonly string[] Wheels = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };

        [TestCase("PipelineTest_Block.fbx")]
        [TestCase("PipelineTest_Block.glb")]
        public void Export_HasRealWorldSize_AndSitsOnTheGround(string file)
        {
            GameObject root = LoadModel(file);
            Bounds bounds = WorldBounds(root.GetComponentsInChildren<MeshFilter>());
            string measured = $"measured size {bounds.size.ToString("F4")}, min {bounds.min.ToString("F4")}, max {bounds.max.ToString("F4")}";

            Assert.AreEqual(1.8f, bounds.size.x, Tolerance, "Width (X). " + measured);
            Assert.AreEqual(1.4f, bounds.size.y, Tolerance, "Height (Y). " + measured);
            Assert.AreEqual(4.0f, bounds.size.z, Tolerance, "Length (Z). " + measured);
            Assert.AreEqual(0f, bounds.min.y, Tolerance, "Base should be at y = 0. " + measured);
        }

        [TestCase("PipelineTest_Block.fbx")]
        [TestCase("PipelineTest_Block.glb")]
        public void Export_FacesPlusZ_WithLeftWheelsOnMinusX(string file)
        {
            GameObject root = LoadModel(file);
            Vector3 frontLeft = WheelCentre(root, "Wheel_FL");
            Vector3 frontRight = WheelCentre(root, "Wheel_FR");
            Vector3 rearLeft = WheelCentre(root, "Wheel_RL");

            // Blender front axle is at y = -1.3 and rear at +1.5, so in Unity front is +1.3 and rear -1.5.
            Assert.AreEqual(1.3f, frontLeft.z, Tolerance, "Front axle should be at +Z");
            Assert.AreEqual(-1.5f, rearLeft.z, Tolerance, "Rear axle should be at -Z");
            Assert.Less(frontLeft.x, 0f, "Left wheels should be on -X when facing +Z");
            Assert.Greater(frontRight.x, 0f, "Right wheels should be on +X when facing +Z");
            Assert.AreEqual(0.33f, frontLeft.y, Tolerance, "Wheel hub height should equal the radius");
        }

        [TestCase("PipelineTest_Block.fbx")]
        [TestCase("PipelineTest_Block.glb")]
        public void Export_HasSeparateWheels_AndCollisionMesh(string file)
        {
            GameObject root = LoadModel(file);
            foreach (string wheel in Wheels)
            {
                Transform t = FindChild(root.transform, wheel);
                Assert.IsNotNull(t, $"{wheel} missing");
                Assert.AreNotEqual(root.transform, t, $"{wheel} should be its own object");
                Assert.IsNotNull(t.GetComponent<MeshFilter>(), $"{wheel} has no mesh of its own");
            }
            Assert.IsNotNull(FindChild(root.transform, "COL_Body"), "COL_Body missing");
            Assert.IsNotNull(FindChild(root.transform, "PLACEHOLDER_TestBlock"), "PLACEHOLDER_TestBlock missing");
        }

        [Test]
        public void Fbx_UsesImportRulesSettings()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Folder + "PipelineTest_Block.fbx");
            Assert.IsNotNull(importer, "No ModelImporter for the FBX");
            Assert.AreEqual(1f, importer.globalScale, "globalScale");
            Assert.IsTrue(importer.useFileScale, "useFileScale");
            Assert.IsTrue(importer.bakeAxisConversion, "bakeAxisConversion");
            Assert.IsFalse(importer.importCameras, "importCameras");
            Assert.IsFalse(importer.importLights, "importLights");
        }

        private static GameObject LoadModel(string file)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + file);
            Assert.IsNotNull(root, $"{file} did not import as a model");
            return root;
        }

        private static Transform FindChild(Transform parent, string name)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }

        private static Vector3 WheelCentre(GameObject root, string wheel)
        {
            Transform t = FindChild(root.transform, wheel);
            Assert.IsNotNull(t, $"{wheel} missing");
            return WorldBounds(new[] { t.GetComponent<MeshFilter>() }).center;
        }

        /// <summary>World-space bounds of the meshes: all 8 corners of each mesh's bounds through its transform.</summary>
        private static Bounds WorldBounds(MeshFilter[] filters)
        {
            Assert.IsNotEmpty(filters, "No meshes found");
            bool first = true;
            Bounds result = default;
            foreach (MeshFilter filter in filters)
            {
                Bounds local = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        (i & 1) == 0 ? local.min.x : local.max.x,
                        (i & 2) == 0 ? local.min.y : local.max.y,
                        (i & 4) == 0 ? local.min.z : local.max.z);
                    Vector3 point = filter.transform.TransformPoint(corner);
                    if (first) { result = new Bounds(point, Vector3.zero); first = false; }
                    else result.Encapsulate(point);
                }
            }
            return result;
        }
    }
}
