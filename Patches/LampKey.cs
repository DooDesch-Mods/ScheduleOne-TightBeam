using System;
using HarmonyLib;
using Il2CppScheduleOne.UI.Phone;
using TightBeam.Config;
using TightBeam.Lighting;

namespace TightBeam.Patches
{
    /// <summary>
    /// The lamp key. The game calls ToggleFlashlight for it after its own checks (typing, paused, a menu open, in a
    /// vehicle). While the Flashlight item is in hand the key works the item, and while the beam is cut by a fault it
    /// hits the device instead of switching it off. In every other case the game's method runs untouched. That includes
    /// other mods that call the method to switch the phone (Based does at Mr. Vance's): only a real key press counts.
    /// </summary>
    [HarmonyPatch(typeof(Phone), nameof(Phone.ToggleFlashlight))]
    internal static class LampKey
    {
        private static bool Prefix(Phone __instance)
        {
            if (!TightBeamPreferences.Enabled || LampSource.Direct) return true;
            try { return !KeyPressed(__instance) || !FlashlightController.Instance.LampKeyPressed(); }
            catch (Exception ex) { Diag.Error("lamp-key", ex); return true; }
        }

        private static bool KeyPressed(Phone phone)
        {
            var input = phone._toggleFlashlightInputAction;
            return input != null && input.action.WasPressedThisFrame();
        }
    }
}
