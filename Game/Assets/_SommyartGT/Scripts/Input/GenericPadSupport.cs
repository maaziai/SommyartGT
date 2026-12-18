using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.HID;
using UnityEngine.InputSystem.Layouts;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SommyartGT.InputHandling
{
    /// <summary>
    /// Makes cheap USB pads that Windows reports as plain HID joysticks (no Xbox driver) work as
    /// normal gamepads, so every Gamepad binding, menu and split-screen slot works with them.
    /// When such a pad connects, its Unity-generated HID layout is re-labelled into a Gamepad
    /// layout (same report bytes, gamepad control names) and the pad is recreated as a Gamepad.
    /// Button numbers were recorded from the real pads with Editor/GamepadProbe.
    /// </summary>
    public static class GenericPadSupport
    {
        private class PadMap
        {
            public string layoutName;
            public int vendorId, productId;
            public string productPrefix;
            /// <summary>Gamepad control name to HID control name.</summary>
            public Dictionary<string, string> buttons;
        }

        // "Twin USB Gamepad" (VID 0x0810, PID 0x0001): PlayStation-style pads with numbered face
        // buttons, 1 top, 2 right, 3 left, 4 bottom; 5/6 = L2/R2, 7/8 = L1/R1, 9/10 = Select/Start.
        private static readonly PadMap[] Maps =
        {
            new PadMap
            {
                layoutName = "SGT_TwinUsbGamepad", vendorId = 0x0810, productId = 0x0001, productPrefix = "Twin USB",
                buttons = new Dictionary<string, string>
                {
                    { "buttonNorth", "trigger" }, { "buttonEast", "button2" }, { "buttonWest", "button3" },
                    { "buttonSouth", "button4" }, { "leftTrigger", "button5" }, { "rightTrigger", "button6" },
                    { "leftShoulder", "button7" }, { "rightShoulder", "button8" }, { "select", "button9" },
                    { "start", "button10" }, { "leftStickPress", "button11" }, { "rightStickPress", "button12" }
                }
            }
        };

        private static readonly HashSet<string> Registered = new HashSet<string>();
        private static bool _hooked;

#if UNITY_EDITOR
        [InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Install()
        {
            if (!_hooked)
            {
                _hooked = true;
                InputSystem.onDeviceChange += (d, change) =>
                {
                    if (change == InputDeviceChange.Added) Adopt(d);
                };
            }
            foreach (InputDevice d in InputSystem.devices.ToArray()) Adopt(d);
        }

        /// <summary>Hooks up again after the input system was reset (tests).</summary>
        public static void Reinstall()
        {
            _hooked = false;
            Registered.Clear();
            Install();
        }

        /// <summary>Number of gamepads after any generic pads have been adopted.</summary>
        public static int AdoptedCount => InputSystem.devices.Count(d => d is Gamepad && Maps.Any(m => d.layout == m.layoutName));

        private static PadMap Find(InputDevice d)
        {
            if (d is Gamepad || d.description.interfaceName != "HID") return null;
            string product = (d.description.product ?? "").Trim();
            PadMap map = Maps.FirstOrDefault(m => product.StartsWith(m.productPrefix));
            if (map == null) return null;
            // Same name is not enough: the layout is built from this device's report offsets.
            HID.HIDDeviceDescriptor hid = HID.HIDDeviceDescriptor.FromJson(d.description.capabilities);
            return hid.vendorId == map.vendorId && hid.productId == map.productId && hid.usagePage == HID.UsagePage.GenericDesktop
                ? map : null;
        }

        private static void Adopt(InputDevice device)
        {
            PadMap map = Find(device);
            if (map == null || Registered.Contains(map.layoutName)) return;
            InputControlLayout hid;
            try { hid = InputSystem.LoadLayout(device.layout); }
            catch (System.Exception e) { Debug.LogWarning($"Gamepad support: cannot read {device.displayName}: {e.Message}"); return; }
            InputControlLayout built;
            try { built = Build(map, hid); }
            catch (System.Exception e) { Debug.LogWarning($"Gamepad support: cannot map {device.displayName}: {e.Message}"); return; }
            if (built == null) return;
            Registered.Add(map.layoutName);
            // Registered as JSON, not as a builder: hand-made layouts outrank the auto-generated HID one.
            InputSystem.RegisterLayout(built.ToJson(), map.layoutName,
                new InputDeviceMatcher().WithInterface("HID").WithProduct("^" + map.productPrefix)
                    .WithCapability("vendorId", map.vendorId).WithCapability("productId", map.productId)
                    .WithCapability("usagePage", 1));   // more specific than the generic HID layout, so it wins
            Debug.Log($"Gamepad support: {device.displayName.Trim()} now works as a gamepad");
        }

        private static InputControlLayout Build(PadMap map, InputControlLayout hid)
        {
            var src = new Dictionary<string, InputControlLayout.ControlItem>();
            foreach (InputControlLayout.ControlItem c in hid.controls) src[c.name.ToString()] = c;
            if (!src.ContainsKey("stick") || !src.ContainsKey("stick/x") || !src.ContainsKey("stick/y")) return null;

            var b = new InputControlLayout.Builder()
                .WithName(map.layoutName)
                .WithType<Gamepad>()
                .Extend("Gamepad")
                .WithFormat(hid.stateFormat)
                .WithSizeInBytes(hid.stateSizeInBytes);
            b.displayName = "Gamepad";

            foreach (var pair in map.buttons)
                if (src.TryGetValue(pair.Value, out var item)) Copy(b, pair.Key, item, "Button");

            // Left stick (and its directions) straight from the HID stick.
            Copy(b, "leftStick", src["stick"], "Stick");
            Copy(b, "leftStick/x", src["stick/x"], null);
            Copy(b, "leftStick/y", src["stick/y"], null);
            foreach (string dir in new[] { "up", "down", "left", "right" })
                if (src.TryGetValue("stick/" + dir, out var d)) b.AddControl("leftStick/" + dir).WithParameters(Params(d));

            // Right stick from the separate Z / Rz axes.
            if (src.TryGetValue("z", out var z) && src.TryGetValue("rz", out var rz))
            {
                uint start = System.Math.Min(z.offset * 8 + z.bit, rz.offset * 8 + rz.bit);
                uint end = System.Math.Max(z.offset * 8 + z.bit + z.sizeInBits, rz.offset * 8 + rz.bit + rz.sizeInBits);
                uint baseByte = start / 8;
                b.AddControl("rightStick").WithLayout("Stick").WithByteOffset(baseByte).WithBitOffset(0).WithSizeInBits(end - baseByte * 8);
                Child(b, "rightStick/x", z, baseByte, "");
                bool invertY = Params(src["stick/y"]).Contains("invert") && !Params(rz).Contains("invert");
                Child(b, "rightStick/y", rz, baseByte, invertY ? "invert" : "");
                string xp = Params(z), yp = Join(Params(rz), invertY ? "invert" : "");
                b.AddControl("rightStick/up").WithParameters(Join(yp, "clamp=2,clampMin=-1,clampMax=0,invert=true"));
                b.AddControl("rightStick/down").WithParameters(Join(yp, "clamp=2,clampMin=0,clampMax=1,invert=false"));
                b.AddControl("rightStick/left").WithParameters(Join(xp, "clamp=2,clampMin=-1,clampMax=0,invert"));
                b.AddControl("rightStick/right").WithParameters(Join(xp, "clamp=2,clampMin=0,clampMax=1"));
            }

            // D-pad from the hat switch.
            if (src.TryGetValue("hat", out var hat))
            {
                Copy(b, "dpad", hat, "Dpad");
                foreach (string dir in new[] { "up", "down", "left", "right" })
                    if (src.TryGetValue("hat/" + dir, out var h)) Copy(b, "dpad/" + dir, h, "DiscreteButton");
            }
            return b.Build();
        }

        private static void Copy(InputControlLayout.Builder b, string name, InputControlLayout.ControlItem item, string layout)
        {
            var c = b.AddControl(name)
                .WithByteOffset(item.offset)
                .WithBitOffset(item.bit)
                .WithSizeInBits(item.sizeInBits);
            string l = !item.layout.IsEmpty() ? item.layout.ToString() : layout;
            if (!string.IsNullOrEmpty(l)) c.WithLayout(l);
            if ((int)item.format != 0) c.WithFormat(item.format);
            string p = Params(item);
            if (p.Length > 0) c.WithParameters(p);
            string proc = Procs(item);
            if (proc.Length > 0) c.WithProcessors(proc);
        }

        private static void Child(InputControlLayout.Builder b, string name, InputControlLayout.ControlItem item, uint parentByte, string extraParams)
        {
            var c = b.AddControl(name)
                .WithByteOffset(item.offset - parentByte)
                .WithBitOffset(item.bit)
                .WithSizeInBits(item.sizeInBits)
                .WithFormat(item.format);
            string p = Join(Params(item), extraParams);
            if (p.Length > 0) c.WithParameters(p);
            string proc = Procs(item);
            if (proc.Length > 0) c.WithProcessors(proc);
        }

        private static string Params(InputControlLayout.ControlItem item) => string.Join(",", item.parameters.Select(v => v.ToString()));
        private static string Procs(InputControlLayout.ControlItem item) => string.Join(",", item.processors.Select(v => v.ToString()));
        private static string Join(string a, string b) => string.IsNullOrEmpty(a) ? b : string.IsNullOrEmpty(b) ? a : a + "," + b;
    }
}
