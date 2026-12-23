using System;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Misc;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.Phone;
using TightBeam.Config;
using UnityEngine;

namespace TightBeam.Lighting
{
    internal enum LampKind { Phone = 0, Torch = 1 }

    /// <summary>
    /// Which device the light comes from and whether it is switched on. The phone's state is the game's own and is only
    /// read here. The Flashlight item has no switch in the game - it shines for as long as it is held - so its state is
    /// kept here, and the lamp key works the item instead of the phone while the item is in hand.
    /// </summary>
    internal static class LampSource
    {
        internal static LampKind Kind { get; private set; }
        internal static bool On { get; private set; }

        /// <summary>The held Flashlight item, or null.</summary>
        internal static Il2CppScheduleOne.Tools.Flashlight Torch { get; private set; }
        /// <summary>Where the item's light sits, or null.</summary>
        internal static Transform TorchLamp { get; private set; }

        /// <summary>True while our own code switches the phone, so the lamp key patch lets the call through.</summary>
        internal static bool Direct { get; private set; }

        private static bool _torchOn = true;
        private static IntPtr _seen;
        private static ToggleableLight _lens;
        private static bool _lensLit;

        /// <summary>Read both devices. False when the game could not be read and the last state still stands.</summary>
        internal static bool Refresh()
        {
            try
            {
                FindTorch();
                if (Torch != null && Torch.gameObject.activeInHierarchy && !InVehicle())
                {
                    Kind = LampKind.Torch;
                    On = _torchOn;
                    return true;
                }
                Kind = LampKind.Phone;
                On = false;
                if (PlayerSingleton<Phone>.InstanceExists)
                {
                    // The game drives PhoneFlashlight.SetActive(FlashlightOn && !IsInVehicle) every frame, so the active
                    // flag is the effective "flashlight on and visible" signal with the vehicle already folded in.
                    var pf = PlayerSingleton<Phone>.Instance.PhoneFlashlight;
                    On = pf != null && pf.activeSelf;
                }
                return true;
            }
            catch (Exception ex) { Diag.Warn("flashlight.read", ex); return false; }
        }

        private static bool InVehicle()
        {
            var p = Player.Local;
            return p != null && p.IsInVehicle;
        }

        private static void FindTorch()
        {
            var eq = TightBeamPreferences.TorchItem && PlayerSingleton<PlayerInventory>.InstanceExists
                ? PlayerSingleton<PlayerInventory>.Instance.Equippable : null;
            if (eq == null) { Forget(); return; }
            if (eq.Pointer == _seen) return;
            Forget();
            _seen = eq.Pointer;
            Torch = eq.TryCast<Il2CppScheduleOne.Tools.Flashlight>();
            if (Torch == null) return;
            var light = Torch.GetComponentInChildren<Light>(true);
            TorchLamp = light != null ? light.transform : Torch.transform;
            _lens = Torch.GetComponentInChildren<ToggleableLight>(true);
            _lensLit = _lens != null && _lens.isOn;
        }

        private static void Forget()
        {
            Torch = null; TorchLamp = null; _lens = null;
            _seen = IntPtr.Zero;
        }

        /// <summary>Light or darken the glass of the item. The game swaps materials for this, so it only runs on a change.</summary>
        internal static void ShowLens(bool lit)
        {
            if (_lens == null || _lensLit == lit) return;
            _lensLit = lit;
            _lens.isOn = lit;
        }

        internal static void ToggleTorch() => _torchOn = !_torchOn;

        /// <summary>Switch whichever device is in use. The phone goes through the game's own call, with its sound, its
        /// effect on being seen and its co-op message.</summary>
        internal static void Set(bool on)
        {
            if (Kind == LampKind.Torch) { _torchOn = on; return; }
            if (PlayerSingleton<Phone>.InstanceExists && PlayerSingleton<Phone>.Instance.FlashlightOn != on) FlipPhone();
        }

        internal static void Toggle()
        {
            if (Kind == LampKind.Torch) ToggleTorch();
            else if (PlayerSingleton<Phone>.InstanceExists) FlipPhone();
        }

        private static void FlipPhone()
        {
            Direct = true;
            try { PlayerSingleton<Phone>.Instance.ToggleFlashlight(); }
            finally { Direct = false; }
        }
    }
}
