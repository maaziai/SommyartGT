using System.Collections.Generic;
using UnityEngine;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// The larger, more varied drawn surfaces: a worn Lagos road, building walls on which every window
    /// differs, shopfronts with readable (invented) shop names, and leaf shapes with see-through gaps.
    /// Each is a function of (u, v) used by TextureGen.Ensure, like the simpler ones in TextureGen.
    /// </summary>
    public static class SurfaceGen
    {
        private static float Hash(float a, float b, float c = 0f)
        {
            float h = Mathf.Sin(a * 127.1f + b * 311.7f + c * 74.7f) * 43758.547f;
            return h - Mathf.Floor(h);
        }

        private static float N(float x, float y) => Mathf.PerlinNoise(x + 31.7f, y + 57.3f);

        /// <summary>Perlin noise that repeats when v wraps, so long road tiles have no seam.</summary>
        private static float Loop(float u, float v, float su, float sv)
        {
            float w = Mathf.SmoothStep(0f, 1f, (v - 0.85f) / 0.15f);
            float a = N(u * su, v * sv);
            return w <= 0f ? a : Mathf.Lerp(a, N(u * su, (v - 1f) * sv), w);
        }

        private static Color Grey(float g) => new Color(g, g, g, 1f);

        // ---------------------------------------------------------------------------------- road
        public const float RoadTileMetres = 40f;

        /// <summary>16 m wide, 40 m long: sun-bleached asphalt, four lanes, worn paint, cracks, repairs and dusty edges.</summary>
        public static Color Road(float u, float v)
        {
            float x = u * 16f, y = v * RoadTileMetres;
            float broad = Loop(u, v, 3f, 8f), mid = Loop(u, v, 22f, 55f), fine = Loop(u, v, 160f, 400f);
            float shade = 0.395f + (broad - 0.5f) * 0.10f + (mid - 0.5f) * 0.06f + (fine - 0.5f) * 0.07f;

            // Polished wheel tracks and a faint oil line down the middle of each lane.
            for (int lane = 0; lane < 4; lane++)
            {
                float c = (lane + 0.5f) * 4f;
                float track = Mathf.Min(Mathf.Abs(x - (c - 0.82f)), Mathf.Abs(x - (c + 0.82f)));
                shade -= 0.050f * Mathf.Exp(-track * track / 0.09f) * (0.6f + 0.8f * mid);
                shade -= 0.030f * Mathf.Exp(-(x - c) * (x - c) / 0.05f) * broad;
            }

            // Repairs: darker, newer asphalt with a sealed edge.
            foreach (Vector4 r in Repairs)
            {
                float d = Mathf.Max(Mathf.Abs(x - r.x) - r.z, Mathf.Abs(y - r.y) - r.w) + (mid - 0.5f) * 0.10f;
                if (d < 0f) shade = Mathf.Lerp(shade, 0.285f + (fine - 0.5f) * 0.05f, 0.75f);
                if (Mathf.Abs(d) < 0.035f) shade = 0.20f;
            }

            // Fine cracks, only in some areas.
            float crackArea = Mathf.SmoothStep(0.52f, 0.68f, Loop(u + 3f, v, 5f, 12f));
            if (crackArea > 0f)
            {
                float c1 = Mathf.Abs(Loop(u + 7f, v, 26f, 60f) - 0.5f), c2 = Mathf.Abs(Loop(u + 11f, v, 48f, 22f) - 0.5f);
                shade -= 0.14f * crackArea * Mathf.Clamp01(1f - Mathf.Min(c1, c2) / 0.010f);
            }
            var c0 = new Color(shade * 1.045f, shade * 1.0f, shade * 0.935f, 1f);

            // Paint: yellow edges, white dashes (3 m of every 10 m), scuffed by traffic.
            bool edge = Mathf.Abs(x - 0.56f) < 0.085f || Mathf.Abs(x - 15.44f) < 0.085f;
            bool dash = y % 10f < 3f && (Mathf.Abs(x - 4f) < 0.075f || Mathf.Abs(x - 8f) < 0.075f || Mathf.Abs(x - 12f) < 0.075f);
            if (edge || dash)
            {
                float wear = Mathf.Clamp01(1.15f - Mathf.SmoothStep(0.50f, 0.80f, fine * 0.55f + mid * 0.45f) * 0.95f);
                c0 = Color.Lerp(c0, edge ? new Color(0.86f, 0.68f, 0.20f) : new Color(0.88f, 0.87f, 0.83f), wear);
            }

            // Laterite dust gathers along the edges.
            float side = Mathf.Min(x, 16f - x);
            float dust = Mathf.Clamp01(1f - side / (0.35f + 1.1f * broad)) * (0.45f + 0.5f * mid);
            return Color.Lerp(c0, new Color(0.62f, 0.50f, 0.37f), dust * 0.75f);
        }

        // x, y, half width, half length in metres.
        private static readonly Vector4[] Repairs =
        {
            new Vector4(2.1f, 6.5f, 0.9f, 1.9f), new Vector4(10.2f, 17.0f, 1.1f, 0.8f), new Vector4(6.4f, 28.5f, 0.6f, 3.2f),
            new Vector4(13.9f, 34.2f, 0.8f, 1.3f), new Vector4(14.2f, 9.0f, 0.5f, 0.9f),
        };

        public static Color FlatNormal(float u, float v) => new Color(0.5f, 0.5f, 1f, 1f);

        // ---------------------------------------------------------------------------------- walls
        public const int Bays = 4;      // each wall sheet holds 4 window bays by 4 floors

        private static float Wall(float u, float v, float gu, float gv)
        {
            float w = 0.87f + (N(u * 18f, v * 18f) - 0.5f) * 0.08f + (N(u * 160f, v * 160f) - 0.5f) * 0.05f;
            // Rain streaks run down from the slab edges and sills.
            float streak = Mathf.Pow(N(u * 70f, v * 3f), 3f);
            return w - 0.22f * streak * Mathf.SmoothStep(0.1f, 1f, gv) - 0.05f * N(u * 4f, v * 4f);
        }

        private static Color Glass(float gx, float gy, float seed)
        {
            // Sky reflection at the top, a dark room below, and curtains in some windows.
            float k = 0.10f + 0.30f * gy * gy;
            var c = new Color(k * 0.78f, k * 0.92f, k * 1.08f, 1f);
            if (seed > 0.55f)
            {
                float fold = 0.75f + 0.25f * Mathf.Sin(gx * 60f);
                float drawn = seed > 0.8f ? 0.48f : 0.22f;
                if (gx < drawn || gx > 1f - drawn) c = Color.Lerp(c, new Color(0.62f, 0.56f, 0.46f) * fold, 0.6f);
            }
            if (gx + gy * 0.6f > 0.75f && gx + gy * 0.6f < 0.92f) c += Grey(0.05f);
            c.a = 1f;
            return c;
        }

        public static Color Facade(float u, float v)
        {
            float bu = u * Bays, bv = v * Bays;
            int cx = (int)bu, cy = (int)bv;
            float x = bu - cx, y = bv - cy, h = Hash(cx, cy), h2 = Hash(cx, cy, 5f);
            float wall = Wall(u, v, x, y);
            if (y < 0.065f) return Grey(wall * (y < 0.012f ? 0.42f : 0.80f));                 // slab edge and its shadow
            if (x < 0.035f || x > 0.965f) wall *= 0.90f;                                        // pilaster
            float wx = (x - 0.20f) / 0.60f, wy = (y - 0.30f) / 0.54f;
            if (wx >= 0f && wx <= 1f && wy >= 0f && wy <= 1f)
            {
                if (wy > 0.93f) return Grey(0.10f);                                              // shade under the lintel
                if (wx < 0.035f || wx > 0.965f || wy < 0.045f || Mathf.Abs(wx - 0.5f) < 0.018f) return Grey(0.62f);
                Color glass = Glass(wx, wy, h);
                if (h2 > 0.62f && (Mathf.Repeat(wx * 9f, 1f) < 0.10f || Mathf.Abs(Mathf.Repeat(wy * 3f, 1f) - 0.5f) < 0.035f))
                    return Grey(0.16f);                                                          // burglar bars
                return glass;
            }
            if (wx > -0.05f && wx < 1.05f && y > 0.265f && y < 0.30f) return Grey(0.95f);       // sill
            if (wx > -0.05f && wx < 1.05f && y > 0.235f && y <= 0.265f) return Grey(wall * 0.62f);
            if (wx > -0.08f && wx < 1.08f && y > 0.86f && y < 0.90f) return Grey(0.92f);        // rain hood
            if (h > 0.45f)
            {
                // Air-conditioning unit below the window, with its drip stain.
                float ax = (x - 0.56f) / 0.24f, ay = (y - 0.095f) / 0.125f;
                if (ax > 0f && ax < 1f && ay > 0f && ay < 1f)
                {
                    float fan = new Vector2((ax - 0.38f) * 1.5f, ay - 0.5f).magnitude;
                    if (fan < 0.36f) return Grey(fan > 0.32f ? 0.35f : 0.22f + 0.12f * Mathf.Repeat(fan * 12f, 1f));
                    return Grey(ax < 0.03f || ax > 0.97f || ay < 0.06f ? 0.45f : 0.82f);
                }
            }
            return new Color(wall, wall * 0.992f, wall * 0.975f, 1f);
        }

        public static Color Balcony(float u, float v)
        {
            float bu = u * Bays, bv = v * Bays;
            int cx = (int)bu, cy = (int)bv;
            float x = bu - cx, y = bv - cy, h = Hash(cx, cy, 2f), h2 = Hash(cx, cy, 9f);
            float wall = Wall(u, v, x, y);
            if (y < 0.06f) return Grey(wall * (y < 0.012f ? 0.40f : 0.88f));
            if (x < 0.05f || x > 0.95f) return Grey(wall * 0.93f);
            float shade = Mathf.Lerp(1f, 0.42f, Mathf.SmoothStep(0.45f, 1f, y));               // deep shade under the slab above
            if (y < 0.36f)
            {
                if (y > 0.335f) return Grey(0.70f);                                              // handrail
                if (h > 0.6f) return Grey(wall * 0.96f);                                         // solid parapet
                if (h > 0.3f ? Mathf.Repeat(x * 16f, 1f) < 0.22f : Mathf.Abs(Mathf.Repeat(x * 8f, 1f) - 0.5f) < 0.5f - Mathf.Abs(Mathf.Repeat(y * 7f, 1f) - 0.5f) - 0.28f)
                    return Grey(0.66f);                                                          // bars, or pierced blocks
                if (h2 > 0.7f && x > 0.2f && x < 0.5f) return new Color(0.25f, 0.36f, 0.55f) * shade; // washing on the rail
            }
            float wx = (x - 0.16f) / 0.68f;
            if (wx > 0f && wx < 1f && y < 0.82f)
            {
                if (wx < 0.03f || wx > 0.97f || Mathf.Abs(wx - 0.5f) < 0.016f || y > 0.795f) return Grey(0.50f * shade);
                Color g = Glass(wx, y, h2) * (0.55f + 0.45f * shade);
                g.a = 1f;
                return g;
            }
            return Grey(wall * shade);
        }

        public static Color Tower(float u, float v)
        {
            float bu = u * Bays * 2f, bv = v * Bays;
            int cx = (int)bu, cy = (int)bv;
            float x = bu - cx, y = bv - cy, h = Hash(cx, cy, 4f);
            if (x < 0.045f || y < 0.025f) return Grey(0.66f);
            if (y < 0.24f) return new Color(0.17f, 0.22f, 0.27f, 1f) * (0.92f + 0.16f * h);   // spandrel
            float k = 0.46f + 0.36f * v + (h - 0.5f) * 0.16f + 0.10f * N(u * 3f, v * 3f);      // clouds and sky in the glass
            var c = new Color(0.50f * k, 0.68f * k, 0.84f * k, 1f);
            if (h > 0.86f && y > 0.55f) c = Color.Lerp(c, new Color(0.74f, 0.72f, 0.66f), 0.55f); // a blind
            return c;
        }

        // ---------------------------------------------------------------------------------- shops
        private static readonly string[] Shops =
            { "MAMA TEE", "EKO FABRICS", "NAIJA FOODS", "FONE CLINIC", "SUYA SPOT", "IRE CHEMIST", "ADUNNI HAIR", "KOLA SPARES" };
        private static readonly Color[] Boards =
        {
            new Color(0.80f, 0.13f, 0.10f), new Color(0.10f, 0.28f, 0.62f), new Color(0.93f, 0.71f, 0.10f), new Color(0.90f, 0.90f, 0.87f),
            new Color(0.12f, 0.12f, 0.13f), new Color(0.06f, 0.46f, 0.26f), new Color(0.66f, 0.14f, 0.42f), new Color(0.92f, 0.46f, 0.09f),
        };

        /// <summary>Eight 4 m shops side by side, 4.3 m high: signboard, glazing, doors or a rolled shutter.</summary>
        public static Color ShopRow(float u, float v)
        {
            float b = u * 8f;
            int i = (int)b;
            float x = b - i;
            float grime = 0.92f + 0.10f * N(u * 90f, v * 14f);
            if (x < 0.025f || x > 0.975f) return Grey(0.70f * grime);
            if (v > 0.95f) return Grey(0.74f * grime);
            if (v > 0.72f)
            {
                float by = (v - 0.72f) / 0.23f;
                Color board = Boards[i];
                bool dark = board.grayscale > 0.55f;
                if (by < 0.07f || by > 0.93f) return board * 0.55f;
                string text = Shops[i];
                float cell = Mathf.Min(0.88f / (text.Length * 6f - 1f), 0.0145f);               // letter pixel, in bays
                float tx = (x - 0.5f) / cell + (text.Length * 6f - 1f) * 0.5f, ty = (by - 0.5f) / (cell * 4.05f) + 3.5f;
                if (Letter(text, tx, ty)) return dark ? new Color(0.10f, 0.10f, 0.12f) : new Color(0.97f, 0.96f, 0.92f);
                return board * grime;
            }
            if (v > 0.685f) return Grey(0.14f);                                                  // shade under the board
            if (v < 0.05f) return Grey(0.52f * grime);
            if (i == 4 || i == 7)
            {
                float rib = Mathf.Repeat(v * 42f, 1f);                                            // rolled shutter
                Color steel = i == 4 ? new Color(0.35f, 0.45f, 0.52f) : new Color(0.50f, 0.50f, 0.48f);
                return steel * (0.72f + 0.35f * rib) * grime;
            }
            float px = Mathf.Repeat(x * 3f, 1f);
            if (px < 0.035f || px > 0.965f || (v > 0.50f && v < 0.515f)) return Grey(0.72f);
            bool door = x > 0.34f && x < 0.66f;
            if (door && Mathf.Abs(px - 0.82f) < 0.02f && v > 0.24f && v < 0.36f) return Grey(0.85f);
            float inside = 0.12f + 0.26f * Mathf.Pow(v / 0.68f, 2f);
            var glass = new Color(inside * 0.95f, inside, inside * 1.02f, 1f);
            if (!door && v < 0.48f)
            {
                // Goods stacked on lit shelves behind the glass.
                float row = v * 22f, col = x * 40f;
                if (Mathf.Repeat(row, 1f) > 0.2f)
                    glass = Color.Lerp(glass, Color.HSVToRGB(Hash(Mathf.Floor(col), Mathf.Floor(row), i), 0.55f, 0.75f), 0.45f);
            }
            return glass;
        }

        // 5 x 7 capitals, one number per row from the top, bit 4 = left column.
        private static readonly Dictionary<char, int[]> Glyphs = new Dictionary<char, int[]>
        {
            ['A'] = new[] { 14, 17, 17, 31, 17, 17, 17 }, ['B'] = new[] { 30, 17, 17, 30, 17, 17, 30 }, ['C'] = new[] { 14, 17, 16, 16, 16, 17, 14 },
            ['D'] = new[] { 30, 17, 17, 17, 17, 17, 30 }, ['E'] = new[] { 31, 16, 16, 30, 16, 16, 31 }, ['F'] = new[] { 31, 16, 16, 30, 16, 16, 16 },
            ['H'] = new[] { 17, 17, 17, 31, 17, 17, 17 }, ['I'] = new[] { 14, 4, 4, 4, 4, 4, 14 }, ['J'] = new[] { 7, 2, 2, 2, 2, 18, 12 },
            ['K'] = new[] { 17, 18, 20, 24, 20, 18, 17 }, ['L'] = new[] { 16, 16, 16, 16, 16, 16, 31 }, ['M'] = new[] { 17, 27, 21, 21, 17, 17, 17 },
            ['N'] = new[] { 17, 25, 21, 19, 17, 17, 17 }, ['O'] = new[] { 14, 17, 17, 17, 17, 17, 14 }, ['P'] = new[] { 30, 17, 17, 30, 16, 16, 16 },
            ['R'] = new[] { 30, 17, 17, 30, 20, 18, 17 }, ['S'] = new[] { 15, 16, 16, 14, 1, 1, 30 }, ['T'] = new[] { 31, 4, 4, 4, 4, 4, 4 },
            ['U'] = new[] { 17, 17, 17, 17, 17, 17, 14 }, ['Y'] = new[] { 17, 17, 10, 4, 4, 4, 4 }, [' '] = new[] { 0, 0, 0, 0, 0, 0, 0 },
        };

        private static bool Letter(string text, float x, float y)
        {
            if (x < 0f || y < 0f || y >= 7f) return false;
            int i = (int)(x / 6f), col = (int)(x - i * 6f), row = 6 - (int)y;
            return i < text.Length && col < 5 && (Glyphs[text[i]][row] >> (4 - col) & 1) == 1;
        }

        /// <summary>One 4 m cast-concrete barrier segment. u runs over the profile from the road side, v along the road.</summary>
        public static Color Barrier(float u, float v)
        {
            float g = 0.70f + (Loop(u, v, 5f, 7f) - 0.5f) * 0.16f + (Loop(u, v, 60f, 130f) - 0.5f) * 0.10f;
            g -= 0.20f * Mathf.Pow(Loop(u, v, 1.5f, 34f), 3f);                                  // rain streaks
            float foot = Mathf.Min(u, 1f - u) * 7f;                                              // 0 at the ground on either side
            g *= Mathf.Lerp(0.62f, 1f, Mathf.Clamp01(foot / 1.2f + (Loop(u, v, 9f, 22f) - 0.5f) * 0.6f));  // splash dirt
            if (v < 0.006f || v > 0.994f) return Grey(0.16f);                                    // joint between segments
            var c = new Color(g, g * 0.985f, g * 0.95f, 1f);
            // Painted hazard band on the upper face, black and yellow, scuffed.
            if (foot > 2.15f && foot < 2.95f)
            {
                Color band = Mathf.Repeat(v * 4f, 1f) < 0.5f ? new Color(0.88f, 0.67f, 0.12f) : new Color(0.13f, 0.13f, 0.13f);
                c = Color.Lerp(c, band, 0.88f - 0.75f * Mathf.SmoothStep(0.52f, 0.75f, Loop(u, v, 30f, 80f)));
            }
            return c;
        }

        /// <summary>2 m of interlocking concrete pavers: staggered blocks, small differences in tone, dirt in the joints.</summary>
        public static Color Paver(float u, float v)
        {
            float row = v * 20f, shift = Mathf.Floor(row) % 2f * 0.5f, col = u * 10f + shift;
            float jx = Mathf.Min(Mathf.Repeat(col, 1f), 1f - Mathf.Repeat(col, 1f)) * 0.2f;
            float jy = Mathf.Min(Mathf.Repeat(row, 1f), 1f - Mathf.Repeat(row, 1f)) * 0.1f;
            float tone = 0.60f + 0.09f * (Hash(Mathf.Floor(col) % 10f, Mathf.Floor(row)) - 0.5f) + 0.05f * (N(u * 90f, v * 90f) - 0.5f);
            if (Mathf.Min(jx, jy) < 0.006f) tone *= 0.66f;
            return new Color(tone * 1.02f, tone * 0.97f, tone * 0.90f, 1f);
        }

        /// <summary>Broad light and dark patches over grass, centred on mid-grey for a multiply-by-two detail map.</summary>
        public static Color GrassPatches(float u, float v)
        {
            float a = Mathf.PI * 2f * u, b = Mathf.PI * 2f * v;
            // Noise on circles, so it repeats without a seam in both directions.
            float n = N(Mathf.Cos(a) * 1.6f + 5f, Mathf.Sin(a) * 1.6f + Mathf.Cos(b) * 1.6f + 9f) * 0.6f
                    + N(Mathf.Sin(b) * 3.1f + 14f, Mathf.Cos(a) * 3.1f + Mathf.Sin(b + a) * 1.2f + 20f) * 0.4f;
            return Grey(Mathf.Clamp01(0.5f + (n - 0.5f) * 0.55f));
        }

        /// <summary>Soft dark patch under a car: solid under the body, fading out just past its edges.</summary>
        public static Color ContactShadow(float u, float v)
        {
            float x = Mathf.Abs(u - 0.5f) * 2f, y = Mathf.Abs(v - 0.5f) * 2f;
            float a = Mathf.SmoothStep(1f, 0f, (x - 0.62f) / 0.38f) * Mathf.SmoothStep(1f, 0f, (y - 0.82f) / 0.18f);
            return new Color(1f, 1f, 1f, a);
        }

        // ---------------------------------------------------------------------------------- leaves
        /// <summary>One palm frond, stem at v = 0: a rib with narrow leaflets swept towards the tip.</summary>
        public static Color PalmFrond(float u, float v)
        {
            float x = Mathf.Abs(u - 0.5f) * 2f;
            float reach = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(v * 0.90f + 0.06f)), 0.55f) * (v < 0.10f ? Mathf.Clamp01((v - 0.03f) / 0.07f) : 1f);
            float s = (v - x * 0.17f) * 34f + (u > 0.5f ? 0.5f : 0f);
            float leaflet = Mathf.Abs(Mathf.Repeat(s, 1f) - 0.5f);
            float end = reach * (0.86f + 0.14f * Hash(Mathf.Floor(s), u > 0.5f ? 1f : 0f));
            bool leaf = x < end && leaflet < 0.36f * (1f - 0.75f * Mathf.Pow(x / Mathf.Max(end, 0.01f), 2.5f));
            bool rib = x < 0.035f * (1.15f - v);
            float tone = 0.80f + 0.35f * Hash(Mathf.Floor(s), 3f) - leaflet * 0.5f;
            Color c = Color.Lerp(new Color(0.25f, 0.40f, 0.11f), new Color(0.52f, 0.56f, 0.20f), v * v * 0.6f + x * 0.15f) * tone;
            if (rib) c = new Color(0.55f, 0.55f, 0.26f);
            c.a = leaf || rib ? 1f : 0f;
            return c;
        }

        private static Vector4[] _leaves;
        private static Color[] _leafTone;

        /// <summary>A spray of broad leaves filling most of the square, ragged at the edge.</summary>
        public static Color LeafSpray(float u, float v)
        {
            if (_leaves == null)
            {
                var rng = new System.Random(5);
                _leaves = new Vector4[150];
                _leafTone = new Color[_leaves.Length];
                for (int i = 0; i < _leaves.Length; i++)
                {
                    float a = (float)rng.NextDouble() * 6.2832f, r = Mathf.Sqrt((float)rng.NextDouble()) * 0.41f;
                    _leaves[i] = new Vector4(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r, a + ((float)rng.NextDouble() - 0.5f) * 1.8f, 0.045f + 0.030f * (float)rng.NextDouble());
                    float k = 0.55f + 0.55f * i / _leaves.Length;                                // later leaves lie on top, in the light
                    _leafTone[i] = new Color(0.27f + 0.10f * (float)rng.NextDouble(), 0.42f, 0.13f) * k;
                }
            }
            var c = new Color(0.20f, 0.31f, 0.10f, 0f);
            for (int i = _leaves.Length - 1; i >= 0; i--)
            {
                Vector4 l = _leaves[i];
                float dx = u - l.x, dy = v - l.y, cs = Mathf.Cos(l.z), sn = Mathf.Sin(l.z);
                float along = (dx * cs + dy * sn) / l.w, across = (dy * cs - dx * sn) / l.w;
                if (Mathf.Abs(along) > 1f || Mathf.Abs(across) > 0.42f * (1f - along * along)) continue;
                c = _leafTone[i] * (Mathf.Abs(across) < 0.035f ? 1.25f : 1f - 0.25f * Mathf.Abs(across));
                c.a = 1f;
                break;
            }
            return c;
        }
    }
}
