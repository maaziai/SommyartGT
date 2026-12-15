using SommyartGT.Vehicles;
using UnityEngine;

namespace SommyartGT.UI
{
    /// <summary>
    /// A car on a slowly turning stand for the menu, car select and garage screens.
    /// The car is the real game prefab with physics switched off, so paint, rims and spoilers
    /// previewed here are exactly what races use.
    /// </summary>
    public class Showroom : MonoBehaviour
    {
        public Transform turntable;
        public float spinDegreesPerSecond = 14f;
        public bool spin = true;

        public VehicleController Car { get; private set; }
        public VehicleAppearance Appearance { get; private set; }
        public string CarId { get; private set; }

        private VehicleCatalog _catalog;

        private void Awake()
        {
            _catalog = VehicleCatalog.Load();
            if (turntable == null) turntable = transform;
        }

        public void Show(string carId)
        {
            if (Car != null && CarId == carId) return;
            if (Car != null) Destroy(Car.gameObject);
            CarId = carId;
            VehicleCatalog.Entry entry = _catalog.Get(carId);
            if (entry.prefab == null) return;
            GameObject go = Instantiate(entry.prefab, turntable);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            Car = go.GetComponent<VehicleController>();
            var body = go.GetComponent<Rigidbody>();
            if (body != null) body.isKinematic = true;
            if (Car != null)
            {
                Car.inputEnabled = false;
                Car.enabled = false;
            }
            Appearance = go.GetComponent<VehicleAppearance>();
            // Lift so the tyres sit on the stand (the prefab's origin is at the ground).
            go.transform.localPosition = Vector3.up * 0.02f;
        }

        private void Update()
        {
            if (spin && turntable != null) turntable.Rotate(0f, spinDegreesPerSecond * Time.unscaledDeltaTime, 0f, Space.World);
        }
    }
}
