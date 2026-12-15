using UnityEngine;
using UnityEngine.InputSystem;

namespace SommyartGT.Controls
{
    /// <summary>
    /// Saves and restores the player's key rebinding as JSON in PlayerPrefs.
    /// Only the overrides are stored, so new default bindings still reach players.
    /// </summary>
    public static class BindingOverrideStore
    {
        public const string DefaultKey = "SommyartGT.Input.BindingOverrides";

        public static void Save(InputActionAsset asset, string key = DefaultKey)
        {
            PlayerPrefs.SetString(key, asset.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }

        /// <returns>True if saved overrides were found and applied.</returns>
        public static bool Load(InputActionAsset asset, string key = DefaultKey)
        {
            if (!PlayerPrefs.HasKey(key)) return false;
            string json = PlayerPrefs.GetString(key);
            if (string.IsNullOrEmpty(json)) return false;
            asset.LoadBindingOverridesFromJson(json);
            return true;
        }

        /// <summary>Back to the default bindings, and forget the saved ones.</summary>
        public static void Reset(InputActionAsset asset, string key = DefaultKey)
        {
            asset.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }
}
