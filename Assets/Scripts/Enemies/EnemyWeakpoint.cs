using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Marker component placed on an enemy's critical core/head collider for bonus damage.
    /// </summary>
    public class EnemyWeakpoint : MonoBehaviour
    {
        public EnemyTarget owner;
    }
}
