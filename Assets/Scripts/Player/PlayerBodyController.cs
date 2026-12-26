using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Drives Player Nikto's Humanoid Animator (fluid locomotion, fire, hit flinch) and
    /// syncs the active world-space weapon prop cleanly to his right hand.
    /// </summary>
    public class PlayerBodyController : MonoBehaviour
    {
        [Header("References")]
        public FPSController player;
        public WeaponSystem weaponSystem;
        public Animator bodyAnimator;
        public bool mirrorWeaponRig = true;

        Transform _handAttachR;
        Transform _weaponHolder;
        readonly Dictionary<string, GameObject> _worldWeapons = new Dictionary<string, GameObject>();
        GameObject _activeWorldWeapon;

        Vector3 _prevPos;
        float _smoothMoveX;
        float _smoothMoveZ;

        void Awake()
        {
            if (player == null) player = GetComponentInParent<FPSController>();
            if (weaponSystem == null && player != null)
                weaponSystem = player.GetComponentInChildren<WeaponSystem>(true);
            if (bodyAnimator == null)
                bodyAnimator = GetComponentInChildren<Animator>(true);

            _handAttachR = GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ValveBiped.Bip01_R_Hand");
            _prevPos = transform.position;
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
            SetLayerRecursive(player != null ? player.playerBodyLayer : 8);
        }

        void OnDestroy()
        {
            if (weaponSystem != null)
                weaponSystem.WeaponSwitched -= OnWeaponSwitched;
        }

        void BuildWorldWeapons()
        {
            if (!mirrorWeaponRig || _handAttachR == null || weaponSystem == null) return;
            int layer = player != null ? player.playerBodyLayer : 8;

            var holder = new GameObject("WorldWeaponHolder");
            holder.transform.SetParent(transform, false);
            holder.layer = layer;
            _weaponHolder = holder.transform;

            for (int i = 0; i < weaponSystem.LoadoutCount; i++)
            {
                var def = weaponSystem.GetSlotDefinition(i);
                if (def == null || def.gunPrefab == null || _worldWeapons.ContainsKey(def.weaponId)) continue;

                var gun = Instantiate(def.gunPrefab, _weaponHolder, false);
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

        public void TriggerFire() => bodyAnimator?.SetTrigger("Fire");
        public void TriggerHit() => bodyAnimator?.SetTrigger("Hit");

        public Vector3 GetWorldMuzzlePosition()
        {
            if (_weaponHolder != null)
                return _weaponHolder.position + _weaponHolder.forward * 0.55f + _weaponHolder.up * 0.10f;
            return transform.position + transform.forward * 0.7f + Vector3.up * 1.35f;
        }

        public void SetLayerRecursive(int layer)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
        }

        void Update()
        {
            if (bodyAnimator == null) return;

            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            Vector3 worldVel = (transform.position - _prevPos) / dt;
            _prevPos = transform.position;
            worldVel.y = 0f;

            float maxSpd = player != null ? player.sprintSpeed : 10f;
            Vector3 localVel = transform.InverseTransformDirection(worldVel) / Mathf.Max(1f, maxSpd);

            _smoothMoveX = Mathf.Lerp(_smoothMoveX, Mathf.Clamp(localVel.x, -1f, 1f), dt * 12f);
            _smoothMoveZ = Mathf.Lerp(_smoothMoveZ, Mathf.Clamp(localVel.z, -1f, 1f), dt * 12f);

            bodyAnimator.SetFloat("MoveX", _smoothMoveX);
            bodyAnimator.SetFloat("MoveZ", _smoothMoveZ);
            bodyAnimator.SetBool("Crouch", player != null && (player.IsCrouching || player.IsSliding || player.IsVaulting));

            float targetPitch = player != null && player.IsVaulting ? 14f : (player != null && !player.IsGrounded ? -4f : 0f);
            bodyAnimator.transform.localRotation = Quaternion.Slerp(
                bodyAnimator.transform.localRotation,
                Quaternion.Euler(targetPitch, 0f, 0f),
                dt * 12f);
        }

        void LateUpdate()
        {
            if (_weaponHolder != null && _handAttachR != null)
            {
                float pitch = player != null ? player.Pitch : 0f;
                _weaponHolder.position = _handAttachR.position + transform.up * -0.02f + transform.forward * 0.08f;
                _weaponHolder.rotation = transform.rotation * Quaternion.Euler(pitch * 0.45f, 0f, 0f);
            }
        }
    }
}
