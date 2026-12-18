using UnityEngine;

namespace Revoker
{
    public enum PickupKind
    {
        Health,
        Ammo
    }

    /// <summary>
    /// Rotating geometric arena pickup for health or ammo.
    /// </summary>
    public class ArenaPickup : MonoBehaviour
    {
        public PickupKind kind = PickupKind.Ammo;
        public float amount = 24f;

        Vector3 _basePos;
        float _phase;
        bool _collected;

        void Start()
        {
            _basePos = transform.position;
            _phase = transform.position.x + transform.position.z;
        }

        void Update()
        {
            transform.Rotate(0f, 110f * Time.deltaTime, 0f, Space.World);
            float bob = Mathf.Sin(Time.time * 2.5f + _phase) * 0.14f;
            transform.position = _basePos + Vector3.up * bob;
        }

        void OnTriggerEnter(Collider other)
        {
            if (_collected) return;
            var player = other.GetComponentInParent<FPSController>();
            if (player == null) return;

            if (kind == PickupKind.Health)
            {
                if (player.CurrentHealth >= player.maxHealth - 0.5f) return;
                player.Heal(amount);
                GameShell.Instance?.ShowBannerToast($"+{(int)amount} HP", Palette.PickupHealth);
            }
            else
            {
                var weapon = player.GetComponentInChildren<WeaponSystem>();
                if (weapon == null) return;
                int add = weapon.ActiveDefinition != null ? weapon.ActiveDefinition.pickupAmmoAmount : (int)amount;
                weapon.AddAmmoToActiveOrAll(add);
                GameShell.Instance?.ShowBannerToast($"+{add} AMMO", Palette.PickupAmmo);
            }

            _collected = true;
            GameAudio.Instance?.PlayPickup();
            VfxPool.Instance?.SpawnBurst(transform.position, kind == PickupKind.Health ? Palette.PickupHealth : Palette.PickupAmmo, 12, 1f, 1f);
            Destroy(gameObject);
        }
    }
}
