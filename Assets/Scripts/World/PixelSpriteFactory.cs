using UnityEngine;

namespace WormWake
{
    /// <summary>
    /// Procedural Mirage 32 gray-box sprite factory for Phase 1 prototyping.
    /// Every sprite is Point-filtered, 16 PPU, strictly Mirage 32 palette, with 1 px Night Ink
    /// outlines on touchable subjects and zero outlines on sky backgrounds.
    /// Replaced in Phase 3/4 by Pixel-Core exported assets.
    /// </summary>
    public static class PixelSpriteFactory
    {
        private static Sprite[] _taviTiltSprites;
        private static Sprite _scuttleSprite;
        private static Sprite _pricklerSprite;
        private static Sprite _mabelHeadSprite;
        private static Sprite _mabelRingSprite;
        private static Sprite _skySprite;
        private static Sprite _dewSprite;
        private static Sprite _relicSprite;
        private static Sprite _oasisSprite;
        private static Sprite _goldenFlareSprite;
        private static Sprite _bestRunFlagSprite;
        private static Sprite _bestRunFlagPassedSprite;
        private static Sprite _townFountainSprite;
        private static readonly Sprite[] _landingMarkers = new Sprite[3];
        private static readonly Sprite[] _hands = new Sprite[2];
        private static Sprite _townBannerSprite;

        public static Sprite[] GetTaviTiltSprites()
        {
            if (_taviTiltSprites != null && _taviTiltSprites.Length == 5 && _taviTiltSprites[0] != null)
                return _taviTiltSprites;

            // Five discrete board tilt steps (steep up -> flat -> steep down), upright Tavi.
            int[] boardSlopes = { -6, -3, 0, 3, 6 };
            _taviTiltSprites = new Sprite[5];
            for (int i = 0; i < 5; i++)
            {
                _taviTiltSprites[i] = BuildTaviTiltSprite(boardSlopes[i], $"GB_Tavi_Tilt_{i}");
            }
            return _taviTiltSprites;
        }

        public static Sprite GetScuttleSprite()
        {
            if (_scuttleSprite != null) return _scuttleSprite;
            const int w = 23, h = 17;
            var grid = NewGrid(w, h);
            Color32 violet = MiragePalette.GetColor32(MirageColor.V1);
            Color32 lilac = MiragePalette.GetColor32(MirageColor.V2);
            Color32 night = MiragePalette.GetColor32(MirageColor.V0);

            for (int y = 2; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    float dx = (x - 11f) / 9.5f;
                    float dy = (y - 3f) / 11f;
                    if (dx * dx + dy * dy <= 1f && y >= 3)
                    {
                        Color32 c = violet;
                        if (x < 10 && y > 8) c = lilac;
                        else if (y < 5 || x > 16) c = night;
                        grid[y * w + x] = c;
                    }
                }
            }

            // Two little eyes on upper-right side looking ahead.
            SetPx(grid, w, h, 14, 7, MiragePalette.GetColor32(MirageColor.N2));
            SetPx(grid, w, h, 15, 7, MiragePalette.GetColor32(MirageColor.I0));
            SetPx(grid, w, h, 17, 7, MiragePalette.GetColor32(MirageColor.N2));
            SetPx(grid, w, h, 18, 7, MiragePalette.GetColor32(MirageColor.I0));

            ApplyOutline(grid, w, h, MiragePalette.GetColor32(MirageColor.I0));
            _scuttleSprite = ToSprite(grid, w, h, new Vector2(0.5f, 0.12f), "GB_Scuttle");
            return _scuttleSprite;
        }

