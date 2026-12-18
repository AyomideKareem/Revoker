using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Procedural tactical stance, breathing, aim pitch, and locomotion for Nikto's ValveBiped rig.
    /// Also mirrors the currently equipped weapon in world space for shadows and 3rd-person view.
    /// </summary>
    public class PlayerBodyController : MonoBehaviour
    {
        [Header("References")]
        public FPSController player;
        public WeaponSystem weaponSystem;
        public bool mirrorWeaponRig = true;

        Transform _pelvis;
        Transform _spine1;
        Transform _spine2;
        Transform _head;
        Transform _lUpperArm, _lForearm, _lHand;
        Transform _rUpperArm, _rForearm, _rHand;
        Transform _lThigh, _lCalf, _lFoot;
        Transform _rThigh, _rCalf, _rFoot;
        Transform _handAttachR;

        readonly Dictionary<Transform, Quaternion> _restLocalRots = new Dictionary<Transform, Quaternion>();
        readonly Dictionary<string, GameObject> _worldWeapons = new Dictionary<string, GameObject>();
        GameObject _activeWorldWeapon;
        float _stridePhase;
        Vector3 _pelvisRestLocalPos;

        void Awake()
        {
            if (player == null) player = GetComponentInParent<FPSController>();
            if (weaponSystem == null && player != null)
                weaponSystem = player.GetComponentInChildren<WeaponSystem>(true);

            CacheBones();
        }

        void Start()
        {
            if (weaponSystem != null)
            {
                BuildWorldWeapons();
                weaponSystem.WeaponSwitched += OnWeaponSwitched;
                if (weaponSystem.ActiveDefinition != null)
                    OnWeaponSwitched(weaponSystem.ActiveIndex, weaponSystem.ActiveDefinition);
            }
        }

        void OnDestroy()
        {
            if (weaponSystem != null)
                weaponSystem.WeaponSwitched -= OnWeaponSwitched;
        }

        void CacheBones()
        {
            Transform Find(string n)
            {
                var t = GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n);
                if (t != null && !_restLocalRots.ContainsKey(t))
                    _restLocalRots[t] = t.localRotation;
                return t;
            }

            _pelvis = Find("ValveBiped.Bip01_Pelvis");
            if (_pelvis != null) _pelvisRestLocalPos = _pelvis.localPosition;
            _spine1 = Find("ValveBiped.Bip01_Spine1");
            _spine2 = Find("ValveBiped.Bip01_Spine2");
            _head = Find("ValveBiped.Bip01_Head1");

            _lUpperArm = Find("ValveBiped.Bip01_L_UpperArm");
            _lForearm = Find("ValveBiped.Bip01_L_Forearm");
            _lHand = Find("ValveBiped.Bip01_L_Hand");

            _rUpperArm = Find("ValveBiped.Bip01_R_UpperArm");
            _rForearm = Find("ValveBiped.Bip01_R_Forearm");
            _rHand = Find("ValveBiped.Bip01_R_Hand");

            _lThigh = Find("ValveBiped.Bip01_L_Thigh");
            _lCalf = Find("ValveBiped.Bip01_L_Calf");
            _lFoot = Find("ValveBiped.Bip01_L_Foot");

            _rThigh = Find("ValveBiped.Bip01_R_Thigh");
            _rCalf = Find("ValveBiped.Bip01_R_Calf");
            _rFoot = Find("ValveBiped.Bip01_R_Foot");

            _handAttachR = Find("ValveBiped.Bip01_R_Hand");
        }

        void BuildWorldWeapons()
        {
            if (!mirrorWeaponRig || _handAttachR == null || weaponSystem == null) return;
            int layer = gameObject.layer;

            var holder = new GameObject("WorldWeaponHolder");
            holder.transform.SetParent(transform, false);
            holder.layer = layer;

            for (int i = 0; i < weaponSystem.LoadoutCount; i++)
            {
                var def = weaponSystem.GetSlotDefinition(i);
                if (def == null || def.gunPrefab == null || _worldWeapons.ContainsKey(def.weaponId)) continue;

                var gun = Instantiate(def.gunPrefab, holder.transform, false);
                gun.name = $"World_{def.weaponId}";
                gun.transform.localScale = Vector3.one;
                gun.transform.localPosition = Vector3.zero;
                gun.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

                if (def.additionalMeshesPrefab != null && !string.IsNullOrEmpty(def.magazineChildName))
                {
                    var magBone = gun.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Magazine");
                    var magSrc = def.additionalMeshesPrefab.transform.Find(def.magazineChildName);
                    if (magBone != null && magSrc != null)
                    {
                        var mag = Instantiate(magSrc.gameObject, magBone, false);
                        mag.transform.localPosition = Vector3.zero;
                        mag.transform.localRotation = Quaternion.identity;
                    }
                }

                foreach (var t in gun.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = layer;
                foreach (var smr in gun.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    smr.updateWhenOffscreen = true;

                gun.SetActive(false);
                _worldWeapons[def.weaponId] = gun;
            }
        }

        void OnWeaponSwitched(int idx, WeaponDefinition def)
        {
            if (_activeWorldWeapon != null) _activeWorldWeapon.SetActive(false);
            if (def != null && _worldWeapons.TryGetValue(def.weaponId, out var next))
            {
                _activeWorldWeapon = next;
                _activeWorldWeapon.SetActive(true);
            }
        }

        public void SetLayerRecursive(int layer)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
        }

        void LateUpdate()
        {
            foreach (var kv in _restLocalRots)
                if (kv.Key != null) kv.Key.localRotation = kv.Value;

            float speedN = player != null && player.IsGrounded ? player.NormalizedSpeed : 0f;
            float pitch = player != null ? player.Pitch : 0f;

            if (speedN > 0.05f)
                _stridePhase += Time.deltaTime * (7.5f + speedN * 5.5f);
            else
                _stridePhase = Mathf.Lerp(_stridePhase, Mathf.Round(_stridePhase / Mathf.PI) * Mathf.PI, Time.deltaTime * 6f);

            float breath = Mathf.Sin(Time.time * 2.2f);
            float legSwing = Mathf.Sin(_stridePhase) * 26f * speedN;
            float lKnee = Mathf.Max(0f, -Mathf.Sin(_stridePhase)) * 38f * speedN;
            float rKnee = Mathf.Max(0f, Mathf.Sin(_stridePhase)) * 38f * speedN;

            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;

            void RotateWorld(Transform bone, float deg, Vector3 axis)
            {
                if (bone == null) return;
                bone.rotation = Quaternion.AngleAxis(deg, axis) * bone.rotation;
            }

            // Slight combat-ready spine lean + breathing + aim pitch
            RotateWorld(_spine1, 6f + breath * 1.1f + pitch * 0.15f, right);
            RotateWorld(_spine2, 4f + breath * 1.2f + pitch * 0.25f, right);
            RotateWorld(_spine2, -legSwing * 0.18f, up);
            RotateWorld(_head, -8f + pitch * 0.35f, right);

            // Tactical rifle/weapon ready stance (lower A-pose arms down + bend elbows forward)
            RotateWorld(_lUpperArm, 36f, fwd);
            RotateWorld(_lUpperArm, -38f, right);
            RotateWorld(_lUpperArm, 22f, up);
            RotateWorld(_lForearm, -46f, right);
            RotateWorld(_lForearm, 32f, up);

            RotateWorld(_rUpperArm, -36f, fwd);
            RotateWorld(_rUpperArm, -34f, right);
            RotateWorld(_rUpperArm, -12f, up);
            RotateWorld(_rForearm, -52f, right);
            RotateWorld(_rForearm, -16f, up);

            // Locomotion stride
            RotateWorld(_lThigh, legSwing, right);
            RotateWorld(_lCalf, lKnee, right);
            RotateWorld(_rThigh, -legSwing, right);
            RotateWorld(_rCalf, rKnee, right);

            if (_pelvis != null)
            {
                float bob = Mathf.Abs(Mathf.Sin(_stridePhase)) * 0.03f * speedN;
                _pelvis.localPosition = _pelvisRestLocalPos + new Vector3(0f, 0f, -bob);
            }

            if (_activeWorldWeapon != null && _handAttachR != null)
            {
                var holder = _activeWorldWeapon.transform.parent;
                if (holder != null)
                {
                    holder.position = _handAttachR.position + transform.up * -0.05f + transform.forward * 0.06f;
                    holder.rotation = transform.rotation * Quaternion.Euler(pitch * 0.35f, 0f, 0f);
                }
            }
        }
    }
}
