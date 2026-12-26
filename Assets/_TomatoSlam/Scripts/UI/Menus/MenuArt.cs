using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR && !ART_TEST
using UnityEditor;
#endif

namespace TomatoSlam
{
    /// <summary>
    /// The menu art kit, drawn in code in the cartoon "fiesta market" style: wooden boards, wooden pills, glossy
    /// candy buttons, a cream text field and white icons.
    /// In the editor every sprite is written ONCE as a PNG to Assets/_TomatoSlam/Art/Textures/MenuUI and that PNG is
    /// used from then on, so you can repaint any of them in Photoshop/Krita and your version is kept.
    /// Glossy buttons, planks and white icons are grey/white: the Image colour gives them their colour.
    /// </summary>
    public static class MenuArt
    {
        public const string Folder = "Assets/_TomatoSlam/Art/Textures/MenuUI";

        // 9-sliced pieces
        public const string WoodBoard = "WoodBoard";       // big board (brown planks, light wood frame)
        public const string Plank = "Plank";               // grey wooden plank, tinted (headers)
        public const string Gloss = "GlossButton";         // grey glossy candy button, tinted
        public const string Pill = "WoodPill";             // dark wood pill with an orange rim (top bar buttons, badges)
        public const string Square = "WoodSquare";         // small dark wood square with an orange rim (arrow buttons)
        public const string Field = "Field";               // cream text field
        public const string Shadow = "SoftShadow";         // soft drop shadow under boards
        public const string Swatch = "Swatch";             // white rounded colour chip with a little shine, tinted

        // icons (128 x 128)
        public const string IconPlay = "Icon_Play", IconPad = "Icon_Gamepad", IconTicket = "Icon_Ticket",
            IconGear = "Icon_Gear", IconDoor = "Icon_Door", IconCoin = "Icon_Coin", IconCar = "Icon_Car",
            IconBack = "Icon_Back", IconHanger = "Icon_Hanger", IconLeft = "Icon_ChevronLeft",
            IconRight = "Icon_ChevronRight", IconTomato = "Icon_Tomato", IconUser = "Icon_User", IconStar = "Icon_Star", IconHome = "Icon_Home",
            IconShirt = "Icon_Shirt";                      // white T-shirt (256 x 256), tinted with the team colour

        public static readonly string[] All =
        {
            WoodBoard, Plank, Gloss, Pill, Square, Field, Shadow, Swatch,
            IconPlay, IconPad, IconTicket, IconGear, IconDoor, IconCoin, IconCar, IconBack, IconHanger,
            IconLeft, IconRight, IconTomato, IconUser, IconStar, IconHome, IconShirt
        };

        // ------------------------------------------------------------------ drawing core (plain maths)

        /// <summary>A small RGBA canvas, y up (row 0 = bottom, like a Texture2D).</summary>
        public sealed class Canvas
        {
            public readonly int W, H;
            public readonly Color[] Px;
            public Canvas(int w, int h) { W = w; H = h; Px = new Color[w * h]; }

            /// <summary>Paints colour where sd &lt; 0 (anti-aliased over 'soft' pixels).</summary>
            public void Fill(Func<Vector2, float> sd, Func<Vector2, Color> color, float soft = 1f)
            {
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float d = sd(p);
                        float a = Mathf.Clamp01(0.5f - d / Mathf.Max(0.001f, soft));
                        if (a <= 0f) continue;
                        Color c = color(p);
                        Blend(x, y, c, a * c.a);
                    }
            }

            public void Fill(Func<Vector2, float> sd, Color color, float soft = 1f) => Fill(sd, _ => color, soft);

            void Blend(int x, int y, Color c, float a)
            {
                int i = y * W + x;
                Color d = Px[i];
                float outA = a + d.a * (1f - a);
                if (outA <= 0f) return;
                Px[i] = new Color(
                    (c.r * a + d.r * d.a * (1f - a)) / outA,
                    (c.g * a + d.g * d.a * (1f - a)) / outA,
                    (c.b * a + d.b * d.a * (1f - a)) / outA,
                    outA);
            }
        }

