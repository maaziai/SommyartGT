using System.Linq;
using NUnit.Framework;
using SommyartGT.Controls;
using UnityEditor;
using UnityEngine.InputSystem;

namespace SommyartGT.Tests.EditMode
{
    public class InputAssetTests
    {
        private const string AssetPath = "Assets/_SommyartGT/Settings/Input/SommyartGTControls.inputactions";

        private static readonly string[] DrivingActions =
        {
            "Steer", "Throttle", "Brake", "Handbrake", "ShiftUp", "ShiftDown", "Camera", "Pause"
        };

        private static InputActionAsset Load() => AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);

        [Test]
        public void InputAsset_Loads_WithDrivingAndUiMaps()
        {
            InputActionAsset asset = Load();
            Assert.IsNotNull(asset, $"No InputActionAsset at {AssetPath}");
            Assert.IsNotNull(asset.FindActionMap("Driving"), "Driving map missing");
            Assert.IsNotNull(asset.FindActionMap("UI"), "UI map missing");
        }

        [Test]
        public void ControlScheme_Exists([Values("Keyboard", "Gamepad", "Touch")] string scheme)
        {
            Assert.GreaterOrEqual(Load().FindControlSchemeIndex(scheme), 0, $"Control scheme {scheme} missing");
        }

        [Test]
        public void DrivingAction_IsBound_InScheme(
            [ValueSource(nameof(DrivingActions))] string actionName,
            [Values("Keyboard", "Gamepad")] string scheme)
        {
            AssertBoundInScheme("Driving", actionName, scheme);
        }

        [Test]
        public void UiSubmit_IsBound_InScheme([Values("Keyboard", "Gamepad")] string scheme)
        {
            AssertBoundInScheme("UI", "Submit", scheme);
        }

        private static void AssertBoundInScheme(string mapName, string actionName, string scheme)
        {
            InputAction action = Load().FindActionMap(mapName).FindAction(actionName);
            Assert.IsNotNull(action, $"{mapName}/{actionName} missing");

            bool bound = action.bindings.Any(b =>
                !b.isComposite &&
                !string.IsNullOrEmpty(b.path) &&
                !string.IsNullOrEmpty(b.groups) &&
                b.groups.Split(';').Contains(scheme));

            Assert.IsTrue(bound, $"{mapName}/{actionName} has no binding in the {scheme} scheme");
        }

        [Test]
        public void GeneratedWrapper_ExposesDrivingActions()
        {
            var controls = new SommyartGTControls();
            try
            {
                Assert.IsNotNull(controls.Driving.Steer);
                Assert.IsNotNull(controls.Driving.Pause);
                Assert.IsNotNull(controls.UI.Get());
            }
            finally
            {
                // The generated Dispose() calls Object.Destroy, which edit mode forbids.
                UnityEngine.Object.DestroyImmediate(controls.asset);
            }
        }
    }
}
