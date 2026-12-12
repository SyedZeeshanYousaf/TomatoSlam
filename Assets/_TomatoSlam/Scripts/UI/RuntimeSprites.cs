using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// The UI shapes (rounded panel, circle, ring, gold frame, azulejo tile, papel picado flag, ribbon, crown,
    /// medal, gradient, glow, splat). They are real PNG files in Assets/_TomatoSlam/Resources/UISprites,
    /// so you can open and edit them. If one is missing, the editor draws it once and saves it there
    /// (the drawing code below); in a build they are only loaded, never drawn.
    /// </summary>
    public static class RuntimeSprites
    {
        public const string Folder = "Assets/_TomatoSlam/Resources/UISprites";
        const string ResourcesPath = "UISprites/";

        static Sprite rounded, circle, ring, frameBorder, azulejo, papelPicado, ribbon, crown, medal, gradient, softGlow, splat;

        public static Sprite Rounded => Get(ref rounded, "Rounded", () => MakeRounded(64, 18));
        public static Sprite Circle => Get(ref circle, "Circle", () => MakeCircle(128, 0f));
        public static Sprite Ring => Get(ref ring, "Ring", () => MakeCircle(128, 0.8f));

        /// <summary>Double gold line (outer + thin inner) for frames. 9-sliced, tint with Gold.</summary>
        public static Sprite FrameBorder => Get(ref frameBorder, "FrameBorder", () => MakeFrameBorder(64, 18));
        /// <summary>Blue-and-saffron Spanish tile (tileable). Use Image.Type.Tiled.</summary>
        public static Sprite Azulejo => Get(ref azulejo, "Azulejo", () => MakeAzulejo(96));
        /// <summary>Cut-paper fiesta flag (white mask, tint per flag).</summary>
        public static Sprite PapelPicado => Get(ref papelPicado, "PapelPicado", () => MakePapelPicado(96, 112));
        /// <summary>Banner ribbon with notched ends (white mask). 9-sliced horizontally.</summary>
        public static Sprite Ribbon => Get(ref ribbon, "Ribbon", () => MakeRibbon(128, 64));
        public static Sprite Crown => Get(ref crown, "Crown", () => MakeCrown(96));
        /// <summary>Medal disc with a rim (white mask).</summary>
        public static Sprite Medal => Get(ref medal, "Medal", () => MakeMedal(96));
        /// <summary>Vertical white->transparent gradient (tint for sky / glow backgrounds).</summary>
        public static Sprite Gradient => Get(ref gradient, "Gradient", () => MakeGradient(8, 128));
        public static Sprite SoftGlow => Get(ref softGlow, "SoftGlow", () => MakeSoftGlow(128));
        /// <summary>Irregular tomato splat blob (white mask).</summary>
        public static Sprite Splat => Get(ref splat, "Splat", () => MakeSplat(128));

        /// <summary>All shape names (used by the editor to save every PNG at once).</summary>
        public static void EnsureAll()
        {
            Sprite s = Rounded; s = Circle; s = Ring; s = FrameBorder; s = Azulejo; s = PapelPicado;
            s = Ribbon; s = Crown; s = Medal; s = Gradient; s = SoftGlow; s = Splat;
        }

        static Sprite Get(ref Sprite cache, string name, System.Func<Sprite> draw)
        {
#if UNITY_EDITOR
            // In edit mode only a saved asset will do (a drawn-in-memory sprite would be lost when a scene is saved).
            if (cache != null && (Application.isPlaying || UnityEditor.EditorUtility.IsPersistent(cache))) return cache;
#else
            if (cache != null) return cache;
#endif
            cache = Resources.Load<Sprite>(ResourcesPath + name);
#if UNITY_EDITOR
            if (cache == null && !Application.isPlaying) cache = SaveAsset(name, draw());
#endif
            if (cache == null) cache = draw(); // last resort (PNG deleted): draw it so the game still works
            return cache;
        }

#if UNITY_EDITOR
        /// <summary>Writes a drawn sprite to Resources/UISprites/&lt;name&gt;.png with matching import settings.</summary>
        static Sprite SaveAsset(string name, Sprite drawn)
        {
            string path = Folder + "/" + name + ".png";
            if (!System.IO.File.Exists(path))
            {
                System.IO.Directory.CreateDirectory(Folder);
                System.IO.File.WriteAllBytes(path, drawn.texture.EncodeToPNG());
                UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceSynchronousImport);
                if (UnityEditor.AssetImporter.GetAtPath(path) is UnityEditor.TextureImporter imp)
                {
                    imp.textureType = UnityEditor.TextureImporterType.Sprite;
                    imp.spriteImportMode = UnityEditor.SpriteImportMode.Single;
                    imp.mipmapEnabled = false;
                    imp.alphaIsTransparency = true;
                    imp.wrapMode = drawn.texture.wrapMode;
                    imp.filterMode = drawn.texture.filterMode;
                    imp.textureCompression = UnityEditor.TextureImporterCompression.Uncompressed;
                    imp.spritePixelsPerUnit = drawn.pixelsPerUnit;
                    var s = new UnityEditor.TextureImporterSettings();
                    imp.ReadTextureSettings(s);
                    s.spriteMeshType = SpriteMeshType.FullRect;
                    s.spriteAlignment = (int)SpriteAlignment.Custom;
                    s.spritePivot = new Vector2(drawn.pivot.x / drawn.rect.width, drawn.pivot.y / drawn.rect.height);
                    s.spriteBorder = drawn.border;
                    imp.SetTextureSettings(s);
                    imp.SaveAndReimport();
                }
            }
            var saved = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
            return saved != null ? saved : drawn;
        }
