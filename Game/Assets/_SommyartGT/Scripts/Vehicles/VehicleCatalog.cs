using System;
using UnityEngine;

namespace SommyartGT.Vehicles
{
    /// <summary>
    /// Every playable car, in garage order. Lives in Resources/VehicleCatalog so menus, races
    /// and tests can find cars without scene references. Rebuilt by "SommyartGT/Vehicles/Build All".
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    [CreateAssetMenu(menuName = "SommyartGT/Vehicle Catalog", fileName = "VehicleCatalog")]
    public class VehicleCatalog : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public VehicleSpec spec;
            public GameObject prefab;
            public Texture2D preview;
        }

        public Entry[] cars = Array.Empty<Entry>();

        private static VehicleCatalog _instance;

        public static VehicleCatalog Load()
        {
            if (_instance == null) _instance = Resources.Load<VehicleCatalog>("VehicleCatalog");
            return _instance;
        }

        public int IndexOf(string carId)
        {
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i].spec != null && cars[i].spec.carId == carId) return i;
            }
            return -1;
        }

        public Entry Get(string carId)
        {
            int i = IndexOf(carId);
            return i >= 0 ? cars[i] : (cars.Length > 0 ? cars[0] : default);
        }

        /// <summary>Spawns a car, unparented, ready to drive (input still needs a source).</summary>
        public VehicleController Spawn(string carId, Vector3 position, Quaternion rotation)
        {
            Entry entry = Get(carId);
            if (entry.prefab == null) throw new InvalidOperationException($"No prefab for car '{carId}'");
            GameObject go = Instantiate(entry.prefab, position, rotation);
            go.name = entry.spec.carId;
            return go.GetComponent<VehicleController>();
        }
    }
}
