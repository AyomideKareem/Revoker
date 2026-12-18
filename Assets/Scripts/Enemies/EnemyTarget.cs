using System.Collections;
using UnityEngine;

namespace Revoker
{
    public enum EnemyBehavior
    {
        Stationary,
        PatrolStrafe,
        Chaser
    }

    /// <summary>
    /// Geometric construct enemy target with idle life, hit flash, weakpoint support, and telegraphed fire.
    /// </summary>
    public class EnemyTarget : MonoBehaviour, IDamageable
    {
        [Header("Stats")]
        public float maxHealth = 75f;
        public int scoreValue = 100;
        public EnemyBehavior behavior = EnemyBehavior.PatrolStrafe;

        [Header("Motion")]
        public float strafeDistance = 3.2f;
        public float strafeSpeed = 1.6f;
        public float chaseSpeed = 3.2f;
        public float preferredRange = 9f;

        [Header("Combat")]
        public bool canShoot = true;
        public float fireCooldown = 2.6f;
        public float projectileSpeed = 14f;
        public float projectileDamage = 15f;
        public float sightRange = 36f;

        [Header("Rig References")]
        public Transform visualRoot;
        public Transform coreVisual;
        public Transform muzzlePoint;

        public float CurrentHealth { get; private set; }
        public bool IsAlive { get; private set; } = true;

        Vector3 _spawnPos;
        Vector3 _visualBasePos;
        Vector3 _visualBaseScale;
        float _phaseOffset;
        float _fireTimer;
        Renderer[] _renderers;
        MaterialPropertyBlock _flashBlock;
        Coroutine _flashRoutine;
        Material _projectileMat;

        void Awake()
        {
            CurrentHealth = maxHealth;
            _spawnPos = transform.position;
            _phaseOffset = (transform.position.x * 0.7f + transform.position.z * 1.3f);
            _fireTimer = Random.Range(0.9f, fireCooldown);

            if (visualRoot == null) visualRoot = transform;
            _visualBasePos = visualRoot.localPosition;
            _visualBaseScale = visualRoot.localScale;
            _renderers = GetComponentsInChildren<Renderer>(true);
            _flashBlock = new MaterialPropertyBlock();

            var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _projectileMat = new Material(lit);
            _projectileMat.SetColor("_BaseColor", Palette.EnemyCore);
            _projectileMat.EnableKeyword("_EMISSION");
            _projectileMat.SetColor("_EmissionColor", Palette.EnemyCore * 2.4f);
        }

        void OnEnable()
        {
            GameLoop.Instance?.RegisterEnemy(this);
        }

        void Update()
        {
            if (!IsAlive) return;
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;

            var player = FindPlayer();
            UpdateBehavior(player);
            UpdateVisualLife();
            UpdateCombat(player);
        }

        FPSController FindPlayer()
        {
            return GameLoop.Instance != null ? GameLoop.Instance.Player : null;
        }

        void UpdateBehavior(FPSController player)
        {
            float dt = Time.deltaTime;
            if (player != null)
            {
                Vector3 toPlayer = player.transform.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.01f)
                {
                    Quaternion look = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, look, dt * 6f);
                }
            }

            if (behavior == EnemyBehavior.PatrolStrafe)
            {
                float offset = Mathf.Sin(Time.time * strafeSpeed + _phaseOffset) * strafeDistance;
                Vector3 target = _spawnPos + Vector3.right * offset;
                transform.position = Vector3.Lerp(transform.position, target, dt * 5f);
            }
            else if (behavior == EnemyBehavior.Chaser && player != null)
            {
                Vector3 toPlayer = player.transform.position - transform.position;
                toPlayer.y = 0f;
                float dist = toPlayer.magnitude;
                if (dist > preferredRange && dist < sightRange)
                {
                    Vector3 step = toPlayer.normalized * (chaseSpeed * dt);
                    if (!Physics.SphereCast(transform.position + Vector3.up * 0.9f, 0.55f, toPlayer.normalized, out var hit, step.magnitude + 0.3f, ~0, QueryTriggerInteraction.Ignore)
                        || hit.collider.GetComponentInParent<FPSController>() != null)
                    {
                        transform.position += step;
                    }
                }
            }
        }

        void UpdateVisualLife()
        {
            float bob = Mathf.Sin(Time.time * 2.4f + _phaseOffset) * 0.09f;
            float tilt = Mathf.Sin(Time.time * 1.4f + _phaseOffset) * 4f;
            if (visualRoot != transform)
            {
                visualRoot.localPosition = _visualBasePos + Vector3.up * bob;
                visualRoot.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }
            if (coreVisual != null)
            {
                coreVisual.Rotate(0f, 95f * Time.deltaTime, 45f * Time.deltaTime, Space.Self);
            }
        }

        void UpdateCombat(FPSController player)
        {
            if (!canShoot || player == null) return;

            Vector3 eye = muzzlePoint != null ? muzzlePoint.position : transform.position + Vector3.up * 1.4f;
            Vector3 target = player.transform.position + Vector3.up * 1.0f;
            Vector3 delta = target - eye;
            float dist = delta.magnitude;
            if (dist > sightRange) return;

            _fireTimer -= Time.deltaTime;
            if (_fireTimer > 0f) return;

            if (Physics.Raycast(eye, delta.normalized, out var hit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<FPSController>() == null)
                {
                    _fireTimer = 0.6f;
                    return;
                }
            }

            _fireTimer = fireCooldown;
            FireProjectile(eye, delta.normalized);
        }

        void FireProjectile(Vector3 origin, Vector3 dir)
        {
            var orb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            orb.name = "EnemyOrb";
            orb.transform.position = origin + dir * 0.45f;
            orb.transform.localScale = Vector3.one * 0.28f;
            var col = orb.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var rend = orb.GetComponent<Renderer>();
            if (rend != null) rend.sharedMaterial = _projectileMat;

            var proj = orb.AddComponent<EnemyProjectile>();
            proj.Launch(dir, projectileSpeed, projectileDamage);
            VfxPool.Instance?.SpawnBurst(origin, Palette.EnemyCore, 5, 0.5f, 0.7f);
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, bool isCritical)
        {
            if (!IsAlive) return;

            CurrentHealth -= amount;
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(HitFeedbackCoroutine());

            if (CurrentHealth <= 0f)
                Die();
        }

        IEnumerator HitFeedbackCoroutine()
        {
            if (_renderers != null)
            {
                _flashBlock.SetColor("_BaseColor", Palette.TextLight);
                foreach (var r in _renderers)
                    if (r != null) r.SetPropertyBlock(_flashBlock);
            }

            if (visualRoot != transform)
                visualRoot.localScale = _visualBaseScale * 1.12f;

            yield return new WaitForSeconds(0.075f);

            if (_renderers != null)
            {
                foreach (var r in _renderers)
                    if (r != null) r.SetPropertyBlock(null);
            }

            if (visualRoot != transform)
                visualRoot.localScale = _visualBaseScale;
        }

        void Die()
        {
            IsAlive = false;
            GameAudio.Instance?.PlayEnemyDestroy();
            VfxPool.Instance?.SpawnBurst(transform.position + Vector3.up * 1.0f, Palette.EnemyCore, 18, 1.3f, 1.25f);
            VfxPool.Instance?.SpawnBurst(transform.position + Vector3.up * 1.0f, Palette.EnemyBody, 12, 1.0f, 1.0f);
            GameLoop.Instance?.NotifyEnemyDefeated(this, scoreValue);
            Destroy(gameObject);
        }
    }
}
