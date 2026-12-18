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
        public Vector3 focusPoint = new Vector3(0.4f, 2.09f, 1.8f);
        public Vector3 heroLookOffset = new Vector3(-0.62f, 1.24f, 0f);
        public float distance = 3.55f;
        public float height = 1.44f;
        public float swayAmplitude = 6.5f;
        public float swaySpeed = 0.35f;
        public float degreesPerSecond = 4.5f;

        float _angle;

        void Start()
        {
            _angle = 195f;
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
                float sway = Mathf.Sin(Time.unscaledTime * swaySpeed) * swayAmplitude;
                float rad = (186f + sway) * Mathf.Deg2Rad;
                Vector3 camPos = focusPoint + new Vector3(Mathf.Sin(rad) * distance, height, Mathf.Cos(rad) * distance);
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
