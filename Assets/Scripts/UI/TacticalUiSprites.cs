using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Procedural high-resolution anti-aliased & 9-sliced tactical UI sprites
    /// (directional scrims, chamfered frames, corner brackets, keycap pills, and HUD icons).
    /// </summary>
    public static class TacticalUiSprites
    {
        static Sprite _solid;
        static Sprite _scrimLeftToRight;
        static Sprite _scrimRightToLeft;
        static Sprite _scrimCenterFade;
        static Sprite _scrimTopDown;
        static Sprite _scrimBottomUp;
        static Sprite _bevelFrame;
        static Sprite _bracketFrame;
        static Sprite _keycapPill;
        static Sprite _tacticalHatch;
        static Sprite _stanceStand;
        static Sprite _stanceCrouch;
        static Sprite _stanceProne;
        static Sprite _bulletStack;
        static Sprite _hexXp;
        static Sprite _chevronRight;
        static Sprite _targetDiamond;
        static Sprite _syringeIcon;

        public static Sprite Solid => _solid != null ? _solid : (_solid = CreateSolid());
        public static Sprite ScrimLeftToRight => _scrimLeftToRight != null ? _scrimLeftToRight : (_scrimLeftToRight = CreateHorizontalGradient(128, true, false));
        public static Sprite ScrimRightToLeft => _scrimRightToLeft != null ? _scrimRightToLeft : (_scrimRightToLeft = CreateHorizontalGradient(128, false, false));
        public static Sprite ScrimCenterFade => _scrimCenterFade != null ? _scrimCenterFade : (_scrimCenterFade = CreateHorizontalGradient(128, false, true));
        public static Sprite ScrimTopDown => _scrimTopDown != null ? _scrimTopDown : (_scrimTopDown = CreateVerticalGradient(64, true));
        public static Sprite ScrimBottomUp => _scrimBottomUp != null ? _scrimBottomUp : (_scrimBottomUp = CreateVerticalGradient(64, false));
        public static Sprite BevelFrame => _bevelFrame != null ? _bevelFrame : (_bevelFrame = CreateBevelFrame(64));
        public static Sprite BracketFrame => _bracketFrame != null ? _bracketFrame : (_bracketFrame = CreateBracketFrame(64));
        public static Sprite KeycapPill => _keycapPill != null ? _keycapPill : (_keycapPill = CreateKeycapPill(32));
        public static Sprite TacticalHatch => _tacticalHatch != null ? _tacticalHatch : (_tacticalHatch = CreateTacticalHatch(32));
        public static Sprite StanceStandIcon => _stanceStand != null ? _stanceStand : (_stanceStand = CreateStanceIcon(0));
        public static Sprite StanceCrouchIcon => _stanceCrouch != null ? _stanceCrouch : (_stanceCrouch = CreateStanceIcon(1));
        public static Sprite StanceProneIcon => _stanceProne != null ? _stanceProne : (_stanceProne = CreateStanceIcon(2));
        public static Sprite BulletStackIcon => _bulletStack != null ? _bulletStack : (_bulletStack = CreateBulletStackIcon());
        public static Sprite HexXpIcon => _hexXp != null ? _hexXp : (_hexXp = CreateHexIcon());
        public static Sprite ChevronRightIcon => _chevronRight != null ? _chevronRight : (_chevronRight = CreateChevronIcon());
        public static Sprite TargetDiamondIcon => _targetDiamond != null ? _targetDiamond : (_targetDiamond = CreateDiamondIcon());
        public static Sprite SyringeIcon => _syringeIcon != null ? _syringeIcon : (_syringeIcon = CreateSyringeIcon());

        static Sprite CreateSolid()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        static Sprite CreateHorizontalGradient(int width, bool leftOpaque, bool centerFade)
        {
            var tex = new Texture2D(width, 4, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[width * 4];

            for (int x = 0; x < width; x++)
            {
                float u = x / (float)(width - 1);
                float a;
                if (centerFade)
                {
                    float d = Mathf.Abs(u * 2f - 1f);
                    a = 1f - Mathf.SmoothStep(0.32f, 1f, d);
                }
                else if (leftOpaque)
                {
                    a = 1f - Mathf.SmoothStep(0.45f, 1f, u);
                }
                else
                {
                    a = Mathf.SmoothStep(0f, 0.55f, u);
                }
                byte ab = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                var c = new Color32(255, 255, 255, ab);
                for (int y = 0; y < 4; y++)
                    pixels[y * width + x] = c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, width, 4), new Vector2(0.5f, 0.5f));
        }

        static Sprite CreateVerticalGradient(int height, bool topOpaque)
        {
            var tex = new Texture2D(4, height, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[4 * height];

            for (int y = 0; y < height; y++)
            {
                float v = y / (float)(height - 1);
                float a = topOpaque ? Mathf.SmoothStep(0f, 0.85f, v) : (1f - Mathf.SmoothStep(0.15f, 1f, v));
                byte ab = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                var c = new Color32(255, 255, 255, ab);
                for (int x = 0; x < 4; x++)
                    pixels[y * 4 + x] = c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, 4, height), new Vector2(0.5f, 0.5f));
        }

        static Sprite CreateBevelFrame(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            int cham = 5;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dxR = (size - 1) - x;
                    int dyT = (size - 1) - y;
                    bool cutTR = (dxR + dyT) < cham;
                    bool cutBL = (x + y) < cham;
                    if (cutTR || cutBL)
                    {
                        pixels[y * size + x] = new Color32(255, 255, 255, 0);
                        continue;
                    }

                    bool onEdge = x == 0 || y == 0 || dxR == 0 || dyT == 0
                        || (dxR + dyT) == cham || (x + y) == cham;
                    pixels[y * size + x] = onEdge
                        ? new Color32(255, 255, 255, 235)
                        : new Color32(255, 255, 255, 0);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10, 10, 10, 10));
        }

        static Sprite CreateBracketFrame(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            int arm = 12;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Min(x, (size - 1) - x);
                    int dy = Mathf.Min(y, (size - 1) - y);
                    byte a = 0;
                    if ((dx < 2 && dy < arm) || (dy < 2 && dx < arm))
                        a = 255;
                    else if (dx == 0 || dy == 0)
                        a = 65;
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(14, 14, 14, 14));
        }

        static Sprite CreateKeycapPill(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = Mathf.Min(x, (size - 1) - x);
                    int dy = Mathf.Min(y, (size - 1) - y);
                    bool corner = dx == 0 && dy == 0;
                    if (corner)
                    {
                        pixels[y * size + x] = new Color32(255, 255, 255, 0);
                        continue;
                    }
                    // Subtle bottom lip shadow baked into luminance
                    byte lum = y < 2 ? (byte)195 : (byte)255;
                    pixels[y * size + x] = new Color32(lum, lum, lum, 255);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(6, 6, 6, 6));
        }

        static Sprite CreateTacticalHatch(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int diag = (x + y) % 8;
                    byte a = diag == 0 ? (byte)255 : (byte)0;
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        static float SdCapsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude - r;
        }

        static Sprite RasterizeSdf(int size, System.Func<Vector2, float> sdf)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            float inv = 2f / (size - 1);
            float aa = 2.4f / size;

            for (int y = 0; y < size; y++)
            {
                float ny = y * inv - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * inv - 1f;
                    float d = sdf(new Vector2(nx, ny));
                    float a = Mathf.Clamp01(0.5f - d / aa);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        static Sprite CreateStanceIcon(int mode)
        {
            // 0 = Stand, 1 = Crouch, 2 = Prone
            return RasterizeSdf(48, p =>
            {
                if (mode == 0)
                {
                    float head = (p - new Vector2(0f, 0.66f)).magnitude - 0.16f;
                    float torso = SdCapsule(p, new Vector2(0f, 0.42f), new Vector2(0f, -0.05f), 0.15f);
                    float legL = SdCapsule(p, new Vector2(-0.08f, -0.08f), new Vector2(-0.15f, -0.78f), 0.085f);
                    float legR = SdCapsule(p, new Vector2(0.08f, -0.08f), new Vector2(0.15f, -0.78f), 0.085f);
                    float rifle = SdCapsule(p, new Vector2(-0.05f, 0.24f), new Vector2(0.56f, 0.28f), 0.055f);
                    return Mathf.Min(head, Mathf.Min(torso, Mathf.Min(legL, Mathf.Min(legR, rifle))));
                }
                if (mode == 1)
                {
                    float head = (p - new Vector2(0.06f, 0.36f)).magnitude - 0.16f;
                    float torso = SdCapsule(p, new Vector2(0.02f, 0.12f), new Vector2(-0.14f, -0.26f), 0.15f);
                    float thigh = SdCapsule(p, new Vector2(-0.14f, -0.28f), new Vector2(0.24f, -0.34f), 0.095f);
                    float shin = SdCapsule(p, new Vector2(0.24f, -0.34f), new Vector2(0.22f, -0.76f), 0.085f);
                    float kneeB = SdCapsule(p, new Vector2(-0.14f, -0.30f), new Vector2(-0.28f, -0.76f), 0.085f);
                    float rifle = SdCapsule(p, new Vector2(0.0f, 0.02f), new Vector2(0.60f, 0.06f), 0.055f);
                    return Mathf.Min(head, Mathf.Min(torso, Mathf.Min(thigh, Mathf.Min(shin, Mathf.Min(kneeB, rifle)))));
                }
                // Prone
                {
                    float head = (p - new Vector2(0.42f, -0.22f)).magnitude - 0.15f;
                    float body = SdCapsule(p, new Vector2(0.26f, -0.36f), new Vector2(-0.36f, -0.52f), 0.14f);
                    float legs = SdCapsule(p, new Vector2(-0.36f, -0.52f), new Vector2(-0.82f, -0.60f), 0.09f);
                    float rifle = SdCapsule(p, new Vector2(0.28f, -0.30f), new Vector2(0.84f, -0.28f), 0.055f);
                    return Mathf.Min(head, Mathf.Min(body, Mathf.Min(legs, rifle)));
                }
            });
        }

        static Sprite CreateBulletStackIcon()
        {
            return RasterizeSdf(48, p =>
            {
                float d = 10f;
                for (int i = -1; i <= 1; i++)
                {
                    float x = i * 0.44f;
                    float body = SdCapsule(p, new Vector2(x, -0.55f), new Vector2(x, 0.16f), 0.13f);
                    float tip = SdCapsule(p, new Vector2(x, 0.22f), new Vector2(x, 0.56f), 0.075f);
                    d = Mathf.Min(d, Mathf.Min(body, tip));
                }
                return d;
            });
        }

        static Sprite CreateHexIcon()
        {
            return RasterizeSdf(48, p =>
            {
                Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
                float hex = Mathf.Max(q.x * 0.866025f + q.y * 0.5f, q.y) - 0.78f;
                return Mathf.Abs(hex) - 0.09f;
            });
        }

        static Sprite CreateChevronIcon()
        {
            return RasterizeSdf(48, p =>
            {
                float a = SdCapsule(p, new Vector2(-0.22f, 0.55f), new Vector2(0.32f, 0f), 0.11f);
                float b = SdCapsule(p, new Vector2(0.32f, 0f), new Vector2(-0.22f, -0.55f), 0.11f);
                return Mathf.Min(a, b);
            });
        }

        static Sprite CreateDiamondIcon()
        {
            return RasterizeSdf(32, p => (Mathf.Abs(p.x) + Mathf.Abs(p.y)) - 0.72f);
        }

        static Sprite CreateSyringeIcon()
        {
            return RasterizeSdf(48, p =>
            {
                // Rotate 45 deg so syringe sits cleanly along diagonal
                Vector2 q = new Vector2((p.x + p.y) * 0.7071f, (-p.x + p.y) * 0.7071f);
                float barrel = SdCapsule(q, new Vector2(-0.32f, 0f), new Vector2(0.28f, 0f), 0.16f);
                float needle = SdCapsule(q, new Vector2(0.28f, 0f), new Vector2(0.84f, 0f), 0.042f);
                float plungerStem = SdCapsule(q, new Vector2(-0.74f, 0f), new Vector2(-0.32f, 0f), 0.065f);
                float plungerCap = SdCapsule(q, new Vector2(-0.74f, -0.22f), new Vector2(-0.74f, 0.22f), 0.055f);
                float flange = SdCapsule(q, new Vector2(-0.34f, -0.28f), new Vector2(-0.34f, 0.28f), 0.055f);
                return Mathf.Min(barrel, Mathf.Min(needle, Mathf.Min(plungerStem, Mathf.Min(plungerCap, flange))));
            });
        }
    }
}
