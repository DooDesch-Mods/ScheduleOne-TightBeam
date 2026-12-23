using System;
using HarmonyLib;
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Phone;
using TightBeam.Config;
using TightBeam.Lighting;

namespace TightBeam.Patches
{
    /// <summary>
    /// The lamp key. While the Flashlight item is in hand the key works the item, and while the beam is cut by a fault it
    /// hits the device instead of switching it off. In every other case the game's method runs untouched.
    /// The patch sits on Update because the IL2CPP build has ToggleFlashlight compiled into it, so a patch on that method
    /// never sees the key. It also leaves other mods alone that switch the phone through ToggleFlashlight.
    /// </summary>
    [HarmonyPatch(typeof(Phone), nameof(Phone.Update))]
    internal static class LampKey
    {
        private static bool Prefix(Phone __instance)
        {
            var controller = FlashlightController.Instance;
            if (!TightBeamPreferences.Enabled || !controller.WantsLampKey) return true;
            try { return !Pressed(__instance) || !controller.LampKeyPressed(); }
            catch (Exception ex) { Diag.Error("lamp-key", ex); return true; }
        }

        // The checks of Phone.Update itself: typing, paused, a menu open, in a vehicle, gamepad inside the phone.
        private static bool Pressed(Phone phone)
        {
            var key = phone._toggleFlashlightInputAction;
            if (key == null || !key.action.WasPressedThisFrame()) return false;
            if (GameInput.IsTyping || Singleton<PauseMenu>.Instance.IsPaused || Player.Local.IsInVehicle) return false;
            if (!phone.IsOpen) return PlayerSingleton<PlayerCamera>.Instance.ActiveUIElementCount == 0;
            return !GameInput.GetCurrentInputDeviceIsGamepad();
        }
    }
}
