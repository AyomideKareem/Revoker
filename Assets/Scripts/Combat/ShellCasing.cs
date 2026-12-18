using System;
using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Pooled spinning brass shell casing ejected on weapon fire.
    /// </summary>
    public class ShellCasing : MonoBehaviour
    {
        MeshFilter _meshFilter;
        MeshRenderer _meshRenderer;
        Vector3 _velocity;
        Vector3 _spin;
        float _life;
        bool _active;
        Action<ShellCasing> _release;

        public void Initialize(Material mat)
        {
            _meshFilter = gameObject.AddComponent<MeshFilter>();
            _meshRenderer = gameObject.AddComponent<MeshRenderer>();
            _meshRenderer.sharedMaterial = mat;
            _meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Eject(Vector3 position, Vector3 rightDir, Vector3 upDir, Vector3 fwdDir, Mesh shellMesh, Action<ShellCasing> release)
        {
            if (_meshFilter != null && shellMesh != null)
                _meshFilter.sharedMesh = shellMesh;

            transform.position = position;
            transform.rotation = UnityEngine.Random.rotation;
            transform.localScale = Vector3.one * 1.35f;

            _velocity = rightDir * UnityEngine.Random.Range(1.6f, 2.5f)
                      + upDir * UnityEngine.Random.Range(1.3f, 2.0f)
                      - fwdDir * UnityEngine.Random.Range(0.2f, 0.7f);
            _spin = new Vector3(
                UnityEngine.Random.Range(-540f, 540f),
                UnityEngine.Random.Range(-540f, 540f),
                UnityEngine.Random.Range(-540f, 540f));
            _life = 0.85f;
            _release = release;
            _active = true;
        }

        void Update()
        {
            if (!_active) return;
            float dt = Time.deltaTime;
            _life -= dt;
            if (_life <= 0f)
            {
                _active = false;
                _release?.Invoke(this);
                return;
            }

            _velocity += Vector3.down * (9.81f * dt);
            transform.position += _velocity * dt;
            transform.Rotate(_spin * dt, Space.Self);
        }
    }
}
