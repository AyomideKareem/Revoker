using System;
using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// High-velocity simulated ballistic projectile with continuous swept raycast collision,
    /// subtle gravity drop, muzzle-to-aim convergence, and tracer trail.
    /// </summary>
    public class BulletProjectile : MonoBehaviour
    {
        MeshFilter _meshFilter;
        MeshRenderer _meshRenderer;
        TrailRenderer _trail;

        Vector3 _simPos;
        Vector3 _visualOffset;
        Vector3 _velocity;
        float _gravity;
        float _damage;
        float _critMultiplier;
        float _lifeRemaining;
        bool _isPlayerShot;
        bool _active;
        Action<BulletProjectile> _release;
        readonly RaycastHit[] _hitBuffer = new RaycastHit[16];

        public void Initialize(Material bulletMat, Material trailMat)
        {
            _meshFilter = gameObject.AddComponent<MeshFilter>();
            _meshRenderer = gameObject.AddComponent<MeshRenderer>();
            _meshRenderer.sharedMaterial = bulletMat;
            _meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;

            _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.time = 0.065f;
            _trail.startWidth = 0.016f;
            _trail.endWidth = 0.002f;
            _trail.minVertexDistance = 0.15f;
            _trail.sharedMaterial = trailMat;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.numCapVertices = 2;
            _trail.emitting = false;
        }

        public void Launch(
            Vector3 aimOrigin,
            Vector3 muzzleOrigin,
            Vector3 direction,
            float speed,
            float gravityScale,
            float damage,
            float critMultiplier,
            bool isPlayerShot,
            Mesh projectileMesh,
            Color tracerColor,
            Action<BulletProjectile> releaseCallback)
        {
            _simPos = aimOrigin;
            _visualOffset = muzzleOrigin - aimOrigin;
            _velocity = direction.normalized * speed;
            _gravity = 9.81f * gravityScale;
            _damage = damage;
            _critMultiplier = critMultiplier;
            _isPlayerShot = isPlayerShot;
            _lifeRemaining = 2.2f;
            _release = releaseCallback;
            _active = true;

            if (_meshFilter != null && projectileMesh != null)
                _meshFilter.sharedMesh = projectileMesh;

            transform.localScale = Vector3.one * (isPlayerShot ? 2.4f : 2.8f);
            if (_trail != null) _trail.emitting = false;

            // Prevent muzzle-through-wall penetration: verify unobstructed path from safe aimOrigin to muzzleOrigin
            Vector3 muzzleDelta = muzzleOrigin - aimOrigin;
            float muzzleDist = muzzleDelta.magnitude;
            if (muzzleDist > 0.0001f && TrySweptHit(aimOrigin, muzzleDelta / muzzleDist, muzzleDist + 0.03f, out RaycastHit blockHit))
            {
                transform.position = blockHit.point;
                HandleImpact(blockHit);
                Despawn();
                return;
            }

            transform.position = muzzleOrigin;
            transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 90f, 0f);

            if (_trail != null)
            {
                _trail.Clear();
                _trail.startColor = tracerColor;
                _trail.endColor = Palette.WithAlpha(tracerColor, 0f);
                _trail.startWidth = isPlayerShot ? 0.016f : 0.024f;
                _trail.emitting = true;
            }
        }

        void Update()
        {
            if (!_active) return;
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;

            float dt = Time.deltaTime;
            _lifeRemaining -= dt;
            if (_lifeRemaining <= 0f)
            {
                Despawn();
                return;
            }

            _velocity += Vector3.down * (_gravity * dt);
            Vector3 nextSimPos = _simPos + _velocity * dt;
            Vector3 step = nextSimPos - _simPos;
            float dist = step.magnitude;

            if (dist > 0.0001f)
            {
                Vector3 dir = step / dist;
                // Continuous multi-hit swept collision along true ballistic path (never skips walls behind friendly colliders)
                if (TrySweptHit(_simPos, dir, dist, out RaycastHit hit))
                {
                    transform.position = hit.point;
                    HandleImpact(hit);
                    Despawn();
                    return;
                }
            }

            _simPos = nextSimPos;
            // Smoothly converge visual bullet from muzzle onto true aim trajectory within first ~40 ms
            _visualOffset = Vector3.Lerp(_visualOffset, Vector3.zero, dt * 36f);
            transform.position = _simPos + _visualOffset;
            if (_velocity.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(_velocity.normalized) * Quaternion.Euler(0f, 90f, 0f);
        }

        bool TrySweptHit(Vector3 origin, Vector3 direction, float distance, out RaycastHit bestHit)
        {
            bestHit = default;
            int count = Physics.RaycastNonAlloc(origin, direction, _hitBuffer, distance, ~0, QueryTriggerInteraction.Ignore);
            float minDist = float.MaxValue;
            float closestWallDist = distance;
            bool foundExact = false;
            bool exactIsEnemy = false;

            for (int i = 0; i < count; i++)
            {
                var h = _hitBuffer[i];
                if (!IsValidTarget(h.collider)) continue;

                bool isEnemy = h.collider.GetComponent<EnemyWeakpoint>() != null || h.collider.GetComponentInParent<EnemyTarget>() != null;
                if (!isEnemy && h.distance < closestWallDist)
                    closestWallDist = h.distance;

                if (h.distance < minDist)
                {
                    minDist = h.distance;
                    bestHit = h;
                    foundExact = true;
                    exactIsEnemy = isEnemy;
                }
            }

            if (foundExact && exactIsEnemy)
                return true;

            // Wall-safe Call of Duty bullet hit-forgiveness for player shots (never penetrates cover!)
            if (_isPlayerShot && closestWallDist > 0.05f)
            {
                float assistRadius = _damage >= 100f ? 0.16f : 0.10f;
                int sCount = Physics.SphereCastNonAlloc(origin, assistRadius, direction, _hitBuffer, closestWallDist, ~0, QueryTriggerInteraction.Ignore);
                float bestEnemyDist = float.MaxValue;
                bool foundEnemy = false;
                RaycastHit bestEnemyHit = default;
                float bestHeadDist = float.MaxValue;
                bool foundHead = false;
                RaycastHit bestHeadHit = default;

                for (int i = 0; i < sCount; i++)
                {
                    var h = _hitBuffer[i];
                    if (h.collider == null || h.distance >= closestWallDist) continue;
                    if (h.collider.GetComponent<EnemyWeakpoint>() != null)
                    {
                        if (h.distance < bestHeadDist)
                        {
                            bestHeadDist = h.distance;
                            bestHeadHit = h;
                            foundHead = true;
                        }
                    }
                    else if (h.collider.GetComponentInParent<EnemyTarget>() != null)
                    {
                        if (h.distance < bestEnemyDist)
                        {
                            bestEnemyDist = h.distance;
                            bestEnemyHit = h;
                            foundEnemy = true;
                        }
                    }
                }

                if (foundHead && (!foundEnemy || bestHeadDist <= bestEnemyDist + 0.35f))
                {
                    bestHit = bestHeadHit;
                    return true;
                }
                if (foundEnemy)
                {
                    bestHit = bestEnemyHit;
                    return true;
                }
            }

            return foundExact;
        }

        bool IsValidTarget(Collider col)
        {
            if (col == null) return false;
            if (_isPlayerShot)
                return col.GetComponentInParent<FPSController>() == null;
            return col.GetComponentInParent<EnemyTarget>() == null;
        }

        void HandleImpact(RaycastHit hit)
        {
            if (_isPlayerShot)
            {
                var weakpoint = hit.collider.GetComponent<EnemyWeakpoint>();
                var damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null)
                {
                    bool crit = weakpoint != null;
                    float finalDmg = crit ? _damage * _critMultiplier : _damage;
                    damageable.TakeDamage(finalDmg, hit.point, hit.normal, crit);
                    if (GameAudio.Instance != null) GameAudio.Instance.PlayHit(crit);
                    if (GameLoop.Instance != null && GameLoop.Instance.Weapon != null)
                        GameLoop.Instance.Weapon.NotifyHit(crit);
                    VfxPool.Instance?.SpawnBurst(
                        hit.point + hit.normal * 0.04f,
                        crit ? Palette.HitConfirm : Palette.EnemyCore,
                        crit ? 12 : 8,
                        crit ? 1.25f : 0.9f,
                        crit ? 1.05f : 0.85f);
                    return;
                }
            }
            else
            {
                var player = hit.collider.GetComponentInParent<FPSController>();
                if (player != null)
                {
                    player.TakeDamage(_damage);
                    VfxPool.Instance?.SpawnBurst(hit.point, Palette.DamageFlash, 8, 0.9f, 0.9f);
                    return;
                }
            }

            // World / cover impact sparks + dust puff
            VfxPool.Instance?.SpawnBurst(hit.point + hit.normal * 0.03f, Palette.HitConfirm, 5, 0.75f, 0.55f);
            VfxPool.Instance?.SpawnBurst(hit.point + hit.normal * 0.05f, Palette.Cover, 3, 0.35f, 0.95f);
        }

        void Despawn()
        {
            _active = false;
            if (_trail != null)
            {
                _trail.emitting = false;
                _trail.Clear();
            }
            _release?.Invoke(this);
        }
    }
}
