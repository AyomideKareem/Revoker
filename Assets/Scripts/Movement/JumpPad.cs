using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Electromagnetic stunt jump pad that launches the player along a configured trajectory,
    /// resets double-jump, and pulses with cyan energy.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class JumpPad : MonoBehaviour
    {
        public Vector3 launchVelocity = new Vector3(0f, 15.5f, 9.5f);
        public bool useLocalDirection = true;
        public float cooldown = 0.28f;
        public Transform pulseRing;

        float _nextTriggerTime;

        void Update()
        {
            if (pulseRing != null)
            {
                float s = 1f + Mathf.Sin(Time.time * 4.5f) * 0.08f;
                pulseRing.localScale = new Vector3(s, 1f, s);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (Time.time < _nextTriggerTime) return;
            var player = other.GetComponentInParent<FPSController>();
            if (player == null) return;

            _nextTriggerTime = Time.time + cooldown;
            Vector3 worldVel = useLocalDirection ? transform.TransformDirection(launchVelocity) : launchVelocity;
            player.LaunchFromPad(worldVel);
            GameAudio.Instance?.PlayLaunchPad();
            VfxPool.Instance?.SpawnBurst(transform.position + Vector3.up * 0.25f, Palette.WeaponAccent, 14, 1.35f, 1.1f);
        }
    }
}
