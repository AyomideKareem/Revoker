using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Cinematic lobby camera for the live 3D Main Menu: either frames the hero operator
    /// on the right side of the screen (CoD MW lobby style) or orbits an arena focal point.
    /// </summary>
    public class TitleBackdropOrbit : MonoBehaviour
    {
        public bool heroShowcaseMode = true;
        public Vector3 focusPoint = Vector3.zero;
        public Vector3 heroLookOffset = new Vector3(0f, 1.12f, 0f);
        public float distance = 3.65f;
        public float height = 1.32f;
        public float swayAmplitude = 2.2f;
        public float swaySpeed = 0.28f;
        public float degreesPerSecond = 4.5f;

        float _angle;

        void Start()
        {
            _angle = 180f;
            ApplyPose();
        }

        void Update()
        {
            if (heroShowcaseMode)
                ApplyPose();
            else
            {
                _angle += degreesPerSecond * Time.unscaledDeltaTime;
                ApplyPose();
            }
        }

        void ApplyPose()
        {
            if (heroShowcaseMode)
            {
                float t = Time.unscaledTime;
                float sway = Mathf.Sin(t * swaySpeed) * swayAmplitude;
                float breathY = Mathf.Sin(t * 0.45f) * 0.028f;
                float rad = (180f + sway) * Mathf.Deg2Rad;
                Vector3 camPos = focusPoint + new Vector3(Mathf.Sin(rad) * distance, height + breathY, Mathf.Cos(rad) * distance);
                transform.position = camPos;
                transform.LookAt(focusPoint + heroLookOffset);
            }
            else
            {
                float rad = _angle * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Sin(rad) * distance, height, Mathf.Cos(rad) * distance);
                transform.position = focusPoint + offset;
                transform.LookAt(focusPoint);
            }
        }
    }
}
