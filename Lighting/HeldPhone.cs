using System;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.Phone;
using UnityEngine;
using UnityEngine.Rendering;

namespace TightBeam.Lighting
{
    /// <summary>
    /// The phone held up in front of the player while its light is on and the hand is free. It is made of the meshes of
    /// the player's own phone, sits where the game puts held items and is drawn like one of them, only on this machine.
    /// </summary>
    internal sealed class HeldPhone
    {
        // Held items in this game are small and close to the eye, so they do not sink into walls. The phone follows that:
        // everything below is real size and real distance, and Scale brings it close.
        private const float Scale = 0.36f;
#if DEBUG
        internal static Vector3 Rest = new Vector3(0.205f, -0.150f, 0.40f);
        internal static Vector3 RestTurn = new Vector3(14f, -11f, -4f);
#else
        private static readonly Vector3 Rest = new Vector3(0.205f, -0.150f, 0.40f);
        private static readonly Vector3 RestTurn = new Vector3(14f, -11f, -4f);
#endif
        private static readonly Vector3 Down = new Vector3(0.05f, -0.30f, -0.08f);
        private static readonly Vector3 DownTurn = new Vector3(38f, 14f, 10f);

        // The phone's own axes: X runs up along the phone, Y comes out of the screen, Z points to the player's left.
        private static readonly Quaternion FacePlayer = Quaternion.LookRotation(Vector3.left, Vector3.back);
        private static readonly Vector3 Led = new Vector3(0.0612f, -0.0062f, -0.020f);
        private const float ScreenLong = 0.120f, ScreenWide = 0.065f, ScreenFront = 0.0037f;

        private GameObject _root;
        private Material _screen;
        private float _raise, _raiseVel;
        private float _nextBuild;

        /// <summary>0 = out of view, 1 = held up.</summary>
        internal float Raised => _root != null ? Mathf.Clamp01(_raise) : 0f;

        /// <summary>The lamp on the back of the phone. Only valid while the phone exists.</summary>
        internal Vector3 LedWorld => _root.transform.TransformPoint(Led);

        /// <summary>Whether the hand is free to hold the phone up.</summary>
        internal static bool HandFree()
        {
            if (!PlayerSingleton<PlayerInventory>.InstanceExists || !PlayerSingleton<Phone>.InstanceExists) return false;
            var inv = PlayerSingleton<PlayerInventory>.Instance;
            if (inv.Equippable != null || !inv.HotbarEnabled || PlayerSingleton<Phone>.Instance.IsOpen) return false;
            var box = inv.EquipContainer;
            if (box == null || !box.gameObject.activeInHierarchy) return false;
            // The arms the game shows for punching and for some weapons.
            return !(Singleton<ViewmodelAvatar>.InstanceExists && Singleton<ViewmodelAvatar>.Instance.IsVisible);
        }

        internal void Tick(bool up, LampMotion motion, float dt, float focus, float light, float fault, Color color)
        {
            if (!up && _root == null) return;
            if (_root == null && !Build()) return;
            if (!_root.activeInHierarchy && _root.activeSelf) _raise = _raiseVel = 0f;   // the game hid the hand itself

            // A quick, slightly overshooting lift; put away faster than taken out.
            float want = up ? 1f : 0f, k = up ? 150f : 210f, c = up ? 17f : 29f;
            for (float left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.008f)
            {
                float h = Mathf.Min(left, 0.008f);
                _raiseVel += ((want - _raise) * k - _raiseVel * c) * h;
                _raise += _raiseVel * h;
            }
            bool show = up || _raise > 0.02f;
            if (_root.activeSelf != show) _root.SetActive(show);
            if (!show) { _raise = _raiseVel = 0f; return; }

            float away = 1f - _raise;
            var t = _root.transform;
            t.localPosition = (Rest + Down * away + motion.Shift) * Scale;
            t.localRotation = motion.Tilt * Quaternion.Euler(RestTurn + DownTurn * away) * FacePlayer;

            if (_screen == null) return;
            _screen.SetVector("_State", new Vector4(focus, light, fault, 1.1f));
            Color lin = color.linear;
            _screen.SetVector("_Accent", new Vector4(lin.r, lin.g, lin.b, ScreenLong / ScreenWide));
        }

        internal void Hide()
        {
            _raise = _raiseVel = 0f;
            if (_root != null && _root.activeSelf) _root.SetActive(false);
        }

        private bool Build()
        {
            if (Time.time < _nextBuild) return false;
            _nextBuild = Time.time + 5f;
            try
            {
                var model = PlayerSingleton<Phone>.Instance.phoneModel;
                var box = PlayerSingleton<PlayerInventory>.Instance.EquipContainer;
                if (model == null || box == null) { Core.Log?.Warning("TightBeam: the phone model is not there, the phone stays out of view."); return false; }

                int layer = LayerMask.NameToLayer("Viewmodel");
                var root = new GameObject("TightBeamPhone");
                root.layer = layer;
                root.transform.SetParent(box, false);
                root.transform.localScale = Vector3.one * Scale;

                int parts = 0;
                var from = model.transform;
                for (int i = 0; i < from.childCount; i++)
                {
                    var child = from.GetChild(i);
                    var filter = child.GetComponent<MeshFilter>();
                    var render = child.GetComponent<MeshRenderer>();
                    if (filter == null || render == null || filter.sharedMesh == null || child.name == "Screen") continue;
                    var go = Part(child.name, root.transform, layer, filter.sharedMesh, render.sharedMaterials);
                    go.transform.localPosition = child.localPosition;
                    go.transform.localRotation = child.localRotation;
                    go.transform.localScale = child.localScale;
                    parts++;
                }
                if (parts == 0)
                {
                    UnityEngine.Object.Destroy(root);
                    _nextBuild = float.MaxValue;
                    Core.Log?.Warning("TightBeam: the phone model has no parts to show, the phone stays out of view.");
                    return false;
                }
                if (BeamAssets.Screen != null && BeamAssets.Quad != null)
                {
                    if (_screen == null) _screen = new Material(BeamAssets.Screen) { name = "TightBeamPhoneScreen", hideFlags = HideFlags.DontUnloadUnusedAsset };
                    var go = Part("Screen", root.transform, layer, BeamAssets.Quad, null);
                    go.GetComponent<MeshRenderer>().sharedMaterial = _screen;
                    go.transform.localPosition = new Vector3(0f, ScreenFront, 0f);
                    go.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.right);
                    go.transform.localScale = new Vector3(ScreenWide, ScreenLong, 1f);
                }
                _root = root;
                _raise = _raiseVel = 0f;
                Core.Log?.Msg($"TightBeam: the phone is ready to be held ({parts} parts).");
                return true;
            }
            catch (Exception ex) { Diag.Error("held-phone.build", ex); return false; }
        }

        private static GameObject Part(string name, Transform parent, int layer, Mesh mesh, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Material> mats)
        {
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            if (mats != null) r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }
    }
}
