using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Telegraphed geometric projectile fired by enemy sentinel shapes.
    /// </summary>
    public class EnemyProjectile : MonoBehaviour
    {
        Vector3 _velocity;
        float _damage;
        float _lifeRemaining;

        public void Launch(Vector3 direction, float speed, float damage, float lifetime = 4.5f)
        {
            _velocity = direction.normalized * speed;
            _damage = damage;
            _lifeRemaining = lifetime;
        }

        void Update()
        {
            if (GameLoop.Instance != null && GameLoop.Instance.State != RunState.Running)
                return;

            float dt = Time.deltaTime;
            _lifeRemaining -= dt;
            if (_lifeRemaining <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 step = _velocity * dt;
            if (Physics.SphereCast(transform.position, 0.16f, _velocity.normalized, out var hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<EnemyTarget>() == null)
                {
                    var player = hit.collider.GetComponentInParent<FPSController>();
                    if (player != null)
                        player.TakeDamage(_damage);

                    VfxPool.Instance?.SpawnBurst(hit.point, Palette.EnemyCore, 8, 0.8f, 0.9f);
                    Destroy(gameObject);
                    return;
                }
            }

            transform.position += step;
            transform.Rotate(0f, 360f * dt, 180f * dt, Space.Self);
        }
    }
}