        public static Sprite GetPricklerSprite()
        {
            if (_pricklerSprite != null) return _pricklerSprite;
            const int w = 32, h = 29;
            var grid = NewGrid(w, h);
            Color32 green = MiragePalette.GetColor32(MirageColor.G1);
            Color32 shade = MiragePalette.GetColor32(MirageColor.G0);
            Color32 lime = MiragePalette.GetColor32(MirageColor.G2);
            Color32 magenta = MiragePalette.GetColor32(MirageColor.D2);
            Color32 tip = MiragePalette.GetColor32(MirageColor.D3);

            // Round cactus body.
            for (int y = 2; y < 22; y++)
            {
                for (int x = 6; x < 26; x++)
                {
                    float dx = (x - 16f) / 8.5f;
                    float dy = (y - 11f) / 9f;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        Color32 c = green;
                        if (x < 12 && y > 13) c = lime;
                        else if (x > 19 || y < 6) c = shade;
                        grid[y * w + x] = c;
                    }
                }
            }

            // Sharp magenta spikes on top and sides (unmistakable danger shape).
            DrawSpike(grid, w, h, 11, 19, -1, 1, 6, magenta, tip);
            DrawSpike(grid, w, h, 16, 20, 0, 1, 7, magenta, tip);
            DrawSpike(grid, w, h, 21, 19, 1, 1, 6, magenta, tip);
            DrawSpike(grid, w, h, 7, 13, -1, 0, 5, magenta, tip);
            DrawSpike(grid, w, h, 24, 13, 1, 0, 5, magenta, tip);

            // Square eyes.
            FillRect(grid, w, h, 12, 12, 3, 3, MiragePalette.GetColor32(MirageColor.N2));
            FillRect(grid, w, h, 18, 12, 3, 3, MiragePalette.GetColor32(MirageColor.N2));
            SetPx(grid, w, h, 13, 13, MiragePalette.GetColor32(MirageColor.I0));
            SetPx(grid, w, h, 19, 13, MiragePalette.GetColor32(MirageColor.I0));

