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
    /// hits the device instead of switching it off. In every other case the game's method runs untouched.
    /// </summary>
    [HarmonyPatch(typeof(Phone), nameof(Phone.ToggleFlashlight))]
    internal static class LampKey
    {
        private static bool Prefix()
        {
            if (!TightBeamPreferences.Enabled || LampSource.Direct) return true;
            try { return !FlashlightController.Instance.LampKeyPressed(); }
            catch (Exception ex) { Diag.Error("lamp-key", ex); return true; }
        }
    }
}
