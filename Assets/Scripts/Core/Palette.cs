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

        // Call of Duty Military-Tactical UI Palette
        public static readonly Color MilBgDark = Hex("#0B0E0C");
        public static readonly Color MilPanel = Hex("#151C17");
        public static readonly Color MilBorder = Hex("#2F3C31");
        public static readonly Color MilOlive = Hex("#6D8B55");
        public static readonly Color MilOliveBright = Hex("#95B574");
        public static readonly Color MilBrass = Hex("#D6B265");
        public static readonly Color MilSand = Hex("#ECE8DC");
        public static readonly Color MilMuted = Hex("#8B9689");
        public static readonly Color MilAlert = Hex("#D93A32");

        // Modern Warfare / Warzone Gunmetal-Slate Tactical UI Tokens
        public static readonly Color CodBgDeep = Hex("#0A0D10");
        public static readonly Color CodPanelDark = Hex("#11161B");
        public static readonly Color CodPanelHover = Hex("#1C2731");
        public static readonly Color CodPanelSelected = Hex("#162A38");
        public static readonly Color CodBorderSubtle = Hex("#323D47");
        public static readonly Color CodBorderLight = Hex("#CBD5DC");
        public static readonly Color CodAccent = Hex("#4EA8DE");
        public static readonly Color CodAccentBright = Hex("#7CC4ED");
        public static readonly Color CodGold = Hex("#D8B25C");
        public static readonly Color CodTextPrimary = Hex("#F1F3F0");
        public static readonly Color CodTextSecondary = Hex("#9BA7AF");
        public static readonly Color CodTextDim = Hex("#69757D");
        public static readonly Color CodHealth = Hex("#EAECE8");
        public static readonly Color CodWarn = Hex("#E5A93B");
        public static readonly Color CodAlert = Hex("#E03E36");
        public static readonly Color CodSuccess = Hex("#5EC068");

        public static Color WithAlpha(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
