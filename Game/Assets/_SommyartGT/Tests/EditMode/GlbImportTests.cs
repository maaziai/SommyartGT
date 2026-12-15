using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SommyartGT.Tests.EditMode
{
    /// <summary>
    /// Checks that a .glb file (what Blender exports) imports through glTFast at 1 unit = 1 m,
    /// with glTF's +Y up and +Z forward kept as Unity's up and forward.
    /// </summary>
    public class GlbImportTests
    {
        private const string GlbPath = "Assets/_SommyartGT/Art/Vehicles/__ImportRuleTest.glb";

        [TearDown]
        public void TearDown() => AssetDatabase.DeleteAsset(GlbPath);

        [Test]
        public void Glb_ImportsAtMetreScale_WithYUpAndZForward()
        {
            // One triangle spanning 1 m in X, 2 m up (Y) and 3 m forward (Z).
            WriteTriangleGlb(GlbPath, new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 2, 3));
            AssetDatabase.ImportAsset(GlbPath, ImportAssetOptions.ForceSynchronousImport);

            var root = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
            Assert.IsNotNull(root, "GLB did not import as a model (is glTFast installed?)");
            var filter = root.GetComponentInChildren<MeshFilter>();
            Assert.IsNotNull(filter, "Imported GLB has no mesh");

            Bounds bounds = WorldBounds(filter);
            Assert.AreEqual(1f, bounds.size.x, 1e-4f, "X size");
            Assert.AreEqual(2f, bounds.size.y, 1e-4f, "Height (Y up)");
            Assert.AreEqual(3f, bounds.size.z, 1e-4f, "Length (Z forward)");
            Assert.AreEqual(0f, bounds.min.y, 1e-4f, "Should sit on the ground");
            Assert.AreEqual(3f, bounds.max.z, 1e-4f, "glTF +Z should stay Unity +Z (forward)");
        }

        /// <summary>Mesh bounds in the model's space, including any node transform glTFast adds.</summary>
        private static Bounds WorldBounds(MeshFilter filter)
        {
            Bounds local = filter.sharedMesh.bounds;
            Transform root = filter.transform.root;
            Bounds result = default;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? local.min.x : local.max.x,
                    (i & 2) == 0 ? local.min.y : local.max.y,
                    (i & 4) == 0 ? local.min.z : local.max.z);
                Vector3 point = root.InverseTransformPoint(filter.transform.TransformPoint(corner));
                if (i == 0) result = new Bounds(point, Vector3.zero);
                else result.Encapsulate(point);
            }
            return result;
        }

        /// <summary>Writes a minimal valid glTF 2.0 binary with one triangle.</summary>
        private static void WriteTriangleGlb(string path, Vector3 a, Vector3 b, Vector3 c)
        {
            var bin = new MemoryStream();
            using (var w = new BinaryWriter(bin, Encoding.ASCII, true))
            {
                foreach (Vector3 v in new[] { a, b, c })
                {
                    w.Write(v.x); w.Write(v.y); w.Write(v.z);
                }
            }
            byte[] binBytes = Pad(bin.ToArray(), 0);

            Vector3 min = Vector3.Min(Vector3.Min(a, b), c);
            Vector3 max = Vector3.Max(Vector3.Max(a, b), c);
            string F(float f) => f.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string json =
                "{\"asset\":{\"version\":\"2.0\"},\"scene\":0,\"scenes\":[{\"nodes\":[0]}]," +
                "\"nodes\":[{\"mesh\":0,\"name\":\"Triangle\"}]," +
                "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0},\"mode\":4}]}]," +
                "\"buffers\":[{\"byteLength\":36}]," +
                "\"bufferViews\":[{\"buffer\":0,\"byteOffset\":0,\"byteLength\":36,\"target\":34962}]," +
                "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":3,\"type\":\"VEC3\"," +
                $"\"min\":[{F(min.x)},{F(min.y)},{F(min.z)}],\"max\":[{F(max.x)},{F(max.y)},{F(max.z)}]}}]}}";
            byte[] jsonBytes = Pad(Encoding.UTF8.GetBytes(json), (byte)' ');

            using var file = new BinaryWriter(File.Create(path));
            file.Write(0x46546C67u);                                   // "glTF"
            file.Write(2u);                                            // version
            file.Write((uint)(12 + 8 + jsonBytes.Length + 8 + binBytes.Length));
            file.Write((uint)jsonBytes.Length); file.Write(0x4E4F534Au); file.Write(jsonBytes); // JSON chunk
            file.Write((uint)binBytes.Length); file.Write(0x004E4942u); file.Write(binBytes);   // BIN chunk
        }

        private static byte[] Pad(byte[] data, byte fill)
        {
            int padded = (data.Length + 3) & ~3;
            var result = new byte[padded];
            data.CopyTo(result, 0);
            for (int i = data.Length; i < padded; i++) result[i] = fill;
            return result;
        }
    }
}
