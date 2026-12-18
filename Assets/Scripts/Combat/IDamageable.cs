using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Contract for any target, enemy, or destructible shape that receives weapon damage.
    /// </summary>
    public interface IDamageable
    {
        void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, bool isCritical);
    }
}
