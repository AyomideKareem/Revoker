using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Procedural PCM audio synthesizer and mixer gain controller.
    /// Guarantees zero-silence placeholders with smooth 5 ms fade envelopes.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        public static GameAudio Instance { get; private set; }

        public static float MusicVol
        {
            get => _musicVol;
            set
            {
                _musicVol = Mathf.Clamp01(value);
                if (Instance != null) Instance.ApplyVolumes();
            }
        }

        public static float SFXVol
        {
            get => _sfxVol;
            set => _sfxVol = Mathf.Clamp01(value);
        }

        public static bool Ducked
        {
            get => _ducked;
            set
            {
                _ducked = value;
                if (Instance != null) Instance.ApplyVolumes();
            }
        }

        static float _musicVol = 0.45f;
        static float _sfxVol = 0.85f;
        static bool _ducked;

        AudioSource _sfxSource;
        AudioSource _ambientSource;

        public AudioClip ShootClip => _shootClip;
        public AudioClip SniperCrackClip => _sniperCrackClip;
        AudioClip _shootClip;
        AudioClip _sniperCrackClip;
        AudioClip _hitClip;
        AudioClip _critClip;
        AudioClip _reloadClip;
        AudioClip _destroyClip;
        AudioClip _hurtClip;
        AudioClip _pickupClip;
        AudioClip _milestoneClip;
        AudioClip _uiClickClip;
        AudioClip _uiHoverClip;
        AudioClip _ambientClip;
        AudioClip _slideClip;
        AudioClip _exoJumpClip;
        AudioClip _wallStepClip;
        AudioClip _launchPadClip;
        AudioClip _vaultClip;
        AudioClip _knifeSlashClip;
        AudioClip _knifeHitClip;
        AudioClip _knifeClinkClip;
        AudioClip _knifeSpinClip;
        AudioClip _knifeCatchClip;
        AudioClip _medalStdClip;
        AudioClip _medalHighClip;
        AudioClip _heartbeatClip;
        AudioClip _boltCycleClip;
        AudioClip _syringeDrawClip;
        AudioClip _syringeInjectClip;
        AudioClip _jumpTakeoffClip;
        AudioClip _jumpLandClip;
        AudioClip _ledgeGrabClip;

        const int SampleRate = 44100;

        public static GameAudio EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("GameAudio");
            return go.AddComponent<GameAudio>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.loop = true;
            _ambientSource.spatialBlend = 0f;

            SynthesizeAll();
            _ambientSource.clip = _ambientClip;
            ApplyVolumes();
            _ambientSource.Play();
        }

        void ApplyVolumes()
        {
            if (_ambientSource == null) return;
            float duckMul = _ducked ? 0.5f : 1f;
            _ambientSource.volume = _musicVol * 0.28f * duckMul;
        }

        public void PlayShoot() => PlaySfx(_shootClip, 0.55f, Random.Range(0.94f, 1.06f));
        public void PlayWeaponShot(float pitchScale, float gainScale) => PlayWeaponShot(null, pitchScale, gainScale);
        public void PlayWeaponShot(AudioClip customClip, float pitchScale, float gainScale)
        {
            var clip = customClip != null ? customClip : _shootClip;
            float jitter = customClip != null ? Random.Range(0.96f, 1.04f) : Random.Range(0.95f, 1.05f);
            PlaySfx(clip, gainScale, pitchScale * jitter);
        }
        public void PlayHit(bool critical) => PlaySfx(critical ? _critClip : _hitClip, critical ? 0.65f : 0.45f, Random.Range(0.96f, 1.04f));
        public void PlayReload(AudioClip customClip = null) => PlaySfx(customClip != null ? customClip : _reloadClip, 0.5f, 1f);
        public void PlayEnemyDestroy() => PlaySfx(_destroyClip, 0.65f, Random.Range(0.92f, 1.08f));
        public void PlayPlayerHurt() => PlaySfx(_hurtClip, 0.7f, Random.Range(0.95f, 1.05f));
        public void PlayPickup() => PlaySfx(_pickupClip, 0.55f, Random.Range(0.92f, 1.08f));
        public void PlayMilestone() => PlaySfx(_milestoneClip, 0.7f, 1f);
        public void PlayUiClick() => PlaySfx(_uiClickClip, 0.4f, 1f);
        public void PlayUiHover() => PlaySfx(_uiHoverClip, 0.22f, Random.Range(0.97f, 1.03f));
        public void PlaySlide() => PlaySfx(_slideClip, 0.52f, Random.Range(0.95f, 1.06f));
        public void PlayExoJump() => PlaySfx(_exoJumpClip, 0.55f, Random.Range(0.96f, 1.08f));
        public void PlayWallRunStep() => PlaySfx(_wallStepClip, 0.34f, Random.Range(0.92f, 1.12f));
        public void PlayLaunchPad() => PlaySfx(_launchPadClip, 0.72f, Random.Range(0.98f, 1.04f));
        public void PlayVault() => PlaySfx(_vaultClip, 0.45f, Random.Range(0.95f, 1.05f));
        public void PlayKnifeSlash() => PlaySfx(_knifeSlashClip, 0.55f, Random.Range(0.94f, 1.12f));
        public void PlayKnifeHit(bool stealthKill) => PlaySfx(_knifeHitClip, stealthKill ? 0.80f : 0.65f, stealthKill ? 0.88f : Random.Range(0.96f, 1.08f));
        public void PlayKnifeWallClink() => PlaySfx(_knifeClinkClip, 0.52f, Random.Range(0.92f, 1.15f));
        public void PlayKnifeSpin() => PlaySfx(_knifeSpinClip, 0.36f, Random.Range(0.96f, 1.12f));
        public void PlayKnifeCatch() => PlaySfx(_knifeCatchClip, 0.42f, Random.Range(0.92f, 1.06f));
        public void PlayMedalEarned(bool highTier) => PlaySfx(highTier ? _medalHighClip : _medalStdClip, highTier ? 0.65f : 0.52f, 1f);
        public void PlayHeartbeat(float intensity) => PlaySfx(_heartbeatClip, Mathf.Clamp01(intensity) * 0.32f, 1f);
        public void PlayBoltCycle() => PlaySfx(_boltCycleClip, 0.55f, Random.Range(0.96f, 1.04f));
        public void PlaySyringeDraw() => PlaySfx(_syringeDrawClip, 0.48f, Random.Range(0.97f, 1.03f));
        public void PlaySyringeInject() => PlaySfx(_syringeInjectClip, 0.68f, 1f);
        public void PlayJumpTakeoff() => PlaySfx(_jumpTakeoffClip, 0.36f, Random.Range(0.95f, 1.06f));
        public void PlayJumpLand(float impact) => PlaySfx(_jumpLandClip, Mathf.Lerp(0.30f, 0.82f, Mathf.Clamp01(impact)), Random.Range(0.92f, 1.05f));
        public void PlayLedgeGrab() => PlaySfx(_ledgeGrabClip, 0.56f, Random.Range(0.94f, 1.06f));

        void PlaySfx(AudioClip clip, float baseVol, float pitch)
        {
            if (clip == null || _sfxSource == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, baseVol * _sfxVol);
        }

        void SynthesizeAll()
        {
            _shootClip = CreateShootClip();
            _hitClip = CreateToneEnvelope("SFX_Hit", 0.06f, 1180f, 820f, 0.6f, false);
            _critClip = CreateDoublePing("SFX_Crit", 0.13f, 1320f, 1760f);
            _reloadClip = CreateReloadClip();
            _destroyClip = CreateToneEnvelope("SFX_Destroy", 0.24f, 340f, 75f, 0.75f, true);
            _hurtClip = CreateToneEnvelope("SFX_Hurt", 0.18f, 160f, 55f, 0.8f, true);
            _pickupClip = CreateToneEnvelope("SFX_Pickup", 0.10f, 880f, 1320f, 0.55f, false);
            _milestoneClip = CreateMilestoneClip();
            _uiClickClip = CreateNoiseBurst("SFX_UiClick", 0.025f, 0.45f);
            _uiHoverClip = CreateToneEnvelope("SFX_UiHover", 0.018f, 1480f, 920f, 0.26f, true);
            _ambientClip = CreateAmbientBed();
            _slideClip = CreateNoiseBurst("SFX_Slide", 0.35f, 0.55f);
            _exoJumpClip = CreateToneEnvelope("SFX_ExoJump", 0.18f, 220f, 540f, 0.65f, true);
            _wallStepClip = CreateToneEnvelope("SFX_WallStep", 0.07f, 190f, 95f, 0.5f, true);
            _launchPadClip = CreateToneEnvelope("SFX_LaunchPad", 0.32f, 160f, 980f, 0.75f, true);
            _vaultClip = CreateNoiseBurst("SFX_Vault", 0.12f, 0.5f);
            _knifeSlashClip = CreateNoiseBurst("SFX_KnifeSlash", 0.14f, 0.68f);
            _knifeHitClip = CreateToneEnvelope("SFX_KnifeHit", 0.16f, 420f, 110f, 0.82f, true);
            _knifeClinkClip = CreateDoublePing("SFX_KnifeClink", 0.11f, 2200f, 3150f);
            _knifeSpinClip = CreateToneEnvelope("SFX_KnifeSpin", 0.15f, 1450f, 2400f, 0.38f, true);
            _knifeCatchClip = CreateToneEnvelope("SFX_KnifeCatch", 0.07f, 240f, 95f, 0.55f, true);
            _medalStdClip = CreateDoublePing("SFX_MedalStd", 0.22f, 784f, 1046.5f);
            _medalHighClip = CreateMilestoneClip();
            _heartbeatClip = CreateToneEnvelope("SFX_Heartbeat", 0.16f, 58f, 38f, 0.72f, true);
            _boltCycleClip = CreateReloadClip();
            _syringeDrawClip = CreateDoublePing("SFX_SyringeDraw", 0.08f, 1680f, 2240f);
            _syringeInjectClip = CreateSyringeInjectClip();
            _jumpTakeoffClip = CreateToneEnvelope("SFX_JumpTakeoff", 0.11f, 120f, 210f, 0.42f, true);
            _jumpLandClip = CreateToneEnvelope("SFX_JumpLand", 0.13f, 130f, 38f, 0.78f, true);
            _ledgeGrabClip = CreateToneEnvelope("SFX_LedgeGrab", 0.09f, 240f, 75f, 0.65f, true);
            _sniperCrackClip = CreateSniperCrackClip();
        }

        static AudioClip CreateSniperCrackClip()
        {
            int len = (int)(0.52f * SampleRate);
            float[] data = new float[len];
            var rng = new System.Random(509);
            float lp = 0f;
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float sec = (float)i / SampleRate;
                float t = (float)i / len;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.22f);

                float crack = sec < 0.035f ? white * Mathf.Exp(-sec * 120f) * 0.95f : 0f;
                float freq = Mathf.Lerp(115f, 38f, Mathf.Clamp01(sec / 0.16f));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float boom = Mathf.Sin(phase) * Mathf.Exp(-sec * 18f) * 0.85f;
                float echo = lp * Mathf.Exp(-sec * 6.2f) * 0.42f * (1f - t * 0.35f);

                data[i] = Mathf.Clamp(crack + boom + echo, -0.95f, 0.95f);
            }
            return BuildClip("SFX_SniperCrack", data);
        }

        static AudioClip CreateSyringeInjectClip()
        {
            int len = (int)(0.42f * SampleRate);
            float[] data = new float[len];
            var rng = new System.Random(271);
            float lp = 0f;
            float phase = 0f;
            float thudPhase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float sec = (float)i / SampleRate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, n, 0.48f);

                // Weighty muffled chest-impact thud (0..55ms)
                float thud = 0f;
                if (sec < 0.06f)
                {
                    float tk = sec / 0.06f;
                    thudPhase += 2f * Mathf.PI * Mathf.Lerp(115f, 42f, tk) / SampleRate;
                    thud = Mathf.Sin(thudPhase) * Mathf.Pow(1f - tk, 1.8f) * 0.72f;
                }

                // Pressurized pneumatic hiss + warm medical surge
                float hissEnv = sec > 0.02f ? Mathf.Sin(Mathf.Min(1f, (t - 0.04f) * 7f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 3.8f) : 0f;
                float freq = Mathf.Lerp(420f, 680f, t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float chimeEnv = t > 0.14f ? Mathf.Pow(1f - (t - 0.14f) / 0.86f, 1.6f) * 0.22f : 0f;
                data[i] = Mathf.Clamp(thud + lp * hissEnv * 0.58f + Mathf.Sin(phase) * chimeEnv, -0.95f, 0.95f);
            }
            return BuildClip("SFX_SyringeInject", data);
        }

        static void ApplyEdgeFade(float[] samples)
        {
            int fade = Mathf.Min(samples.Length / 4, (int)(0.005f * SampleRate));
            for (int i = 0; i < fade; i++)
            {
                float w = (float)i / fade;
                samples[i] *= w;
                samples[samples.Length - 1 - i] *= w;
            }
        }

        static AudioClip BuildClip(string name, float[] samples)
        {
            ApplyEdgeFade(samples);
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        static AudioClip CreateShootClip()
        {
            int len = (int)(0.14f * SampleRate);
            float[] data = new float[len];
            var rng = new System.Random(42);
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float freq = Mathf.Lerp(260f, 65f, Mathf.Pow(t, 0.45f));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float body = Mathf.Sin(phase) * Mathf.Exp(-t * 14f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, noise, 0.35f);
                float snap = lp * Mathf.Exp(-t * 22f);
                data[i] = Mathf.Clamp(body * 0.7f + snap * 0.65f, -0.95f, 0.95f);
            }
            return BuildClip("SFX_Shoot", data);
        }

        static AudioClip CreateToneEnvelope(string name, float duration, float fStart, float fEnd, float gain, bool addNoise)
        {
            int len = (int)(duration * SampleRate);
            float[] data = new float[len];
            var rng = new System.Random(101);
            float phase = 0f;
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Pow(1f - t, 1.5f);
                float sample = Mathf.Sin(phase) * env;
                if (addNoise)
                {
                    lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.18f);
                    sample = sample * 0.65f + lp * env * 0.45f;
                }
                data[i] = Mathf.Clamp(sample * gain, -0.95f, 0.95f);
            }
            return BuildClip(name, data);
        }

        static AudioClip CreateDoublePing(string name, float duration, float f1, float f2)
        {
            int len = (int)(duration * SampleRate);
            float[] data = new float[len];
            float p1 = 0f, p2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                p1 += 2f * Mathf.PI * f1 / SampleRate;
                p2 += 2f * Mathf.PI * f2 / SampleRate;
                float e1 = t < 0.5f ? Mathf.Pow(1f - t * 2f, 1.4f) : 0f;
                float e2 = t >= 0.35f ? Mathf.Pow(1f - (t - 0.35f) / 0.65f, 1.4f) : 0f;
                data[i] = Mathf.Clamp((Mathf.Sin(p1) * e1 + Mathf.Sin(p2) * e2) * 0.55f, -0.95f, 0.95f);
            }
            return BuildClip(name, data);
        }

        static AudioClip CreateReloadClip()
        {
            int len = (int)(0.35f * SampleRate);
            float[] data = new float[len];
            var rng = new System.Random(77);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float sec = (float)i / SampleRate;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, n, 0.4f);
                float click1 = sec < 0.04f ? Mathf.Exp(-sec * 80f) : 0f;
                float click2 = (sec >= 0.22f && sec < 0.28f) ? Mathf.Exp(-(sec - 0.22f) * 70f) : 0f;
                float tone = Mathf.Sin(2f * Mathf.PI * 520f * sec) * click2 * 0.5f;
                data[i] = Mathf.Clamp((lp * (click1 + click2) * 0.6f) + tone, -0.95f, 0.95f);
            }
            return BuildClip("SFX_Reload", data);
        }

        static AudioClip CreateMilestoneClip()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f };
            float noteLen = 0.14f;
            int len = (int)((noteLen * 3f + 0.12f) * SampleRate);
            float[] data = new float[len];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = (int)(n * 0.10f * SampleRate);
                int dur = (int)(0.20f * SampleRate);
                float phase = 0f;
                for (int j = 0; j < dur && start + j < len; j++)
                {
                    float t = (float)j / dur;
                    phase += 2f * Mathf.PI * notes[n] / SampleRate;
                    float env = Mathf.Sin(Mathf.Min(1f, t * 8f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - t, 1.5f);
                    data[start + j] += Mathf.Sin(phase) * env * 0.35f;
                }
            }
            return BuildClip("SFX_Milestone", data);
        }

        static AudioClip CreateNoiseBurst(string name, float duration, float gain)
        {
            int len = (int)(duration * SampleRate);
            float[] data = new float[len];
            var rng = new System.Random(19);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.35f);
                data[i] = Mathf.Clamp(lp * (1f - t) * gain, -0.95f, 0.95f);
            }
            return BuildClip(name, data);
        }

        static AudioClip CreateAmbientBed()
        {
            int len = SampleRate * 4;
            float[] data = new float[len];
            var rng = new System.Random(314);
            float brown = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown * 0.992f + white * 0.04f, -0.4f, 0.4f);
                float hum = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.08f
                          + Mathf.Sin(2f * Mathf.PI * 82.4f * t) * 0.04f;
                data[i] = Mathf.Clamp(brown * 0.45f + hum, -0.5f, 0.5f);
            }
            // Seamless crossfade at loop edge
            int blend = SampleRate / 8;
            for (int i = 0; i < blend; i++)
            {
                float w = (float)i / blend;
                int tailIdx = len - blend + i;
                data[i] = Mathf.Lerp(data[tailIdx], data[i], w);
            }
            var clip = AudioClip.Create("AMB_ArenaTone", len, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
