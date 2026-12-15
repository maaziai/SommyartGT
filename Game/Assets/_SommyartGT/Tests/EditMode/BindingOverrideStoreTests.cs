using NUnit.Framework;
using SommyartGT.Controls;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SommyartGT.Tests.EditMode
{
    public class BindingOverrideStoreTests
    {
        private const string TestKey = "SommyartGT.Tests.BindingOverrides";

        [TearDown]
        public void TearDown() => PlayerPrefs.DeleteKey(TestKey);

        [Test]
        public void SavedRebinding_IsRestored_InANewControlsInstance()
        {
            var first = new SommyartGTControls();
            var second = new SommyartGTControls();
            try
            {
                first.Driving.Throttle.ApplyBindingOverride(0, "<Keyboard>/w");
                BindingOverrideStore.Save(first.asset, TestKey);

                Assert.IsTrue(BindingOverrideStore.Load(second.asset, TestKey), "Nothing was loaded");
                Assert.AreEqual("<Keyboard>/w", second.Driving.Throttle.bindings[0].effectivePath);
            }
            finally
            {
                Object.DestroyImmediate(first.asset);
                Object.DestroyImmediate(second.asset);
            }
        }

        [Test]
        public void Load_WithNothingSaved_ReturnsFalse_AndKeepsDefaults()
        {
            var controls = new SommyartGTControls();
            try
            {
                string before = controls.Driving.Throttle.bindings[0].effectivePath;
                Assert.IsFalse(BindingOverrideStore.Load(controls.asset, TestKey));
                Assert.AreEqual(before, controls.Driving.Throttle.bindings[0].effectivePath);
            }
            finally
            {
                Object.DestroyImmediate(controls.asset);
            }
        }

        [Test]
        public void Reset_RemovesOverrides_AndSavedData()
        {
            var controls = new SommyartGTControls();
            try
            {
                string original = controls.Driving.Throttle.bindings[0].path;
                controls.Driving.Throttle.ApplyBindingOverride(0, "<Keyboard>/w");
                BindingOverrideStore.Save(controls.asset, TestKey);

                BindingOverrideStore.Reset(controls.asset, TestKey);

                Assert.AreEqual(original, controls.Driving.Throttle.bindings[0].effectivePath);
                Assert.IsFalse(PlayerPrefs.HasKey(TestKey));
            }
            finally
            {
                Object.DestroyImmediate(controls.asset);
            }
        }
    }
}
