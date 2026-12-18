using System.Runtime.InteropServices;
using NUnit.Framework;
using SommyartGT.InputHandling;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.Utilities;

namespace SommyartGT.Tests.EditMode
{
    /// <summary>
    /// The "Twin USB Gamepad" adapter (two PlayStation-style pads that Windows reports as plain HID
    /// joysticks) must turn into two normal gamepads with the right buttons. Uses the HID description
    /// recorded from the real pads and feeds the same 8-byte reports they send.
    /// </summary>
    public class GenericPadTests : InputTestFixture
    {
        private const string Caps = "{\"vendorId\":2064,\"productId\":1,\"usage\":4,\"usagePage\":1,\"inputReportSize\":8,\"outputReportSize\":5,\"featureReportSize\":0,\"elements\":[{\"usage\":1,\"usagePage\":9,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":44,\"flags\":2},{\"usage\":2,\"usagePage\":9,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":45,\"flags\":2},{\"usage\":3,\"usagePage\":9,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":46,\"flags\":2},{\"usage\":4,\"usagePage\":9,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":47,\"flags\":2},{\"usage\":5,\"usagePage\":9,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":48,\"flags\":2},{\"usage\":6,\"usagePage\":9,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":49,\"flags\":2},{\"usage\":7,\"usagePage\":9,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":50,\"flags\":2},{\"usage\":8,\"usagePage\":9,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":51,\"flags\":2},{\"usage\":9,\"usagePage\":9,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":52,\"flags\":2},{\"usage\":10,\"usagePage\":9,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":53,\"flags\":2},{\"usage\":11,\"usagePage\":9,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":54,\"flags\":2},{\"usage\":12,\"usagePage\":9,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":55,\"flags\":2},{\"usage\":1,\"usagePage\":65280,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":0,\"physicalMin\":0,\"physicalMax\":0,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":1,\"reportOffsetInBits\":56,\"flags\":2},{\"usage\":49,\"usagePage\":1,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":255,\"physicalMin\":0,\"physicalMax\":255,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":8,\"reportOffsetInBits\":32,\"flags\":2},{\"usage\":48,\"usagePage\":1,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":255,\"physicalMin\":0,\"physicalMax\":255,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":8,\"reportOffsetInBits\":24,\"flags\":2},{\"usage\":50,\"usagePage\":1,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":255,\"physicalMin\":0,\"physicalMax\":255,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":8,\"reportOffsetInBits\":16,\"flags\":2},{\"usage\":53,\"usagePage\":1,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":255,\"physicalMin\":0,\"physicalMax\":255,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":8,\"reportOffsetInBits\":8,\"flags\":2},{\"usage\":57,\"usagePage\":1,\"unit\":20,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":7,\"physicalMin\":0,\"physicalMax\":315,\"collectionIndex\":0,\"reportType\":1,\"reportId\":1,\"reportCount\":1,\"reportSizeInBits\":4,\"reportOffsetInBits\":40,\"flags\":66},{\"usage\":2,\"usagePage\":65280,\"unit\":0,\"unitExponent\":0,\"logicalMin\":0,\"logicalMax\":255,\"physicalMin\":0,\"physicalMax\":255,\"collectionIndex\":0,\"reportType\":2,\"reportId\":1,\"reportCount\":4,\"reportSizeInBits\":8,\"reportOffsetInBits\":8,\"flags\":2}],\"collections\":[]}";

        [StructLayout(LayoutKind.Explicit, Size = 8)]
        private struct TwinReport : IInputStateTypeInfo
        {
            [FieldOffset(0)] public byte reportId;
            [FieldOffset(1)] public byte rz;
            [FieldOffset(2)] public byte z;
            [FieldOffset(3)] public byte x;
            [FieldOffset(4)] public byte y;
            [FieldOffset(5)] public byte hatAndButtons1to4;
            [FieldOffset(6)] public byte buttons5to12;
            [FieldOffset(7)] public byte rest;
            public FourCC format => new FourCC('H', 'I', 'D');

            public static TwinReport Neutral => new TwinReport { reportId = 1, rz = 128, z = 128, x = 128, y = 128, hatAndButtons1to4 = 0x0F };
        }

        private static InputDeviceDescription Description => new InputDeviceDescription
        {
            interfaceName = "HID", product = "Twin USB Gamepad      ", capabilities = Caps
        };

        public override void Setup()
        {
            base.Setup();
            GenericPadSupport.Reinstall();
        }

        [Test]
        public void TwinPads_BecomeTwoGamepads()
        {
            InputSystem.AddDevice(Description);
            InputSystem.AddDevice(Description);
            InputSystem.Update();
            Assert.AreEqual(2, Gamepad.all.Count, "both pads are gamepads");
            Assert.AreEqual(0, Joystick.all.Count);
        }

        [Test]
        public void SameNameButAnotherVendor_IsLeftAlone()
        {
            InputDeviceDescription other = Description;
            other.capabilities = Caps.Replace("\"vendorId\":2064", "\"vendorId\":4660");
            InputSystem.AddDevice(other);
            InputSystem.Update();
            Assert.AreEqual(0, Gamepad.all.Count, "a different adapter keeps its own layout");

            InputSystem.AddDevice(Description);
            InputSystem.Update();
            Assert.AreEqual(1, Gamepad.all.Count, "the real adapter is still mapped");
        }

        [Test]
        public void TwinPad_ButtonsAndStickReachTheRightControls()
        {
            InputSystem.AddDevice(Description);
            InputSystem.Update();
            Gamepad pad = Gamepad.all[0];

            TwinReport r = TwinReport.Neutral;
            InputSystem.QueueStateEvent(pad, r);
            InputSystem.Update();
            Assert.AreEqual(0f, pad.leftStick.ReadValue().x, 0.05f, "stick centred");
            Assert.IsFalse(pad.buttonSouth.isPressed);
            Assert.IsFalse(pad.dpad.up.isPressed, "hat released");

            r.x = 0;                                     // stick fully left
            r.hatAndButtons1to4 = 0x0F | (1 << 7);      // button 4 (bottom)
            r.buttons5to12 = (1 << 1) | (1 << 5);       // button 6 (R2) and button 10 (START)
            InputSystem.QueueStateEvent(pad, r);
            InputSystem.Update();
            Assert.Less(pad.leftStick.ReadValue().x, -0.9f, "left stick left");
            Assert.IsTrue(pad.buttonSouth.isPressed, "button 4 is the bottom (A) button");
            Assert.IsTrue(pad.rightTrigger.isPressed, "R2 is the right trigger");
            Assert.IsTrue(pad.startButton.isPressed, "START");
            Assert.IsFalse(pad.buttonNorth.isPressed);
            Assert.IsFalse(pad.leftTrigger.isPressed);

            r = TwinReport.Neutral;
            r.x = 255;                                   // stick fully right
            r.hatAndButtons1to4 = 0x00 | (1 << 4);      // d-pad up, button 1 (top)
            r.buttons5to12 = 1 << 0;                    // button 5 (L2)
            InputSystem.QueueStateEvent(pad, r);
            InputSystem.Update();
            Assert.Greater(pad.leftStick.ReadValue().x, 0.9f, "left stick right");
            Assert.IsTrue(pad.buttonNorth.isPressed, "button 1 is the top button");
            Assert.IsTrue(pad.leftTrigger.isPressed, "L2 is the left trigger");
            Assert.IsTrue(pad.dpad.up.isPressed, "d-pad up");
            Assert.IsFalse(pad.buttonSouth.isPressed);
        }
    }
}