#endif

        static Texture2D NewTexture(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
        }

        static Texture2D NewTexture(int size) => NewTexture(size, size);

        static float RoundedRectDistance(float x, float y, float w, float h, float r)
        {
            float cx = Mathf.Clamp(x, r, w - r);
            float cy = Mathf.Clamp(y, r, h - r);
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
            return r - d; // > 0 inside
        }

        static Sprite MakeRounded(int size, int radius)
        {
            var tex = NewTexture(size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = Mathf.Clamp01(RoundedRectDistance(x + 0.5f, y + 0.5f, size, size, radius) + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        static Sprite MakeFrameBorder(int size, int radius)
        {
            var tex = NewTexture(size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = RoundedRectDistance(x + 0.5f, y + 0.5f, size, size, radius); // distance from edge, inward
                float outer = Mathf.Clamp01(d + 0.5f) * Mathf.Clamp01(4.5f - d);       // 0..4 px thick line
                float inner = Mathf.Clamp01(1f - Mathf.Abs(d - 7.5f) / 1.1f);           // thin line at 7.5 px
                float a = Mathf.Max(outer, inner * 0.9f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        static Sprite MakeCircle(int size, float innerFraction)
        {
            var tex = NewTexture(size);
            float r = size * 0.5f;
            Vector2 c = new Vector2(r, r);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                float a = Mathf.Clamp01(r - d);
                if (innerFraction > 0f) a *= Mathf.Clamp01(d - r * innerFraction);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Classic Spanish tile: cream base, cobalt star-flower, saffron centre, quarter circles in corners.</summary>
        static Sprite MakeAzulejo(int size)
        {
            var tex = NewTexture(size);
            tex.wrapMode = TextureWrapMode.Repeat;
            Color cream = new Color(0.97f, 0.92f, 0.80f);
            Color blue = new Color(0.10f, 0.27f, 0.58f);
            Color lightBlue = new Color(0.35f, 0.55f, 0.82f);
            Color saffron = new Color(0.96f, 0.72f, 0.12f);
            float h = size * 0.5f;

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f - h) / h, v = (y + 0.5f - h) / h; // -1..1
                float r = Mathf.Sqrt(u * u + v * v);
                float ang = Mathf.Atan2(v, u);
                Color c = cream;

                // 8-petal flower
                float petal = 0.55f + 0.25f * Mathf.Cos(8f * ang);
                if (r < petal) c = Color.Lerp(blue, lightBlue, Mathf.Clamp01(r / petal) * 0.6f);
                if (r < 0.22f) c = saffron;
                if (r < 0.1f) c = blue;

                // corner quarter-circles (form full circles where 4 tiles meet)
                float cu = 1f - Mathf.Abs(u), cv = 1f - Mathf.Abs(v);
                float cr = Mathf.Sqrt(cu * cu + cv * cv);
                if (cr < 0.42f) c = cr < 0.28f ? saffron : blue;

                // thin border grout
                if (Mathf.Abs(u) > 0.965f || Mathf.Abs(v) > 0.965f) c = Color.Lerp(c, blue, 0.6f);

                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        /// <summary>Papel picado: a paper flag with a scalloped bottom and cut-out pattern.</summary>
        static Sprite MakePapelPicado(int w, int h)
        {
            var tex = NewTexture(w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h; // v=1 top
                // scalloped bottom edge
                float scallop = 0.08f + 0.05f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 5f));
                float a = v > scallop && u > 0.03f && u < 0.97f ? 1f : 0f;
                if (v > 0.93f) a = 0f; // string gap at the top
                // cut-outs: diamond grid + central flower
                float du = Mathf.Abs(((u * 6f) % 1f) - 0.5f), dv = Mathf.Abs(((v * 7f) % 1f) - 0.5f);
                if (v > 0.2f && v < 0.85f && du + dv < 0.16f) a = 0f;
                float cu = u - 0.5f, cv = v - 0.52f;
                float cr = Mathf.Sqrt(cu * cu + cv * cv);
                float ang = Mathf.Atan2(cv, cu);
                if (cr < 0.16f + 0.05f * Mathf.Cos(6f * ang) && cr > 0.05f) a = 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 1f), 100f);
        }

        /// <summary>Ribbon banner: rectangle with V-notched ends. Border = the notch width (9-slice).</summary>
        static Sprite MakeRibbon(int w, int h)
        {
            var tex = NewTexture(w, h);
            int notch = 22;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = Mathf.Abs((y + 0.5f) / h - 0.5f) * 2f; // 0 centre .. 1 edge
                float a = 1f;
                float left = x + 0.5f, right = w - x - 0.5f;
                if (left < notch && left < notch * (1f - v) * 0.9f) a = 0f; // V notch on the left
                if (right < notch && right < notch * (1f - v) * 0.9f) a = 0f;
                // darker fold lines near the ends
                float shade = (left < notch + 3 && left > notch - 1) || (right < notch + 3 && right > notch - 1) ? 0.8f : 1f;
                if (v > 0.86f) shade *= 0.85f;
                tex.SetPixel(x, y, new Color(shade, shade, shade, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(notch + 4, 0, notch + 4, 0));
        }

        static Sprite MakeCrown(int size)
        {
            var tex = NewTexture(size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                float a = 0f;
                if (v > 0.18f && v < 0.38f && u > 0.12f && u < 0.88f) a = 1f;            // band
                // three spikes
                float s = Mathf.Abs(((u - 0.12f) / 0.76f * 2f) % 1f - 0.5f) * 2f;      // 0 at spike centre
                if (u > 0.12f && u < 0.88f && v >= 0.38f && v < 0.38f + 0.42f * (1f - s)) a = 1f;
                // jewels on the tips
                foreach (float jx in new[] { 0.12f, 0.5f, 0.88f })
                    if (Vector2.Distance(new Vector2(u, v), new Vector2(jx, 0.82f)) < 0.07f) a = 1f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeMedal(int size)
        {
            var tex = NewTexture(size);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d);
                float shade = d > r * 0.78f ? 0.75f : (d > r * 0.7f ? 1f : 0.92f);
                // light from top-left
                shade *= 1f + 0.12f * ((r - (x + 0.5f)) + (y + 0.5f - r)) / size;
                tex.SetPixel(x, y, new Color(shade, shade, shade, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeGradient(int w, int h)
        {
            var tex = NewTexture(w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, (y + 0.5f) / h));
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeSoftGlow(int size)
        {
            var tex = NewTexture(size);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01(1f - d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeSplat(int size)
        {
            var tex = NewTexture(size);
            float r = size * 0.5f;
            float p1 = 1.3f, p2 = 4.1f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f - r) / r, v = (y + 0.5f - r) / r;
                float d = Mathf.Sqrt(u * u + v * v);
                float ang = Mathf.Atan2(v, u);
                float edge = 0.62f + 0.12f * Mathf.Sin(5f * ang + p1) + 0.08f * Mathf.Sin(11f * ang + p2);
                float a = Mathf.Clamp01((edge - d) * 30f);
                // a few droplets
                for (int i = 0; i < 6; i++)
                {
                    float da = i * 1.047f + 0.4f;
                    Vector2 dp = new Vector2(Mathf.Cos(da), Mathf.Sin(da)) * (0.82f + 0.08f * (i % 2));
                    if (Vector2.Distance(new Vector2(u, v), dp) < 0.07f + 0.02f * (i % 3)) a = 1f;
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
