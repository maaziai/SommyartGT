using System.Collections.Generic;
using UnityEngine;

namespace SommyartGT.Vehicles
{
    /// <summary>
    /// Visual customisation of one car: paint colour, rim style, rim colour, spoiler, and
    /// brake lights that brighten when the brake is pressed. Filled by the prefab builder.
    /// </summary>
    public class VehicleAppearance : MonoBehaviour
    {
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public Renderer[] paintRenderers;
        [Tooltip("Material index of the paint slot on each paint renderer")]
        public int[] paintSlots;
        public Renderer[] rimRenderers;
        [Tooltip("Rim objects per style: style i uses rimStyleN objects at index i")]
        public GameObject[] rimStyle0;
        public GameObject[] rimStyle1;
        public GameObject[] rimStyle2;
        public GameObject spoilerLip;
        public GameObject spoilerWing;
        public Renderer rearLights;
        public Color rearLightIdle = new Color(0.75f, 0.03f, 0.02f);
        public Color rearLightBraking = new Color(5f, 0.09f, 0.05f);   // bright, but still red on screen

        public const int RimStyleCount = 3;
        public const int SpoilerCount = 3;   // 0 none, 1 lip, 2 wing
        public static readonly string[] RimStyleNames = { "Five-Spoke", "Ten-Spoke", "Y-Spoke" };
        public static readonly string[] SpoilerNames = { "None", "Lip", "Wing" };

        public Color Paint { get; private set; }
        public int RimStyle { get; private set; }
        public int Spoiler { get; private set; }

        private MaterialPropertyBlock _block;
        private VehicleController _controller;
        private bool _braking;

        private void Awake()
        {
            _controller = GetComponent<VehicleController>();
            if (_controller != null && _controller.spec != null && Paint == default)
            {
                SetPaint(_controller.spec.defaultPaint);
            }
            if (rearLights != null) SetRearLights(rearLightIdle);
        }

        public void SetPaint(Color colour)
        {
            Paint = colour;
            _block ??= new MaterialPropertyBlock();
            for (int i = 0; i < paintRenderers.Length; i++)
            {
                Renderer r = paintRenderers[i];
                if (r == null) continue;
                int slot = paintSlots != null && i < paintSlots.Length ? paintSlots[i] : 0;
                r.GetPropertyBlock(_block, slot);
                _block.SetColor(BaseColorId, colour);
                r.SetPropertyBlock(_block, slot);
            }
        }

        public void SetRimColour(Color colour)
        {
            _block ??= new MaterialPropertyBlock();
            foreach (Renderer r in rimRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, colour);
                r.SetPropertyBlock(_block);
            }
        }

        public void SetRimStyle(int style)
        {
            RimStyle = Mathf.Clamp(style, 0, RimStyleCount - 1);
            SetActive(rimStyle0, RimStyle == 0);
            SetActive(rimStyle1, RimStyle == 1);
            SetActive(rimStyle2, RimStyle == 2);
        }

        /// <summary>The spoiler a car is built with (its prefab's active spoiler), for "default" in the menus.</summary>
        public static int DefaultSpoilerOf(GameObject prefab)
        {
            var a = prefab != null ? prefab.GetComponent<VehicleAppearance>() : null;
            if (a == null) return 0;
            if (a.spoilerWing != null && a.spoilerWing.activeSelf) return 2;
            if (a.spoilerLip != null && a.spoilerLip.activeSelf) return 1;
            return 0;
        }

        public void SetSpoiler(int spoiler)
        {
            Spoiler = Mathf.Clamp(spoiler, 0, SpoilerCount - 1);
            if (spoilerLip != null) spoilerLip.SetActive(Spoiler == 1);
            if (spoilerWing != null) spoilerWing.SetActive(Spoiler == 2);
        }

        private static void SetActive(IEnumerable<GameObject> objects, bool active)
        {
            if (objects == null) return;
            foreach (GameObject go in objects)
            {
                if (go != null) go.SetActive(active);
            }
        }

        private void LateUpdate()
        {
            if (_controller == null || rearLights == null) return;
            bool braking = _controller.BrakeInput > 0.1f;   // stays lit while the pedal is held, moving or not
            if (braking == _braking) return;
            _braking = braking;
            SetRearLights(braking ? rearLightBraking : rearLightIdle);
        }

        /// <summary>
        /// Sets the glow as a plain vector. SetColor would convert it from gamma to linear, although glow colours
        /// are linear already: that dims the tail lights and makes the brake lights burn out to white.
        /// </summary>
        private void SetRearLights(Color glow)
        {
            _block ??= new MaterialPropertyBlock();
            rearLights.GetPropertyBlock(_block);
            _block.SetVector(EmissionColorId, glow);
            rearLights.SetPropertyBlock(_block);
        }
    }
}
