using UnityEngine;

namespace Revoker
{
    /// <summary>
    /// Single source of truth for the Revoker FPS art bible palette.
    /// Style: Crisp tactical geometric arena with warm sun key, cool slate shadows,
    /// cyan-teal player gear, and high-contrast crimson/signal-orange targets.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Floor = Hex("#262B34");
        public static readonly Color FloorTrim = Hex("#343B47");
        public static readonly Color Wall = Hex("#464F5E");
        public static readonly Color Cover = Hex("#5C677A");

        public static readonly Color WeaponBody = Hex("#252B36");
        public static readonly Color WeaponBarrel = Hex("#3A4352");
        public static readonly Color WeaponAccent = Hex("#2EC4B6");

        public static readonly Color EnemyBody = Hex("#C83E4D");
        public static readonly Color EnemyDark = Hex("#232730");
        public static readonly Color EnemyCore = Hex("#FF6B2B");

        public static readonly Color PickupHealth = Hex("#3DDC97");
        public static readonly Color PickupAmmo = Hex("#F4C95D");

        public static readonly Color Shadow = Hex("#151921");
        public static readonly Color SkyTop = Hex("#24344D");
        public static readonly Color SkyHorizon = Hex("#586D88");

        public static readonly Color KeyLight = Hex("#FFF0D6");
        public static readonly Color AmbientSky = Hex("#627D9E");
        public static readonly Color AmbientEquator = Hex("#3A4659");
        public static readonly Color AmbientGround = Hex("#242124");

        public static readonly Color TextLight = Hex("#F2F4F8");
        public static readonly Color TextMuted = Hex("#A5B1C2");
        public static readonly Color HitConfirm = Hex("#F4C95D");
        public static readonly Color DamageFlash = Hex("#E63946");

        public static Color WithAlpha(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