            ApplyOutline(grid, w, h, MiragePalette.GetColor32(MirageColor.I0));
            _pricklerSprite = ToSprite(grid, w, h, new Vector2(0.5f, 0.08f), "GB_Prickler");
            return _pricklerSprite;
        }

        public static Sprite GetMabelHeadSprite()
        {
            if (_mabelHeadSprite != null) return _mabelHeadSprite;
            const int w = 48, h = 48;
            var grid = NewGrid(w, h);
            Color32 violet = MiragePalette.GetColor32(MirageColor.V1);
            Color32 lilac = MiragePalette.GetColor32(MirageColor.V2);
            Color32 night = MiragePalette.GetColor32(MirageColor.V0);
            Color32 mouth = MiragePalette.GetColor32(MirageColor.D0);
            Color32 gum = MiragePalette.GetColor32(MirageColor.D1);
            Color32 white = MiragePalette.GetColor32(MirageColor.N2);
            Color32 ink = MiragePalette.GetColor32(MirageColor.I0);
            Color32 thorn = MiragePalette.GetColor32(MirageColor.D2);

            for (int y = 2; y < h - 2; y++)
            {
                for (int x = 2; x < w - 2; x++)
                {
                    float dx = (x - 24f) / 20f;
                    float dy = (y - 23f) / 19f;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        Color32 c = violet;
                        if (x < 20 && y > 26) c = lilac;
                        else if (y < 14 || x > 36) c = night;
                        grid[y * w + x] = c;
                    }
                }
            }

            // Three magenta thorns behind her head (early foreshadowing).
            DrawSpike(grid, w, h, 10, 39, -1, 1, 6, thorn, MiragePalette.GetColor32(MirageColor.D3));
            DrawSpike(grid, w, h, 15, 41, 0, 1, 6, thorn, MiragePalette.GetColor32(MirageColor.D3));
            DrawSpike(grid, w, h, 20, 41, 0, 1, 5, thorn, MiragePalette.GetColor32(MirageColor.D3));

            // Round mouth facing right with chunky teeth.
            for (int y = 10; y <= 30; y++)
            {
                for (int x = 22; x <= 42; x++)
                {
                    float dx = (x - 32f) / 9f;
                    float dy = (y - 20f) / 9.5f;
                    float d2 = dx * dx + dy * dy;
                    if (d2 <= 0.72f) grid[y * w + x] = mouth;
                    else if (d2 <= 1f) grid[y * w + x] = gum;
                }
            }

            for (int i = 0; i < 6; i++)
            {
                float ang = (i / 6f) * Mathf.PI * 2f;
                int tx = Mathf.RoundToInt(32f + Mathf.Cos(ang) * 7.2f);
                int ty = Mathf.RoundToInt(20f + Mathf.Sin(ang) * 7.2f);
                FillRect(grid, w, h, tx - 1, ty - 1, 3, 3, white);
            }

            // Two funny heavy-lidded eyes on top looking forward.
            FillRect(grid, w, h, 16, 31, 6, 6, white);
            FillRect(grid, w, h, 25, 31, 6, 6, white);
            FillRect(grid, w, h, 16, 35, 6, 2, violet);
            FillRect(grid, w, h, 25, 35, 6, 2, violet);
            FillRect(grid, w, h, 19, 32, 2, 2, ink);
            FillRect(grid, w, h, 28, 32, 2, 2, ink);

            ApplyOutline(grid, w, h, ink);
            _mabelHeadSprite = ToSprite(grid, w, h, new Vector2(0.85f, 0.35f), "GB_Mabel_Head");
            return _mabelHeadSprite;
        }

        public static Sprite GetMabelRingSprite()
        {
            if (_mabelRingSprite != null) return _mabelRingSprite;
            const int w = 24, h = 24;
            var grid = NewGrid(w, h);
            Color32 violet = MiragePalette.GetColor32(MirageColor.V1);
            Color32 lilac = MiragePalette.GetColor32(MirageColor.V2);
            Color32 night = MiragePalette.GetColor32(MirageColor.V0);

            for (int y = 2; y < h - 2; y++)
            {
                for (int x = 2; x < w - 2; x++)
                {
                    float dx = (x - 12f) / 9.5f;
                    float dy = (y - 12f) / 9.5f;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        Color32 c = violet;
                        if (y > 15) c = lilac;
                        else if (y < 8 || x % 6 == 0) c = night;
                        grid[y * w + x] = c;
                    }
                }
            }

            ApplyOutline(grid, w, h, MiragePalette.GetColor32(MirageColor.I0));
            _mabelRingSprite = ToSprite(grid, w, h, new Vector2(0.5f, 0.5f), "GB_Mabel_Ring");
            return _mabelRingSprite;
        }

        public static Sprite GetSkyBackdropSprite()
        {
            if (_skySprite != null) return _skySprite;
            const int w = 216, h = 384;
            var grid = NewGrid(w, h);

            Color32 k0 = MiragePalette.GetColor32(MirageColor.K0);
            Color32 k1 = MiragePalette.GetColor32(MirageColor.K1);
            Color32 k2 = MiragePalette.GetColor32(MirageColor.K2);
            Color32 k3 = MiragePalette.GetColor32(MirageColor.K3);
            Color32 s5 = MiragePalette.GetColor32(MirageColor.S5);

            // Flat sky bands with broken 3 px brush-stroke transition bars (no outlines, no gradients).
            for (int y = 0; y < h; y++)
            {
                Color32 band = y < 130 ? k3 : y < 210 ? k2 : y < 295 ? k1 : k0;
                for (int x = 0; x < w; x++)
                {
                    grid[y * w + x] = band;
                }
            }

            DrawBrokenBar(grid, w, 130, 3, 28, k2);
            DrawBrokenBar(grid, w, 210, 3, 34, k1);
            DrawBrokenBar(grid, w, 295, 3, 26, k0);

            // Simple sun disc in upper-right sky (lighting still obeys upper-left Art Bible rule).
            const int sunX = 162, sunY = 236, sunR = 20;
            for (int y = sunY - sunR; y <= sunY + sunR; y++)
            {
                for (int x = sunX - sunR; x <= sunX + sunR; x++)
                {
                    if ((x - sunX) * (x - sunX) + (y - sunY) * (y - sunY) <= sunR * sunR)
                    {
                        SetPx(grid, w, h, x, y, s5);
                    }
                }
            }

            _skySprite = ToSprite(grid, w, h, new Vector2(0.5f, 0.5f), "GB_Sky_GoldsandSea");
            return _skySprite;
        }

        public static Sprite GetDewSprite()
        {
            if (_dewSprite != null) return _dewSprite;
            const int w = 7, h = 9;
            var grid = NewGrid(w, h);
            Color32 cyan = MiragePalette.GetColor32(MirageColor.W2);
            Color32 blue = MiragePalette.GetColor32(MirageColor.W1);
            Color32 glint = MiragePalette.GetColor32(MirageColor.W3);
            Color32 ink = MiragePalette.GetColor32(MirageColor.I0);

            SetPx(grid, w, h, 3, 7, cyan);
            FillRect(grid, w, h, 2, 5, 3, 2, cyan);
            FillRect(grid, w, h, 1, 2, 5, 3, cyan);
            FillRect(grid, w, h, 2, 1, 3, 1, blue);
            SetPx(grid, w, h, 5, 2, blue);
            SetPx(grid, w, h, 5, 3, blue);
            SetPx(grid, w, h, 2, 4, glint);
            SetPx(grid, w, h, 3, 5, glint);

            ApplyOutline(grid, w, h, ink);
            _dewSprite = ToSprite(grid, w, h, new Vector2(0.5f, 0.5f), "GB_Dew");
            return _dewSprite;
        }

        public static Sprite GetRelicSprite()
        {
            if (_relicSprite != null) return _relicSprite;
            const int w = 14, h = 14;
            var grid = NewGrid(w, h);
            Color32 white = MiragePalette.GetColor32(MirageColor.N2);
            Color32 linen = MiragePalette.GetColor32(MirageColor.N1);
            Color32 cyan = MiragePalette.GetColor32(MirageColor.W2);
            Color32 gray = MiragePalette.GetColor32(MirageColor.N0);
            Color32 ink = MiragePalette.GetColor32(MirageColor.I0);

            // Round pocket-clock relic silhouette readable in solid black.
            for (int y = 2; y <= 10; y++)
            {
                for (int x = 3; x <= 10; x++)
                {
                    float dx = (x - 6.5f) / 3.8f;
                    float dy = (y - 6f) / 4f;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        grid[y * w + x] = y > 6 && x < 7 ? white : linen;
                    }
                }
            }
            FillRect(grid, w, h, 5, 11, 4, 1, gray);
            FillRect(grid, w, h, 6, 12, 2, 1, white);
            SetPx(grid, w, h, 6, 6, ink);
            SetPx(grid, w, h, 6, 7, ink);
            SetPx(grid, w, h, 7, 6, ink);
            SetPx(grid, w, h, 4, 8, cyan);

            ApplyOutline(grid, w, h, ink);
            _relicSprite = ToSprite(grid, w, h, new Vector2(0.5f, 0.15f), "GB_Relic");
            return _relicSprite;
        }

        public static Sprite GetOasisSprite()
        {
            if (_oasisSprite != null) return _oasisSprite;
            const int w = 64, h = 40;
            var grid = NewGrid(w, h);
            Color32 trunk = MiragePalette.GetColor32(MirageColor.S1);
            Color32 trunkShade = MiragePalette.GetColor32(MirageColor.S0);
            Color32 leaf = MiragePalette.GetColor32(MirageColor.G1);
            Color32 leafLite = MiragePalette.GetColor32(MirageColor.G2);
            Color32 water = MiragePalette.GetColor32(MirageColor.W2);
            Color32 waterShade = MiragePalette.GetColor32(MirageColor.W1);
            Color32 glint = MiragePalette.GetColor32(MirageColor.W3);

            // Background oasis pool (no outline per Art Bible rule 5).
            for (int y = 0; y <= 6; y++)
            {
                for (int x = 10; x <= 54; x++)
                {
                    float dx = (x - 32f) / 21f;
                    float dy = (y - 3f) / 3.2f;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        grid[y * w + x] = y >= 4 ? water : waterShade;
                    }
                }
            }
            FillRect(grid, w, h, 20, 4, 8, 1, glint);
            FillRect(grid, w, h, 36, 3, 5, 1, glint);

            // Palm trunk curving gently up-left.
            for (int y = 5; y < 29; y++)
            {
                int px = 19 - ((y - 5) / 8);
                FillRect(grid, w, h, px, y, 2, 1, trunk);
                SetPx(grid, w, h, px + 2, y, trunkShade);
            }

            // Palm fronds.
            FillRect(grid, w, h, 6, 28, 12, 3, leaf);
            FillRect(grid, w, h, 10, 31, 9, 2, leafLite);
            FillRect(grid, w, h, 18, 29, 13, 3, leaf);
            FillRect(grid, w, h, 19, 32, 9, 2, leafLite);
            FillRect(grid, w, h, 13, 34, 8, 2, leafLite);

            // Small oasis tent on the right.
            for (int y = 4; y < 17; y++)
            {
                int half = (17 - y);
                FillRect(grid, w, h, 44 - half / 2, y, half, 1, MiragePalette.GetColor32(MirageColor.F2));
            }
            FillRect(grid, w, h, 42, 4, 4, 6, MiragePalette.GetColor32(MirageColor.I1));

            _oasisSprite = ToSprite(grid, w, h, new Vector2(0.5f, 0.08f), "GB_Oasis");
            return _oasisSprite;
        }

        public static Sprite GetGoldenHourSunFlareSprite()
        {
            if (_goldenFlareSprite != null) return _goldenFlareSprite;
            const int w = 56, h = 56;
            var grid = NewGrid(w, h);
            Color32 cream = MiragePalette.GetColor32(MirageColor.S5);
            Color32 warm = MiragePalette.GetColor32(MirageColor.S4);

            // Stepped pixel sun-flare ring (no alpha fade).
            for (int i = 0; i < 8; i++)
            {
                float ang = i * (Mathf.PI * 0.25f);
                for (int r = 18; r <= 26; r++)
                {
                    int x = Mathf.RoundToInt(28f + Mathf.Cos(ang) * r);
                    int y = Mathf.RoundToInt(28f + Mathf.Sin(ang) * r);
                    Color32 c = r >= 23 ? cream : warm;
                    FillRect(grid, w, h, x - 1, y - 1, 2, 2, c);
                }
            }

            _goldenFlareSprite = ToSprite(grid, w, h, new Vector2(0.5f, 0.5f), "GB_GoldenHourFlare");
            return _goldenFlareSprite;
        }

        public static Sprite GetBestRunFlagSprite(bool passed = false)
        {
            if (!passed && _bestRunFlagSprite != null) return _bestRunFlagSprite;
            if (passed && _bestRunFlagPassedSprite != null) return _bestRunFlagPassedSprite;

            const int w = 14, h = 26;
            var grid = NewGrid(w, h);
            Color32 ink = MiragePalette.GetColor32(MirageColor.I0);
            Color32 pole = MiragePalette.GetColor32(MirageColor.N1);
            Color32 flagMain = passed ? MiragePalette.GetColor32(MirageColor.W2) : MiragePalette.GetColor32(MirageColor.S5);
            Color32 flagShade = passed ? MiragePalette.GetColor32(MirageColor.W1) : MiragePalette.GetColor32(MirageColor.S3);

            FillRect(grid, w, h, 2, 1, 2, 23, pole);
            FillRect(grid, w, h, 4, 15, 8, 8, flagMain);
            FillRect(grid, w, h, 4, 15, 8, 2, flagShade);
            FillRect(grid, w, h, 10, 17, 2, 4, flagShade);
            SetPx(grid, w, h, 3, 24, flagMain);

            ApplyOutline(grid, w, h, ink);
            var sp = ToSprite(grid, w, h, new Vector2(0.22f, 0.04f), passed ? "GB_BestRunFlag_Passed" : "GB_BestRunFlag");
            if (passed) _bestRunFlagPassedSprite = sp;
            else _bestRunFlagSprite = sp;
            return sp;
        }

        private static readonly string[] CleanMarkerRows =
        {
            "....###....",
            "....###....",
            "....###....",
            ".#########.",
            "..#######..",
            "...#####...",
            "....###....",
            ".....#....."
        };
        private static readonly string[] PlainMarkerRows = { ".........", ".#######.", ".#######." };
        private static readonly string[] BadMarkerRows =
        {
            "##.....##",
            "###...###",
            ".###.###.",
            "..#####..",
            "...###...",
            "..#####..",
            ".###.###.",
            "###...###",
            "##.....##"
        };
        private static readonly string[] HandUpRows =
        {
            "..............",
            "..............",
            "....###.......",
            "....###.......",
            "....###.......",
            "....###.......",
            "....######....",
            "....#########.",
            "##..##########",
            "###.##########",
            "##############",
            ".#############",
            "..############",
            "...##########.",
            "....########.."
        };
        private static readonly string[] HandDownRows =
        {
            "...*****......",
            "..*.....*.....",
            "..*.###.*.....",
            "..*.###.*.....",
            "...*###*......",
            "....###.......",
            "....######....",
            "....#########.",
            "##..##########",
            "###.##########",
            "##############",
            ".#############",
            "..############",
            "...##########.",
            "....########.."
        };

        /// <summary>Cyan arrow, cream dash or magenta cross: color and shape both tell how a dive ends.</summary>
        public static Sprite GetLandingMarkerSprite(LandingOutcome outcome)
        {
            int i = outcome == LandingOutcome.Clean ? 0 : outcome == LandingOutcome.Plain ? 1 : 2;
            if (_landingMarkers[i] != null) return _landingMarkers[i];
            string[] rows = i == 0 ? CleanMarkerRows : i == 1 ? PlainMarkerRows : BadMarkerRows;
            var color = MiragePalette.GetColor32(i == 0 ? MirageColor.W2 : i == 1 ? MirageColor.S5 : MirageColor.D2);
            return _landingMarkers[i] = FromRows(rows, color, new Vector2(0.5f, 0f), "GB_LandingMarker_" + outcome);
        }

        /// <summary>Danger color, pointing the way a strike will come.</summary>
        public static Sprite GetDangerArrowSprite() => _dangerArrow != null ? _dangerArrow
            : _dangerArrow = FromRows(DangerArrowRows, MiragePalette.GetColor32(MirageColor.D2), new Vector2(0.5f, 0.5f), "GB_DangerArrow");

        private static Sprite _dangerArrow;
        private static readonly string[] DangerArrowRows = { "####....", ".####...", "..####..", "...####.", "....####", "...####.", "..####..", ".####...", "####...." };

        /// <summary>Ghost hand for the control signs, with a cyan ring at the fingertip while it presses.</summary>
        public static Sprite GetHandSprite(bool pressing)
        {
            int i = pressing ? 1 : 0;
            if (_hands[i] != null) return _hands[i];
            return _hands[i] = FromRows(pressing ? HandDownRows : HandUpRows, MiragePalette.GetColor32(MirageColor.N2), new Vector2(0.5f, 0.5f), "GB_Hand_" + i);
        }

        private static Sprite FromRows(string[] rows, Color32 color, Vector2 pivot, string name)
        {
            int w = rows[0].Length + 2, h = rows.Length + 2;
            var grid = NewGrid(w, h);
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                    if (rows[y][x] != '.') SetPx(grid, w, h, x + 1, h - 2 - y, rows[y][x] == '#' ? color : MiragePalette.GetColor32(MirageColor.W2));
            ApplyOutline(grid, w, h, MiragePalette.GetColor32(MirageColor.I0));
            return ToSprite(grid, w, h, pivot, name);
        }

        public static Sprite GetTownFountainSprite()
        {
            if (_townFountainSprite != null) return _townFountainSprite;
            const int w = 26, h = 22;
            var grid = NewGrid(w, h);
            Color32 stone = MiragePalette.GetColor32(MirageColor.N0);
            Color32 lightStone = MiragePalette.GetColor32(MirageColor.N1);
            Color32 cyan = MiragePalette.GetColor32(MirageColor.W2);
            Color32 glint = MiragePalette.GetColor32(MirageColor.W3);
            Color32 blue = MiragePalette.GetColor32(MirageColor.W1);

            FillRect(grid, w, h, 2, 1, 22, 4, stone);
            FillRect(grid, w, h, 3, 5, 20, 2, lightStone);
            FillRect(grid, w, h, 4, 5, 18, 2, blue);
            FillRect(grid, w, h, 11, 6, 4, 8, stone);
            FillRect(grid, w, h, 10, 13, 6, 2, lightStone);
            FillRect(grid, w, h, 12, 15, 2, 5, cyan);
            FillRect(grid, w, h, 9, 15, 2, 3, cyan);
            FillRect(grid, w, h, 15, 15, 2, 3, cyan);
            SetPx(grid, w, h, 12, 19, glint);
            SetPx(grid, w, h, 6, 6, glint);
            SetPx(grid, w, h, 18, 6, glint);

            _townFountainSprite = ToSprite(grid, w, h, new Vector2(0.5f, 0.05f), "GB_TownFountain");
            return _townFountainSprite;
        }

        public static Sprite GetTownBannerSprite()
        {
            if (_townBannerSprite != null) return _townBannerSprite;
            const int w = 14, h = 24;
            var grid = NewGrid(w, h);
            Color32 pole = MiragePalette.GetColor32(MirageColor.S1);
            Color32 banner = MiragePalette.GetColor32(MirageColor.V2);
            Color32 trim = MiragePalette.GetColor32(MirageColor.S5);

            FillRect(grid, w, h, 6, 0, 2, 22, pole);
            FillRect(grid, w, h, 2, 18, 10, 2, pole);
            FillRect(grid, w, h, 3, 9, 8, 9, banner);
            FillRect(grid, w, h, 3, 9, 8, 2, trim);
            FillRect(grid, w, h, 5, 13, 4, 2, trim);

            _townBannerSprite = ToSprite(grid, w, h, new Vector2(0.5f, 0f), "GB_TownBanner");
            return _townBannerSprite;
        }

        private static Sprite BuildTaviTiltSprite(int deltaY, string name)
        {
            const int w = 34, h = 29;
            var grid = NewGrid(w, h);
            Color32 white = MiragePalette.GetColor32(MirageColor.N2);
            Color32 linen = MiragePalette.GetColor32(MirageColor.N1);
            Color32 cyan = MiragePalette.GetColor32(MirageColor.W2);
            Color32 wellBlue = MiragePalette.GetColor32(MirageColor.W1);
            Color32 teal = MiragePalette.GetColor32(MirageColor.K1);
            Color32 skin = MiragePalette.GetColor32(MirageColor.S1);
            Color32 violet = MiragePalette.GetColor32(MirageColor.V1);
            Color32 lilac = MiragePalette.GetColor32(MirageColor.V2);
            Color32 ink = MiragePalette.GetColor32(MirageColor.I0);
            Color32 glint = MiragePalette.GetColor32(MirageColor.W3);

            // Board tilted in discrete drawn step (never rotated in Transform).
            for (int x = 3; x <= 30; x++)
            {
                float t = (x - 3f) / 27f;
                int y = Mathf.RoundToInt(7f + Mathf.Lerp(deltaY * 0.5f, -deltaY * 0.5f, t));
                SetPx(grid, w, h, x, y, lilac);
                SetPx(grid, w, h, x, y - 1, violet);
                SetPx(grid, w, h, x, y - 2, violet);
            }

            // Upright teal tunic & skin.
            FillRect(grid, w, h, 14, 9, 6, 7, teal);
            FillRect(grid, w, h, 17, 13, 3, 2, skin);

            // Signature Dew Cyan scarf stub (code-driven scarf extends behind in Phase 2).
            FillRect(grid, w, h, 10, 15, 6, 2, cyan);
            FillRect(grid, w, h, 7, 14, 4, 2, wellBlue);

            // Round Bone White hood + dark goggles looking forward.
            for (int y = 15; y <= 24; y++)
            {
                for (int x = 13; x <= 22; x++)
                {
                    float dx = (x - 17.5f) / 4.8f;
                    float dy = (y - 19.5f) / 4.8f;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        grid[y * w + x] = y < 17 ? linen : white;
                    }
                }
            }

            FillRect(grid, w, h, 18, 19, 4, 2, ink);
            SetPx(grid, w, h, 19, 20, glint);
            SetPx(grid, w, h, 21, 20, glint);

            // Little Pip silhouette ears on the back of the board.
            FillRect(grid, w, h, 6, 9, 4, 4, MiragePalette.GetColor32(MirageColor.S4));
            SetPx(grid, w, h, 6, 13, MiragePalette.GetColor32(MirageColor.S4));
            SetPx(grid, w, h, 9, 13, MiragePalette.GetColor32(MirageColor.S4));

            ApplyOutline(grid, w, h, ink);
            return ToSprite(grid, w, h, new Vector2(0.5f, 0.22f), name);
        }

        private static void DrawSpike(Color32[] grid, int w, int h, int bx, int by, int dx, int dy, int len, Color32 body, Color32 tip)
        {
            for (int i = 0; i < len; i++)
            {
                Color32 c = i >= len - 2 ? tip : body;
                SetPx(grid, w, h, bx + dx * i, by + dy * i, c);
                if (i < len - 2)
                {
                    if (dx == 0) SetPx(grid, w, h, bx + 1, by + dy * i, body);
                    else SetPx(grid, w, h, bx + dx * i, by + 1, body);
                }
            }
        }

        private static void DrawBrokenBar(Color32[] grid, int w, int startY, int thickness, int segLen, Color32 color)
        {
            for (int x = 0; x < w; x++)
            {
                if (((x / segLen) % 2) == 0)
                {
                    for (int y = startY; y < startY + thickness; y++)
                    {
                        grid[y * w + x] = color;
                    }
                }
            }
        }

        private static Color32[] NewGrid(int w, int h) => new Color32[w * h];

        private static void SetPx(Color32[] grid, int w, int h, int x, int y, Color32 color)
        {
            if (x < 0 || x >= w || y < 0 || y >= h) return;
            grid[y * w + x] = color;
        }

        private static void FillRect(Color32[] grid, int w, int h, int x0, int y0, int rw, int rh, Color32 color)
        {
            for (int y = y0; y < y0 + rh; y++)
                for (int x = x0; x < x0 + rw; x++)
                    SetPx(grid, w, h, x, y, color);
        }

        private static void ApplyOutline(Color32[] grid, int w, int h, Color32 outlineColor)
        {
            var copy = (Color32[])grid.Clone();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (copy[y * w + x].a != 0) continue;
                    bool touch =
                        (x > 0 && copy[y * w + (x - 1)].a > 0) ||
                        (x < w - 1 && copy[y * w + (x + 1)].a > 0) ||
                        (y > 0 && copy[(y - 1) * w + x].a > 0) ||
                        (y < h - 1 && copy[(y + 1) * w + x].a > 0);
                    if (touch) grid[y * w + x] = outlineColor;
                }
            }
        }

        private static Sprite ToSprite(Color32[] grid, int w, int h, Vector2 pivot, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name + "_Tex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(grid);
            tex.Apply(false, false);

            pivot = new Vector2(Mathf.Floor(pivot.x * w) / w, Mathf.Floor(pivot.y * h) / h); // whole pixels only
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, WorldScale.PixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }
    }
}