        // signed distance helpers (negative inside)
        public static float Box(Vector2 p, Vector2 c, Vector2 half, float r)
        {
            float qx = Mathf.Abs(p.x - c.x) - half.x + r, qy = Mathf.Abs(p.y - c.y) - half.y + r;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        public static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        public static float Seg(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        public static float Poly(Vector2 p, Vector2[] v)
        {
            float d = (p - v[0]).sqrMagnitude, s = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                Vector2 e = v[j] - v[i], w = p - v[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, b.sqrMagnitude);
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }

        static Canvas DrawShirt()
        {
            var cv = new Canvas(256, 256);
            var v = new[]
            {
                new Vector2(98, 224), new Vector2(62, 212), new Vector2(18, 148), new Vector2(56, 122), new Vector2(74, 146), new Vector2(74, 30),
                new Vector2(182, 30), new Vector2(182, 146), new Vector2(200, 122), new Vector2(238, 148), new Vector2(194, 212), new Vector2(158, 224),
                new Vector2(146, 206), new Vector2(128, 200), new Vector2(110, 206)
            };
            cv.Fill(p => Poly(p, v) - 11f, new Color(0.20f, 0.10f, 0.05f), 1.5f);                 // outline
            cv.Fill(p => Poly(p, v) - 3f, p => Color.Lerp(new Color(0.84f, 0.84f, 0.84f), Color.white, Mathf.Clamp01((p.y - 30f) / 120f)), 1.5f);
            cv.Fill(p => Seg(p, new Vector2(76, 150), new Vector2(82, 176), 2f), new Color(0.2f, 0.1f, 0.05f, 0.35f), 1.5f);   // sleeve seams
            cv.Fill(p => Seg(p, new Vector2(180, 150), new Vector2(174, 176), 2f), new Color(0.2f, 0.1f, 0.05f, 0.35f), 1.5f);
            return cv;
        }

        static Vector2 Rot(Vector2 p, Vector2 c, float deg)
        {
            float a = deg * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            Vector2 q = p - c;
            return new Vector2(q.x * cs - q.y * sn, q.x * sn + q.y * cs) + c;
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        static float Noise(float x, float y)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi), b = Hash(xi + 1, yi), c = Hash(xi, yi + 1), d = Hash(xi + 1, yi + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Horizontal wood grain, 0..1.</summary>
        static float Grain(Vector2 p, float seed)
        {
            float n = Noise(p.x * 0.02f + seed, p.y * 0.25f) * 0.6f + Noise(p.x * 0.06f, p.y * 0.6f + seed) * 0.4f;
            float rings = 0.5f + 0.5f * Mathf.Sin(p.y * 0.55f + n * 6f);
            return Mathf.Lerp(n, rings, 0.35f);
        }

        static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        static Color Rgb(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

        /// <summary>Draws one sprite. Border = 9-slice border (left, bottom, right, top) in pixels.</summary>
        public static Canvas Draw(string name, out Vector4 border)
        {
            border = Vector4.zero;
            switch (name)
            {
                case WoodBoard: border = new Vector4(56, 56, 56, 56); return DrawBoard(192);
                case Plank: border = new Vector4(40, 36, 40, 36); return DrawPlank(192, 96);
                case Gloss: border = new Vector4(46, 46, 46, 46); return DrawGloss(128);
                case Pill: border = new Vector4(44, 44, 44, 44); return DrawWoodButton(176, 96, 44f);
                case Square: border = new Vector4(30, 30, 30, 30); return DrawWoodButton(96, 96, 22f);
                case Field: border = new Vector4(30, 30, 30, 30); return DrawField(96);
                case Shadow: border = new Vector4(56, 56, 56, 56); return DrawShadow(160);
                case IconShirt: border = Vector4.zero; return DrawShirt();
                case Swatch: border = new Vector4(20, 20, 20, 20); return DrawSwatch(64);
            }
            return DrawIcon(name);
        }

        static Canvas DrawBoard(int s)
        {
            var cv = new Canvas(s, s);
            var c = new Vector2(s * 0.5f, s * 0.5f);
            float h = s * 0.5f;
            Color rimDark = Rgb(0.30f, 0.15f, 0.06f), frame = Rgb(0.80f, 0.50f, 0.22f), plank = Rgb(0.56f, 0.32f, 0.14f);

            cv.Fill(p => Box(p, c, new Vector2(h - 2, h - 2), 40f), rimDark);
            // light wood frame with grain + top highlight
            cv.Fill(p => Box(p, c, new Vector2(h - 7, h - 7), 35f), p =>
            {
                float g = Grain(new Vector2(p.x, p.y * 0.4f), 3f);
                float top = Mathf.InverseLerp(s * 0.2f, s, p.y) * 0.12f;
                return Shade(frame, 0.88f + g * 0.18f + top);
            });
            // inner dark line
            cv.Fill(p => Box(p, c, new Vector2(h - 22, h - 22), 22f), rimDark);
            // brown planks with grain, darker towards the edges (inner shadow)
            cv.Fill(p => Box(p, c, new Vector2(h - 25, h - 25), 19f), p =>
            {
                float d = -Box(p, c, new Vector2(h - 25, h - 25), 19f);  // 0 at the edge, grows inwards
                float inner = Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(d / 14f));
                float g = Grain(p, 11f);
                return Shade(plank, (0.86f + g * 0.22f) * inner);
            });
            return cv;
        }

        static Canvas DrawPlank(int w, int hgt)
        {
            var cv = new Canvas(w, hgt);
            var c = new Vector2(w * 0.5f, hgt * 0.5f);
            var half = new Vector2(w * 0.5f - 2, hgt * 0.5f - 2);
            cv.Fill(p => Box(p, c, half, 22f), Rgb(0.42f, 0.42f, 0.42f));
            cv.Fill(p => Box(p, c, half - new Vector2(5, 5), 17f), p =>
            {
                float g = Grain(p, 5f);
                float top = Mathf.InverseLerp(0f, hgt, p.y);
                return Shade(Color.white, 0.80f + g * 0.12f + top * 0.08f);
            });
            // bevel highlight along the top
            cv.Fill(p => Mathf.Max(Box(p, c, half - new Vector2(10, 10), 12f), -(p.y - hgt * 0.72f)), Rgb(1f, 1f, 1f, 0.35f), 2f);
            return cv;
        }

        static Canvas DrawGloss(int s)
        {
            var cv = new Canvas(s, s);
            float h = s * 0.5f;
            var c = new Vector2(h, h);
            // dark outline, deep lip (3D bottom), glossy face, shine band
            cv.Fill(p => Box(p, c, new Vector2(h - 1, h - 1), 38f), Rgb(0.30f, 0.30f, 0.30f));
            cv.Fill(p => Box(p, c, new Vector2(h - 5, h - 5), 34f), Rgb(0.58f, 0.58f, 0.58f));
            var face = new Vector2(h, h + 4);
            cv.Fill(p => Box(p, face, new Vector2(h - 7, h - 11), 31f), p =>
            {
                float t = Mathf.InverseLerp(10f, s - 8f, p.y);
                return Shade(Color.white, Mathf.Lerp(0.70f, 0.88f, t));
            });
            cv.Fill(p => Box(p, new Vector2(h, s - 34), new Vector2(h - 18, 15), 15f), p =>
            {
                float t = Mathf.InverseLerp(s - 49, s - 19, p.y);
                return Rgb(1f, 1f, 1f, Mathf.Lerp(0.25f, 0.85f, t));
            }, 2f);
            return cv;
        }

        static Canvas DrawWoodButton(int w, int hgt, float r)
        {
            var cv = new Canvas(w, hgt);
            var c = new Vector2(w * 0.5f, hgt * 0.5f);
            var half = new Vector2(w * 0.5f - 2, hgt * 0.5f - 2);
            Color rim = Rgb(0.93f, 0.55f, 0.16f), dark = Rgb(0.36f, 0.18f, 0.08f);
            cv.Fill(p => Box(p, c, half, r), Rgb(0.27f, 0.12f, 0.04f));
            cv.Fill(p => Box(p, c, half - new Vector2(3, 3), r - 3), p =>
                Shade(rim, Mathf.Lerp(0.85f, 1.1f, Mathf.InverseLerp(0, hgt, p.y))));
            cv.Fill(p => Box(p, c, half - new Vector2(9, 9), r - 9), p =>
            {
                float g = Grain(p, 7f);
                float top = Mathf.InverseLerp(0, hgt, p.y);
                return Shade(dark, 0.85f + g * 0.25f + top * 0.25f);
            });
            cv.Fill(p => Mathf.Max(Box(p, c, half - new Vector2(13, 13), r - 13), -(p.y - hgt * 0.62f)), Rgb(1f, 0.9f, 0.75f, 0.12f), 2f);
            return cv;
        }

        static Canvas DrawField(int s)
        {
            var cv = new Canvas(s, s);
            float h = s * 0.5f;
            var c = new Vector2(h, h);
            cv.Fill(p => Box(p, c, new Vector2(h - 1, h - 1), 26f), Rgb(0.55f, 0.33f, 0.14f));
            cv.Fill(p => Box(p, c, new Vector2(h - 5, h - 5), 22f), p =>
            {
                float d = s - 6 - p.y;    // distance from the top inside edge
                float shadow = Mathf.Lerp(0.86f, 1f, Mathf.Clamp01(d / 12f));
                return Shade(Rgb(1f, 0.96f, 0.87f), shadow);
            });
            return cv;
        }

        static Canvas DrawSwatch(int s)
        {
            var cv = new Canvas(s, s);
            float h = s * 0.5f;
            var c = new Vector2(h, h);
            cv.Fill(p => Box(p, c, new Vector2(h - 1, h - 1), 14f), Rgb(0.9f, 0.9f, 0.9f));
            cv.Fill(p => Mathf.Max(Box(p, c, new Vector2(h - 6, h - 6), 9f), -(p.y - s * 0.66f)), Rgb(1f, 1f, 1f, 0.45f), 2f);
            return cv;
        }

        static Canvas DrawShadow(int s)
        {
            var cv = new Canvas(s, s);
            float h = s * 0.5f;
            var c = new Vector2(h, h);
            cv.Fill(p => Box(p, c, new Vector2(h - 30, h - 30), 30f), p =>
            {
                float d = Box(p, c, new Vector2(h - 30, h - 30), 30f);
                float t = Mathf.Clamp01((d + 26f) / 52f);
                float a = 1f - t * t * (3f - 2f * t);
                return Rgb(0f, 0f, 0f, a * 0.55f);
            }, 60f);
            return cv;
        }

        // ------------------------------------------------------------------ icons

        static Canvas DrawIcon(string name)
        {
            var cv = new Canvas(128, 128);
            Func<Vector2, float> sd;
            Color fill = Color.white, outline = Rgb(0.18f, 0.08f, 0.03f, 0.45f);
            float outlineWidth = 3f;

            switch (name)
            {
                case IconPlay:
                    sd = p => Poly(p, new[] { new Vector2(42, 26), new Vector2(42, 102), new Vector2(104, 64) }) - 4f;
                    break;
                case IconPad:
                    sd = p =>
                    {
                        float body = Mathf.Min(Box(p, new Vector2(64, 70), new Vector2(50, 24), 22f),
                            Mathf.Min(Circle(p, new Vector2(34, 48), 19f), Circle(p, new Vector2(94, 48), 19f)));
                        float dpad = Mathf.Min(Box(p, new Vector2(38, 68), new Vector2(13, 4.5f), 2f), Box(p, new Vector2(38, 68), new Vector2(4.5f, 13), 2f));
                        float btn = Mathf.Min(Mathf.Min(Circle(p, new Vector2(86, 76), 5.5f), Circle(p, new Vector2(98, 66), 5.5f)),
                            Mathf.Min(Circle(p, new Vector2(86, 58), 5.5f), Circle(p, new Vector2(74, 66), 5.5f)));
                        return Mathf.Max(body, -Mathf.Min(dpad, btn));
                    };
                    break;
                case IconTicket:
                    fill = Rgb(1f, 0.80f, 0.25f);
                    outline = Rgb(0.55f, 0.28f, 0.05f);
                    outlineWidth = 4f;
                    sd = p =>
                    {
                        var q = Rot(p, new Vector2(64, 64), 18f);
                        float t = Box(q, new Vector2(64, 64), new Vector2(50, 30), 7f);
                        float notch = Mathf.Min(Circle(q, new Vector2(14, 64), 10f), Circle(q, new Vector2(114, 64), 10f));
                        return Mathf.Max(t, -notch);
                    };
                    break;
                case IconGear:
                    sd = p =>
                    {
                        var c = new Vector2(64, 64);
                        float g = Circle(p, c, 34f);
                        for (int i = 0; i < 8; i++)
                        {
                            var q = Rot(p, c, i * 45f);
                            g = Mathf.Min(g, Box(q, new Vector2(64, 104), new Vector2(10, 12), 3f));
                        }
                        return Mathf.Max(g, -Circle(p, c, 14f));
                    };
                    break;
                case IconDoor:
                    sd = p =>
                    {
                        float frame = Mathf.Max(Box(p, new Vector2(64, 62), new Vector2(34, 48), 5f), -Box(p, new Vector2(64, 58), new Vector2(25, 41), 2f));
                        float leaf = Poly(p, new[] { new Vector2(40, 18), new Vector2(40, 100), new Vector2(76, 110), new Vector2(76, 8) }) - 1f;
                        float knob = Circle(p, new Vector2(68, 58), 5f);
                        return Mathf.Max(Mathf.Min(frame, leaf), -knob);
                    };
                    break;
                case IconCoin:
                    return DrawCoin(cv);
                case IconCar:
                    sd = p =>
                    {
                        float body = Box(p, new Vector2(64, 56), new Vector2(52, 17), 10f);
                        float cabin = Poly(p, new[] { new Vector2(30, 70), new Vector2(44, 96), new Vector2(86, 96), new Vector2(100, 70) }) - 3f;
                        float win = Mathf.Min(
                            Poly(p, new[] { new Vector2(40, 74), new Vector2(49, 90), new Vector2(62, 90), new Vector2(62, 74) }),
                            Poly(p, new[] { new Vector2(68, 74), new Vector2(68, 90), new Vector2(82, 90), new Vector2(92, 74) }));
                        float car = Mathf.Max(Mathf.Min(body, cabin), -win);
                        float wheels = Mathf.Min(Circle(p, new Vector2(38, 38), 14f), Circle(p, new Vector2(90, 38), 14f));
                        float gap = Mathf.Min(Circle(p, new Vector2(38, 38), 19f), Circle(p, new Vector2(90, 38), 19f));
                        float hub = Mathf.Min(Circle(p, new Vector2(38, 38), 5f), Circle(p, new Vector2(90, 38), 5f));
                        return Mathf.Min(Mathf.Max(car, -gap), Mathf.Max(wheels, -hub));
                    };
                    break;
                case IconBack:
                    sd = p => Mathf.Min(Box(p, new Vector2(76, 64), new Vector2(32, 13), 7f),
                        Poly(p, new[] { new Vector2(14, 64), new Vector2(58, 106), new Vector2(58, 22) }) - 5f);
                    break;
                case IconHanger:
                    sd = p =>
                    {
                        float tri = Mathf.Min(Mathf.Min(Seg(p, new Vector2(64, 78), new Vector2(16, 40), 6f),
                            Seg(p, new Vector2(64, 78), new Vector2(112, 40), 6f)), Seg(p, new Vector2(16, 40), new Vector2(112, 40), 6f));
                        float neck = Seg(p, new Vector2(64, 78), new Vector2(64, 86), 6f);
                        var hc = new Vector2(64, 98);
                        float ring = Mathf.Abs((p - hc).magnitude - 12f) - 6f;
                        bool keep = p.y > hc.y || p.x > hc.x;
                        float hook = keep ? ring : 999f;
                        return Mathf.Min(tri, Mathf.Min(neck, hook));
                    };
                    break;
                case IconLeft:
                    sd = p => Mathf.Min(Seg(p, new Vector2(80, 100), new Vector2(42, 64), 12f), Seg(p, new Vector2(42, 64), new Vector2(80, 28), 12f));
                    break;
                case IconRight:
                    sd = p => Mathf.Min(Seg(p, new Vector2(48, 100), new Vector2(86, 64), 12f), Seg(p, new Vector2(86, 64), new Vector2(48, 28), 12f));
                    break;
                case IconTomato:
                    return DrawTomato(cv);
                case IconHome:
                    sd = p =>
                    {
                        float roof = Poly(p, new[] { new Vector2(14, 62), new Vector2(64, 108), new Vector2(114, 62) }) - 4f;
                        float body = Box(p, new Vector2(64, 40), new Vector2(36, 30), 4f);
                        float chimney = Box(p, new Vector2(92, 92), new Vector2(7, 13), 2f);
                        float door = Box(p, new Vector2(64, 26), new Vector2(11, 17), 4f);
                        return Mathf.Max(Mathf.Min(Mathf.Min(roof, body), chimney), -door);
                    };
                    break;
                case IconUser:
                    sd = p => Mathf.Min(Circle(p, new Vector2(64, 88), 22f),
                        Mathf.Max(Box(p, new Vector2(64, 30), new Vector2(42, 32), 30f), p.y - 58f));
                    break;
                case IconStar:
                    fill = Rgb(1f, 0.82f, 0.22f);
                    outline = Rgb(0.55f, 0.28f, 0.05f);
                    outlineWidth = 4f;
                    sd = p =>
                    {
                        var v = new Vector2[10];
                        for (int i = 0; i < 10; i++)
                        {
                            float a = (90f + i * 36f) * Mathf.Deg2Rad, r = i % 2 == 0 ? 54f : 24f;
                            v[i] = new Vector2(64 + Mathf.Cos(a) * r, 62 + Mathf.Sin(a) * r);
                        }
                        return Poly(p, v) - 3f;
                    };
                    break;
                default:
                    sd = p => Circle(p, new Vector2(64, 64), 40f);
                    break;
            }

            // soft drop shadow, outline, fill
            cv.Fill(p => sd(p + new Vector2(0, 5)) - outlineWidth, Rgb(0f, 0f, 0f, 0.30f), 4f);
            cv.Fill(p => sd(p) - outlineWidth, outline);
            cv.Fill(sd, fill);
            return cv;
        }

        static Canvas DrawCoin(Canvas cv)
        {
            var c = new Vector2(64, 64);
            cv.Fill(p => Circle(p + new Vector2(0, 5), c, 54f), Rgb(0f, 0f, 0f, 0.3f), 4f);
            cv.Fill(p => Circle(p, c, 54f), Rgb(0.62f, 0.36f, 0.03f));
            cv.Fill(p => Circle(p, c, 49f), p => Color.Lerp(Rgb(0.96f, 0.62f, 0.08f), Rgb(1f, 0.86f, 0.30f), Mathf.InverseLerp(20, 110, p.y)));
            cv.Fill(p => Mathf.Abs(Circle(p, c, 36f)) - 2.5f, Rgb(0.78f, 0.47f, 0.05f));
            // "$": an S made of two arcs and a bar
            Func<Vector2, float> dollar = p =>
            {
                float top = Mathf.Abs((p - new Vector2(64, 74)).magnitude - 10f) - 4.5f;
                if (!(p.x < 64 || p.y > 80)) top = 999f;
                float bot = Mathf.Abs((p - new Vector2(64, 54)).magnitude - 10f) - 4.5f;
                if (!(p.x > 64 || p.y < 48)) bot = 999f;
                float bar = Box(p, new Vector2(64, 64), new Vector2(3f, 30f), 1.5f);
                float tips = Mathf.Min(Seg(p, new Vector2(64, 84), new Vector2(74, 84), 4.5f), Seg(p, new Vector2(54, 44), new Vector2(64, 44), 4.5f));
                return Mathf.Min(Mathf.Min(top, bot), Mathf.Min(bar, tips));
            };
            cv.Fill(p => dollar(p + new Vector2(0, 2)), Rgb(0.62f, 0.36f, 0.03f, 0.8f));
            cv.Fill(dollar, Rgb(1f, 0.95f, 0.70f));
            cv.Fill(p => Mathf.Max(Circle(p, c, 44f), -Circle(p, c + new Vector2(8, -8), 44f)), Rgb(1f, 1f, 1f, 0.35f), 2f);
            return cv;
        }

        static Canvas DrawTomato(Canvas cv)
        {
            var c = new Vector2(64, 56);
            Func<Vector2, float> body = p =>
            {
                var q = new Vector2((p.x - c.x) / 1.08f + c.x, p.y);
                return Circle(q, c, 46f);
            };
            cv.Fill(p => body(p + new Vector2(0, 5)) - 3f, Rgb(0f, 0f, 0f, 0.3f), 4f);
            cv.Fill(p => body(p) - 3f, Rgb(0.45f, 0.05f, 0.03f));
            cv.Fill(body, p =>
            {
                float t = Mathf.InverseLerp(10, 102, p.y);
                float side = Mathf.Abs(p.x - 64f) / 50f;
                return Color.Lerp(Rgb(0.72f, 0.06f, 0.04f), Rgb(0.98f, 0.24f, 0.14f), t * (1f - side * 0.4f));
            });
            cv.Fill(p => Box(Rot(p, new Vector2(42, 78), -35f), new Vector2(42, 78), new Vector2(13, 7), 7f), Rgb(1f, 1f, 1f, 0.75f), 2f);
            // leaf star + stem
            Func<Vector2, float> leaf = p =>
            {
                var v = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = (90f + i * 36f) * Mathf.Deg2Rad, r = i % 2 == 0 ? 30f : 10f;
                    v[i] = new Vector2(64 + Mathf.Cos(a) * r * 1.2f, 100 + Mathf.Sin(a) * r * 0.55f);
                }
                return Mathf.Min(Poly(p, v), Seg(p, new Vector2(64, 100), new Vector2(68, 120), 4f));
            };
            cv.Fill(p => leaf(p) - 3f, Rgb(0.08f, 0.25f, 0.05f));
            cv.Fill(leaf, Rgb(0.30f, 0.66f, 0.18f));
            return cv;
        }

#if !ART_TEST
        // ------------------------------------------------------------------ sprites

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>
        /// The sprite for a piece of menu art. In edit mode this is the PNG asset (written on first use);
        /// in a build the baked scenes already reference the PNGs, so this only draws a fallback.
        /// </summary>
        public static Sprite Get(string name)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                var asset = Asset(name);
                if (asset != null) return asset;
            }
#endif
            if (cache.TryGetValue(name, out var s) && s != null) return s;
            var cv = Draw(name, out var border);
            var tex = new Texture2D(cv.W, cv.H, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(cv.Px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, cv.W, cv.H), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            s.name = name;
            cache[name] = s;
            return s;
        }

#if UNITY_EDITOR
        /// <summary>Writes every menu sprite PNG that doesn't exist yet (existing PNGs, including your edits, are kept).</summary>
        public static void EnsureAll()
        {
            foreach (var n in All) Asset(n);
        }

        static Sprite Asset(string name)
        {
            string path = Folder + "/" + name + ".png";
            if (!System.IO.File.Exists(path))
            {
                System.IO.Directory.CreateDirectory(Folder);
                var cv = Draw(name, out var border);
                var tex = new Texture2D(cv.W, cv.H, TextureFormat.RGBA32, false);
                tex.SetPixels(cv.Px);
                tex.Apply();
                System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                if (AssetImporter.GetAtPath(path) is TextureImporter imp)
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.spriteBorder = border;
                    imp.mipmapEnabled = false;
                    imp.alphaIsTransparency = true;
                    imp.wrapMode = TextureWrapMode.Clamp;
                    imp.textureCompression = TextureImporterCompression.Uncompressed;
                    var settings = new TextureImporterSettings();
                    imp.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    imp.SetTextureSettings(settings);
                    imp.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
#endif
#endif
    }
}
