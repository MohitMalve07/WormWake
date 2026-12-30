using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// The 32 locked colors of the Mirage palette (Art Bible pp. 2-3).
    /// </summary>
    public enum MirageColor
    {
        I0 = 0,  // Night Ink
        I1 = 1,  // Deep Plum
        S0 = 2,  // Buried Clay
        S1 = 3,  // Red Earth
        S2 = 4,  // Burnt Dune
        S3 = 5,  // Dune Orange
        S4 = 6,  // Warm Sand
        S5 = 7,  // Sun Cream
        K0 = 8,  // High Blue
        K1 = 9,  // Dusk Teal
        K2 = 10, // Haze Teal
        K3 = 11, // Horizon Mist
        F0 = 12, // Mesa Shade
        F1 = 13, // Mesa Rose
        F2 = 14, // Mesa Blush
        W0 = 15, // Well Shadow
        W1 = 16, // Well Blue
        W2 = 17, // Dew Cyan
        W3 = 18, // Dew Glint
        D0 = 19, // Thorn Shadow
        D1 = 20, // Thorn Red
        D2 = 21, // Hot Magenta
        D3 = 22, // Hot Tip
        V0 = 23, // Worm Night
        V1 = 24, // Worm Violet
        V2 = 25, // Worm Lilac
        G0 = 26, // Cactus Shade
        G1 = 27, // Cactus Green
        G2 = 28, // Oasis Lime
        N0 = 29, // Dust Gray
        N1 = 30, // Linen
        N2 = 31  // Bone White
    }

    /// <summary>
    /// Single source of truth for the locked Mirage 32 palette (Art Bible pp. 2-3).
    /// </summary>
    public static class MiragePalette
    {
        public const int Count = 32;

        private readonly struct PaletteEntry
        {
            public readonly string Code;
            public readonly string Name;
            public readonly string Hex;
            public readonly Color32 Color32;

            public PaletteEntry(string code, string name, string hex, byte r, byte g, byte b)
            {
                Code = code;
                Name = name;
                Hex = hex;
                Color32 = new Color32(r, g, b, 255);
            }
        }

        private static readonly PaletteEntry[] Entries =
        {
            new PaletteEntry("I0", "Night Ink",    "#1A1026", 0x1A, 0x10, 0x26),
            new PaletteEntry("I1", "Deep Plum",    "#3B2242", 0x3B, 0x22, 0x42),
            new PaletteEntry("S0", "Buried Clay",  "#5E2B36", 0x5E, 0x2B, 0x36),
            new PaletteEntry("S1", "Red Earth",    "#96463A", 0x96, 0x46, 0x3A),
            new PaletteEntry("S2", "Burnt Dune",   "#CC6E3C", 0xCC, 0x6E, 0x3C),
            new PaletteEntry("S3", "Dune Orange",  "#EC9C4E", 0xEC, 0x9C, 0x4E),
            new PaletteEntry("S4", "Warm Sand",    "#F9C77A", 0xF9, 0xC7, 0x7A),
            new PaletteEntry("S5", "Sun Cream",    "#FFE9B8", 0xFF, 0xE9, 0xB8),
            new PaletteEntry("K0", "High Blue",    "#23406B", 0x23, 0x40, 0x6B),
            new PaletteEntry("K1", "Dusk Teal",    "#3C6E8C", 0x3C, 0x6E, 0x8C),
            new PaletteEntry("K2", "Haze Teal",    "#78A8A8", 0x78, 0xA8, 0xA8),
            new PaletteEntry("K3", "Horizon Mist", "#BCD3BC", 0xBC, 0xD3, 0xBC),
            new PaletteEntry("F0", "Mesa Shade",   "#74466A", 0x74, 0x46, 0x6A),
            new PaletteEntry("F1", "Mesa Rose",    "#AE6C7A", 0xAE, 0x6C, 0x7A),
            new PaletteEntry("F2", "Mesa Blush",   "#DDA290", 0xDD, 0xA2, 0x90),
            new PaletteEntry("W0", "Well Shadow",  "#0B4A66", 0x0B, 0x4A, 0x66),
            new PaletteEntry("W1", "Well Blue",    "#128FB0", 0x12, 0x8F, 0xB0),
            new PaletteEntry("W2", "Dew Cyan",     "#43E6EA", 0x43, 0xE6, 0xEA),
            new PaletteEntry("W3", "Dew Glint",    "#D6FFF6", 0xD6, 0xFF, 0xF6),
            new PaletteEntry("D0", "Thorn Shadow", "#5C0C44", 0x5C, 0x0C, 0x44),
            new PaletteEntry("D1", "Thorn Red",    "#B0125C", 0xB0, 0x12, 0x5C),
            new PaletteEntry("D2", "Hot Magenta",  "#FF2F7C", 0xFF, 0x2F, 0x7C),
            new PaletteEntry("D3", "Hot Tip",      "#FFB4CF", 0xFF, 0xB4, 0xCF),
            new PaletteEntry("V0", "Worm Night",   "#35205E", 0x35, 0x20, 0x5E),
            new PaletteEntry("V1", "Worm Violet",  "#643CA0", 0x64, 0x3C, 0xA0),
            new PaletteEntry("V2", "Worm Lilac",   "#A06CDA", 0xA0, 0x6C, 0xDA),
            new PaletteEntry("G0", "Cactus Shade", "#25503F", 0x25, 0x50, 0x3F),
            new PaletteEntry("G1", "Cactus Green", "#559447", 0x55, 0x94, 0x47),
            new PaletteEntry("G2", "Oasis Lime",   "#B2D05C", 0xB2, 0xD0, 0x5C),
            new PaletteEntry("N0", "Dust Gray",    "#8A7684", 0x8A, 0x76, 0x84),
            new PaletteEntry("N1", "Linen",        "#D0BFB4", 0xD0, 0xBF, 0xB4),
            new PaletteEntry("N2", "Bone White",   "#FFFAEE", 0xFF, 0xFA, 0xEE)
        };

        public static Color Get(MirageColor color) => Entries[(int)color].Color32;

        public static Color32 GetColor32(MirageColor color) => Entries[(int)color].Color32;

        public static string GetHex(MirageColor color) => Entries[(int)color].Hex;

        public static string GetName(MirageColor color) => Entries[(int)color].Name;

        public static string GetCode(MirageColor color) => Entries[(int)color].Code;

        public static Color NightInk => Get(MirageColor.I0);
        public static Color DeepPlum => Get(MirageColor.I1);
        public static Color BuriedClay => Get(MirageColor.S0);
        public static Color RedEarth => Get(MirageColor.S1);
        public static Color BurntDune => Get(MirageColor.S2);
        public static Color DuneOrange => Get(MirageColor.S3);
        public static Color WarmSand => Get(MirageColor.S4);
        public static Color SunCream => Get(MirageColor.S5);
        public static Color HighBlue => Get(MirageColor.K0);
        public static Color DuskTeal => Get(MirageColor.K1);
        public static Color HazeTeal => Get(MirageColor.K2);
        public static Color HorizonMist => Get(MirageColor.K3);
        public static Color MesaShade => Get(MirageColor.F0);
        public static Color MesaRose => Get(MirageColor.F1);
        public static Color MesaBlush => Get(MirageColor.F2);
        public static Color WellShadow => Get(MirageColor.W0);
        public static Color WellBlue => Get(MirageColor.W1);
        public static Color DewCyan => Get(MirageColor.W2);
        public static Color DewGlint => Get(MirageColor.W3);
        public static Color ThornShadow => Get(MirageColor.D0);
        public static Color ThornRed => Get(MirageColor.D1);
        public static Color HotMagenta => Get(MirageColor.D2);
        public static Color HotTip => Get(MirageColor.D3);
        public static Color WormNight => Get(MirageColor.V0);
        public static Color WormViolet => Get(MirageColor.V1);
        public static Color WormLilac => Get(MirageColor.V2);
        public static Color CactusShade => Get(MirageColor.G0);
        public static Color CactusGreen => Get(MirageColor.G1);
        public static Color OasisLime => Get(MirageColor.G2);
        public static Color DustGray => Get(MirageColor.N0);
        public static Color Linen => Get(MirageColor.N1);
        public static Color BoneWhite => Get(MirageColor.N2);
    }
}
