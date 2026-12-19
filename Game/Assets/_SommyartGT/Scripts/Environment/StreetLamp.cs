using UnityEngine;

namespace SommyartGT.Environment
{
    /// <summary>Switches a street light's lamps on for sunset and night races.</summary>
    public class StreetLamp : MonoBehaviour
    {
        public float intensity = 85f;     // close to a sunlit road at 9 m below
        private Light[] _lights;
        public bool IsOn { get; private set; }

        public void SetOn(bool on)
        {
            IsOn = on;
            _lights ??= GetComponentsInChildren<Light>(true);
            foreach (Light l in _lights)
            {
                l.intensity = on ? intensity : 0f;
                l.enabled = on;
            }
        }

        private void Awake() => SetOn(false);
    }
}
