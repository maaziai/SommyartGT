using System.Collections.Generic;
using NUnit.Framework;
using SommyartGT.EditorTools;
using SommyartGT.Vehicles;
using UnityEditor;
using UnityEngine;

namespace SommyartGT.Tests.EditMode
{
    public class VehiclePrefabTests
    {
        private static VehicleCatalog Catalog => AssetDatabase.LoadAssetAtPath<VehicleCatalog>(VehicleFactory.CatalogPath);

        private static IEnumerable<string> CarIds => VehicleFactory.CarIds;

        [Test]
        public void Catalog_ListsEveryCar_InResources()
        {
            Assert.IsNotNull(Catalog, "run SommyartGT/Vehicles/Build All Vehicle Prefabs");
            Assert.AreEqual(VehicleFactory.CarIds.Length, Catalog.cars.Length);
            Assert.AreSame(Catalog, Resources.Load<VehicleCatalog>("VehicleCatalog"));
            foreach (var e in Catalog.cars)
            {
                Assert.IsNotNull(e.spec);
                Assert.IsNotNull(e.prefab, e.spec.carId);
            }
        }

        [Test]
        public void Prefab_HasFourWheelsAtTheCorners([ValueSource(nameof(CarIds))] string id)
        {
            GameObject prefab = Catalog.Get(id).prefab;
            var car = prefab.GetComponent<VehicleController>();
            Assert.IsNotNull(car.spec);
            Assert.AreEqual(4, car.wheels.Length);
            Vector3 fl = car.wheels[0].transform.position, fr = car.wheels[1].transform.position;
            Vector3 rl = car.wheels[2].transform.position, rr = car.wheels[3].transform.position;
            // Unity: the car faces +Z and its left is -X.
            Assert.Less(fl.x, 0f); Assert.Greater(fr.x, 0f);
            Assert.Less(rl.x, 0f); Assert.Greater(rr.x, 0f);
            Assert.Greater(fl.z, 0.8f); Assert.Less(rl.z, -0.8f);
            float wheelbase = fl.z - rl.z;
            Assert.That(wheelbase, Is.InRange(2.3f, 3.0f));
            for (int i = 0; i < 4; i++)
            {
                Assert.IsNotNull(car.wheelVisuals[i], $"wheel visual {i}");
                Assert.IsNotNull(car.caliperVisuals[i], $"caliper {i}");
                Assert.AreEqual(car.spec.wheelRadius, car.wheelVisuals[i].position.y, 0.03f, "hub height = wheel radius");
            }
        }

        [Test]
        public void Prefab_HasConvexBodyColliderUnder255Triangles([ValueSource(nameof(CarIds))] string id)
        {
            GameObject prefab = Catalog.Get(id).prefab;
            var col = prefab.GetComponentInChildren<MeshCollider>();
            Assert.IsNotNull(col);
            Assert.IsTrue(col.convex);
            Assert.LessOrEqual(col.sharedMesh.triangles.Length / 3, 255);
            Bounds b = col.sharedMesh.bounds;
            Assert.That(b.size.z, Is.InRange(4.0f, 5.0f), "length");
            Assert.That(b.size.x, Is.InRange(1.6f, 2.2f), "width");
            Assert.That(b.size.y, Is.InRange(0.9f, 1.4f), "height");
        }

        [Test]
        public void Prefab_UsesProjectMaterials_AndCanBeRecoloured([ValueSource(nameof(CarIds))] string id)
        {
            GameObject prefab = Catalog.Get(id).prefab;
            var look = prefab.GetComponent<VehicleAppearance>();
            Assert.IsNotEmpty(look.paintRenderers);
            Assert.AreEqual(4, look.rimStyle0.Length);
            Assert.AreEqual(4, look.rimStyle2.Length);
            Assert.IsNotNull(look.spoilerWing);
            foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, r.name);
                    // Paint is URP Complex Lit with a clear coat; every other car material is URP Lit.
                    string expected = m.name == "M_Car_Paint" ? "Universal Render Pipeline/Complex Lit" : "Universal Render Pipeline/Lit";
                    Assert.AreEqual(expected, m.shader.name, $"{r.name}: {m.name}");
                    if (m.name == "M_Car_Paint") Assert.IsTrue(m.IsKeywordEnabled("_CLEARCOAT"), "paint has a clear coat");
                }
            }
            Assert.IsNotNull(prefab.GetComponentInChildren<LODGroup>());
        }

        [Test]
        public void Specs_HavePlausiblePerformance([ValueSource(nameof(CarIds))] string id)
        {
            VehicleSpec s = Catalog.Get(id).spec;
            Assert.That(s.PeakPowerKw(), Is.InRange(250f, 600f), "peak power kW");
            Assert.That(s.GearedTopSpeedKmh(), Is.InRange(250f, 360f));
            Assert.AreEqual(s.torqueCurveRpm.Length, s.torqueCurveNm.Length);
            Assert.That(s.mass, Is.InRange(1200f, 1800f));
        }
    }
}
