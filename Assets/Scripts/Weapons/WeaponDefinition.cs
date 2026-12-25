using UnityEngine;

namespace Revoker
{
    public enum FireMode
    {
        SemiAuto,
        FullAuto
    }

    public enum SniperScopeStyle
    {
        WarzoneOpenHousing,
        ClassicFullMask
    }

    /// <summary>
    /// Data-driven definition for a weapon in the player's arsenal.
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponDefinition", menuName = "Revoker/Weapon Definition")]
    public class WeaponDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string weaponId = "rifle";
        public string displayName = "MK-4 CARBINE";
        public Sprite silhouetteIcon;

        [Header("Rig & Animation")]
        public GameObject gunPrefab;
        public GameObject additionalMeshesPrefab;
        public string magazineChildName;
        public RuntimeAnimatorController armsController;
        public RuntimeAnimatorController gunController;
        public Vector3 armsLocalOffset = new Vector3(0.08f, 0.00f, -0.03f);
        public Vector3 gunLocalOffset = Vector3.zero;
        public Vector3 gunLocalEuler = Vector3.zero;
        public Vector3 muzzleLocalOffset = new Vector3(-0.63f, 0.14f, 0f);
        public float muzzleFlashScale = 0.24f;

        [Header("Ballistics")]
        public FireMode fireMode = FireMode.FullAuto;
        public float damage = 26f;
        public float critMultiplier = 2f;
        public int pelletsPerShot = 1;
        public float fireInterval = 0.14f;
        public float range = 120f;
        public float muzzleVelocity = 115f;
        public float bulletGravityScale = 0.35f;
        public float hipSpreadDegrees = 0.9f;
        public float adsSpreadDegrees = 0.15f;
        public Mesh projectileMesh;
        public Mesh shellMesh;

        [Header("Ammo & Reload")]
        public int magazineSize = 24;
        public int startingReserve = 120;
        public int pickupAmmoAmount = 24;
        public float reloadDuration = 1.15f;

        [Header("ADS & Feel")]
        public float adsFov = 56f;
        public float adsSpeed = 12f;
        public float cameraRecoilPitch = 1.1f;
        public float cameraRecoilYaw = 0.35f;
        public float viewmodelRecoilKick = 0.025f;

        [Header("Audio")]
        public AudioClip fireClip;
        public AudioClip reloadClip;
        public float audioPitch = 1.0f;
        public float audioGain = 0.55f;

        [Header("Sniper Scope")]
        public bool useScopeOverlay;
        public SniperScopeStyle scopeStyle = SniperScopeStyle.WarzoneOpenHousing;
        public float scopeZoomFov = 18f;
        public float scopeAltZoomFov = 10f;
        public float scopeSwayAmplitude = 0.28f;
        public float scopeSensitivityMultiplier = 0.28f;

        [Header("Melee")]
        public bool isMelee;
        public float meleeRange = 2.6f;
        public float meleeRadius = 0.52f;
        public float backstabDamage = 160f;
        public float moveSpeedMultiplier = 1.0f;
    }
}
