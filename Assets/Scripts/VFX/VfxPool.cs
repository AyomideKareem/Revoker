using System.Collections;
using UnityEngine;
using UnityEngine.Pool;

namespace Revoker
{
    /// <summary>
    /// Pooled palette-colored particle bursts and hitscan tracer lines.
    /// </summary>
    public class VfxPool : MonoBehaviour
    {
        public static VfxPool Instance { get; private set; }

        ObjectPool<ParticleSystem> _burstPool;
        ObjectPool<LineRenderer> _tracerPool;
        Material _particleMat;
        Material _tracerMat;

        public static VfxPool EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("VfxPool");
            return go.AddComponent<VfxPool>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            var spriteShader = Shader.Find("Sprites/Default");
            _particleMat = new Material(spriteShader);
            _tracerMat = new Material(spriteShader);

            _burstPool = new ObjectPool<ParticleSystem>(
                CreateBurst,
                ps => ps.gameObject.SetActive(true),
                ps => { ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); ps.gameObject.SetActive(false); },
                ps => { if (ps != null) Destroy(ps.gameObject); },
                false, 12, 40);

            _tracerPool = new ObjectPool<LineRenderer>(
                CreateTracer,
                lr => lr.gameObject.SetActive(true),
                lr => lr.gameObject.SetActive(false),
                lr => { if (lr != null) Destroy(lr.gameObject); },
                false, 8, 24);
        }

        ParticleSystem CreateBurst()
        {
            var go = new GameObject("VfxBurst");
            go.transform.SetParent(transform);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.gravityModifier = 0.55f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var col = ps.colorOverLifetime;
            col.enabled = true;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _particleMat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        LineRenderer CreateTracer()
        {
            var go = new GameObject("VfxTracer");
            go.transform.SetParent(transform);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.startWidth = 0.032f;
            lr.endWidth = 0.012f;
            lr.sharedMaterial = _tracerMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 2;
            return lr;
        }

        public void SpawnBurst(Vector3 position, Color color, int count = 10, float speedScale = 1f, float sizeScale = 1f)
        {
            var ps = _burstPool.Get();
            ps.transform.position = position;

            var main = ps.main;
            main.startColor = color;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f * speedScale, 5.2f * speedScale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f * sizeScale, 0.18f * sizeScale);

            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            var col = ps.colorOverLifetime;
            col.color = grad;

            ps.Emit(count);
            StartCoroutine(ReleaseBurstAfter(ps, 0.5f));
        }

        public void SpawnTracer(Vector3 start, Vector3 end, Color color)
        {
            var lr = _tracerPool.Get();
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startColor = color;
            lr.endColor = Palette.WithAlpha(color, 0.25f);
            StartCoroutine(FadeTracer(lr, color));
        }

        IEnumerator ReleaseBurstAfter(ParticleSystem ps, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (ps != null) _burstPool.Release(ps);
        }

        IEnumerator FadeTracer(LineRenderer lr, Color color)
        {
            const float dur = 0.07f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
            {
                if (lr == null) yield break;
                float a = 1f - t;
                lr.startColor = Palette.WithAlpha(color, a);
                lr.endColor = Palette.WithAlpha(color, a * 0.2f);
                yield return null;
            }
            if (lr != null) _tracerPool.Release(lr);
        }
    }
}
