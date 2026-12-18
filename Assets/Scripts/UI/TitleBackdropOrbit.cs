using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Slow idle orbit around a focal point for the live 3D Title backdrop.
    /// </summary>
    public class TitleBackdropOrbit : MonoBehaviour
    {
        public Vector3 focusPoint = new Vector3(0f, 1.8f, 4f);
        public float distance = 22f;
        public float height = 9.5f;
        public float degreesPerSecond = 4.5f;

        float _angle;

        void Start()
        {
            _angle = 25f;
            ApplyPose();
        }

        void Update()
        {
            _angle += degreesPerSecond * Time.unscaledDeltaTime;
            ApplyPose();
        }

        void ApplyPose()
        {
            float rad = _angle * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Sin(rad) * distance, height, Mathf.Cos(rad) * distance);
            transform.position = focusPoint + offset;
            transform.LookAt(focusPoint);
        }
    }
}
