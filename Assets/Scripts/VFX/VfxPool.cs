using System.Collections;
using UnityEngine;
using UnityEngine.Pool;

namespace Revoker
{
    /// <summary>
    /// Pooled palette-colored particle bursts, simulated ballistic bullets, and brass shell casings.
    /// </summary>
    public class VfxPool : MonoBehaviour
    {
        public static VfxPool Instance { get; private set; }

        ObjectPool<ParticleSystem> _burstPool;
        ObjectPool<BulletProjectile> _bulletPool;
        ObjectPool<ShellCasing> _shellPool;

        Material _particleMat;
        Material _bulletMat;
        Material _trailMat;
        Material _shellMat;

        public static VfxPool EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("VfxPool");
            return go.AddComponent<VfxPool>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            var spriteShader = Shader.Find("Sprites/Default");
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? spriteShader;

            _particleMat = new Material(spriteShader);
            _trailMat = new Material(spriteShader);

            _bulletMat = new Material(litShader);
            _bulletMat.SetColor("_BaseColor", Palette.PickupAmmo);
            _bulletMat.EnableKeyword("_EMISSION");
            _bulletMat.SetColor("_EmissionColor", new Color(2.6f, 1.8f, 0.55f, 1f));

            _shellMat = new Material(litShader);
            _shellMat.SetColor("_BaseColor", Palette.PickupAmmo);
            _shellMat.SetFloat("_Metallic", 0.7f);
            _shellMat.SetFloat("_Smoothness", 0.55f);

            _burstPool = new ObjectPool<ParticleSystem>(
                CreateBurst,
                ps => ps.gameObject.SetActive(true),
                ps => { ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); ps.gameObject.SetActive(false); },
                ps => { if (ps != null) Destroy(ps.gameObject); },
                false, 16, 48);

            _bulletPool = new ObjectPool<BulletProjectile>(
                CreateBullet,
                b => b.gameObject.SetActive(true),
                b => b.gameObject.SetActive(false),
                b => { if (b != null) Destroy(b.gameObject); },
                false, 20, 64);

            _shellPool = new ObjectPool<ShellCasing>(
                CreateShell,
                s => s.gameObject.SetActive(true),
                s => s.gameObject.SetActive(false),
                s => { if (s != null) Destroy(s.gameObject); },
                false, 16, 40);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        ParticleSystem CreateBurst()
        {
            var go = new GameObject("VfxBurst");
            go.transform.SetParent(transform);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.gravityModifier = 0.55f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var col = ps.colorOverLifetime;
            col.enabled = true;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _particleMat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        BulletProjectile CreateBullet()
        {
            var go = new GameObject("SimulatedBullet");
            go.transform.SetParent(transform);
            var bp = go.AddComponent<BulletProjectile>();
            bp.Initialize(_bulletMat, _trailMat);
            return bp;
        }

        ShellCasing CreateShell()
        {
            var go = new GameObject("ShellCasing");
            go.transform.SetParent(transform);
            var sc = go.AddComponent<ShellCasing>();
            sc.Initialize(_shellMat);
            return sc;
        }

        public void SpawnBurst(Vector3 position, Color color, int count = 10, float speedScale = 1f, float sizeScale = 1f)
        {
            var ps = _burstPool.Get();
            ps.transform.position = position;

            var main = ps.main;
            main.startColor = color;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f * speedScale, 5.2f * speedScale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f * sizeScale, 0.18f * sizeScale);

            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            var col = ps.colorOverLifetime;
            col.color = grad;

            ps.Emit(count);
            StartCoroutine(ReleaseBurstAfter(ps, 0.5f));
        }

        public void SpawnBullet(
            Vector3 aimOrigin,
            Vector3 muzzleOrigin,
            Vector3 direction,
            float speed,
            float gravityScale,
            float damage,
            float critMultiplier,
            bool isPlayerShot,
            Mesh projectileMesh,
            Color tracerColor)
        {
            var bp = _bulletPool.Get();
            bp.Launch(aimOrigin, muzzleOrigin, direction, speed, gravityScale, damage, critMultiplier, isPlayerShot, projectileMesh, tracerColor, ReleaseBullet);
        }

        public void SpawnShell(Vector3 position, Vector3 rightDir, Vector3 upDir, Vector3 fwdDir, Mesh shellMesh)
        {
            if (shellMesh == null) return;
            var sc = _shellPool.Get();
            sc.Eject(position, rightDir, upDir, fwdDir, shellMesh, ReleaseShell);
        }

        void ReleaseBullet(BulletProjectile bp)
        {
            if (bp != null) _bulletPool.Release(bp);
        }

        void ReleaseShell(ShellCasing sc)
        {
            if (sc != null) _shellPool.Release(sc);
        }

        IEnumerator ReleaseBurstAfter(ParticleSystem ps, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (ps != null) _burstPool.Release(ps);
        }
    }
}
