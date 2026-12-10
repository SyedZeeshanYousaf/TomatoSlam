using UnityEngine;
using UnityEngine.Rendering;

namespace TomatoSlam
{
    /// <summary>
    /// A paint layer over the street. Every tomato that misses and lands on the ground stains it,
    /// and the juice slowly seeps outwards, so the plaza gets redder the more tomatoes miss
    /// and the longer the match runs.
    /// Coverage (0..1) = how much of the street is red, for the HUD.
    /// </summary>
    [DisallowMultipleComponent]
    public class GroundPaint : MonoBehaviour
    {
        public static GroundPaint Instance { get; private set; }

        [Header("Area (centred on this object, world X/Z)")]
        [SerializeField] Vector2 areaSize = new Vector2(64f, 90f);
        [Tooltip("Ground surface height. Hits higher than this + tolerance (crates, roofs) are not painted.")]
        [SerializeField] float groundHeight = 0f;
        [SerializeField] float heightTolerance = 0.2f;
        [Tooltip("Paint resolution. 8 = one pixel per 12.5 cm.")]
        [SerializeField, Range(2, 16)] int texelsPerMeter = 8;
        [SerializeField] Material paintMaterial;

        [Header("Each missed tomato")]
        [Tooltip("Splat radius in metres (random between x and y).")]
        [SerializeField] Vector2 splatRadius = new Vector2(0.45f, 0.85f);
        [Tooltip("How red one splat makes the ground (0..1). Lower = needs more misses to fully cover.")]
        [SerializeField, Range(0.05f, 1f)] float splatStrength = 0.8f;
        [Tooltip("Small juice drops thrown around each splat.")]
        [SerializeField, Range(0, 12)] int droplets = 5;
        [SerializeField, Range(0.3f, 1f)] float maxOpacity = 0.92f;

        [Header("Seeping over time")]
        [Tooltip("Seconds between seep steps. Lower = juice spreads faster.")]
        [SerializeField, Range(0.1f, 5f)] float seepInterval = 0.5f;
        [Tooltip("How much a pixel takes from its red neighbours each step.")]
        [SerializeField, Range(0f, 1f)] float seepAmount = 0.3f;
        [Tooltip("How far the juice can creep. Closer to 1 = puddles grow bigger.")]
        [SerializeField, Range(0.5f, 0.99f)] float seepFalloff = 0.93f;

        [Header("Tomato pool look (fresh juice with bubbles on every ground hit)")]
        [SerializeField] bool showPools = true;
        [Tooltip("Detail of each pool texture (pixels).")]
        [SerializeField, Range(64, 512)] int poolTextureSize = 256;
        [Tooltip("Different random pool shapes generated at start.")]
        [SerializeField, Range(1, 8)] int poolVariants = 5;
        [Tooltip("Bubbles per pool (most sit around the rim).")]
        [SerializeField, Range(0, 400)] int bubbles = 220;
        [SerializeField] Color juiceDeep = new Color(0.70f, 0.04f, 0.02f);
        [SerializeField] Color juiceLight = new Color(0.96f, 0.20f, 0.05f);
        [SerializeField] Color bubbleColor = new Color(1f, 0.42f, 0.20f);
        [Tooltip("Gloss. 1 = mirror-wet.")]
        [SerializeField, Range(0f, 1f)] float wetness = 0.93f;
        [Tooltip("How 3D the bubbles look.")]
        [SerializeField, Range(0f, 4f)] float bumpStrength = 1.3f;
        [Tooltip("Seconds a fresh bubbly pool stays before settling into the red stain.")]
        [SerializeField] float poolLifetime = 30f;
        [Tooltip("Seconds of the fade at the end of the lifetime (bubbles popping).")]
        [SerializeField] float poolFade = 12f;
        [SerializeField, Range(10, 400)] int maxPools = 150;

        [Header("Rounds")]
        [Tooltip("On: the street keeps getting redder all match. Off: it is washed clean every round.")]
        [SerializeField] bool keepBetweenRounds = true;

        [Tooltip("A pixel counts as 'red' for the coverage % above this amount.")]
        [SerializeField, Range(0.05f, 0.95f)] float coverageThreshold = 0.35f;

        public bool KeepBetweenRounds => keepBetweenRounds;
        /// <summary>0..1 share of the street that is red.</summary>
        public float Coverage => texCount == 0 ? 0f : (float)coveredCount / texCount;
        public int SplatCount { get; private set; }

        Texture2D texture;
        Color32[] pixels;
        float[] amount;
        float[] scratch;
        byte[] tone;
        int width, height, texCount, coveredCount;
        Vector2 min;
        Material runtimeMaterial;
        float seepTimer;
        bool dirty;

        class Pool
        {
            public Transform T;
            public InstancedMember Draw;
            public Vector3 Scale;
            public float Born;
            public float Shown;
        }

        Material[] poolMats;
        Transform poolRoot;
        readonly System.Collections.Generic.List<Pool> pools = new System.Collections.Generic.List<Pool>();
        readonly System.Collections.Generic.Stack<Pool> freePools = new System.Collections.Generic.Stack<Pool>();
        Mesh quadMesh;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // painted bounds (pixel space), -1 = nothing painted yet
        int rx0 = -1, ry0, rx1, ry1;

        public void Configure(Vector2 size, Material material)
        {
            areaSize = size;
            paintMaterial = material;
        }

        void Awake()
        {
            Instance = this;

            width = Mathf.Max(8, Mathf.RoundToInt(areaSize.x * texelsPerMeter));
            height = Mathf.Max(8, Mathf.RoundToInt(areaSize.y * texelsPerMeter));
            texCount = width * height;
            Vector3 c = transform.position;
            min = new Vector2(c.x - areaSize.x * 0.5f, c.z - areaSize.y * 0.5f);

            pixels = new Color32[texCount];
            amount = new float[texCount];
            scratch = new float[texCount];
            tone = new byte[texCount];

            // Blotchy tone so the red isn't flat.
            float seed = Random.value * 100f;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float n = Mathf.PerlinNoise(seed + x * 0.11f, seed + y * 0.11f) * 0.7f
                          + Mathf.PerlinNoise(seed + x * 0.43f, seed - y * 0.43f) * 0.3f;
                tone[y * width + x] = (byte)Mathf.RoundToInt(Mathf.Lerp(190f, 255f, n));
            }

            texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "GroundPaint",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false);

            BuildQuad();
            if (showPools) BuildPoolMaterials();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (texture != null) Destroy(texture);
            if (runtimeMaterial != null) Destroy(runtimeMaterial);
            if (poolMats != null)
                foreach (var m in poolMats)
                {
                    if (m == null) continue;
                    Destroy(m.GetTexture("_BaseMap"));
                    Destroy(m.GetTexture("_BumpMap"));
                    Destroy(m);
                }
        }

        void BuildQuad()
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "PaintLayer";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            quad.transform.position = new Vector3(transform.position.x, groundHeight + 0.008f, transform.position.z);
            quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // faces up, UV v runs along +Z
            quad.transform.localScale = new Vector3(areaSize.x, areaSize.y, 1f);

            runtimeMaterial = new Material(paintMaterial != null ? paintMaterial : CreateFallbackMaterial());
            runtimeMaterial.SetTexture("_BaseMap", texture);
            runtimeMaterial.mainTexture = texture;

            var r = quad.GetComponent<Renderer>();
            r.sharedMaterial = runtimeMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        static Material CreateFallbackMaterial()
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            MakeTransparent(mat);
            mat.SetColor("_BaseColor", new Color(0.62f, 0.07f, 0.04f));
            mat.SetFloat("_Smoothness", 0.75f);
            return mat;
        }

        /// <summary>URP Lit alpha-blended setup (also used by the editor builder).</summary>
        public static void MakeTransparent(Material mat)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        // ------------------------------------------------------------------ painting

        /// <summary>Stain the street at a world point. Returns false if the point isn't on the painted street.</summary>
        public bool Paint(Vector3 worldPoint)
        {
            if (Mathf.Abs(worldPoint.y - groundHeight) > heightTolerance) return false;
            float px = (worldPoint.x - min.x) * texelsPerMeter;
            float py = (worldPoint.z - min.y) * texelsPerMeter;
            if (px < 0f || py < 0f || px >= width || py >= height) return false;

            float radius = Random.Range(splatRadius.x, splatRadius.y) * texelsPerMeter;
            Stamp(px, py, radius, splatStrength, true);

            for (int i = 0; i < droplets; i++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = radius * Random.Range(1.05f, 1.9f);
                float r = Random.Range(0.07f, 0.17f) * texelsPerMeter;
                Stamp(px + Mathf.Cos(ang) * dist, py + Mathf.Sin(ang) * dist, Mathf.Max(0.8f, r), splatStrength * 0.9f, false);
            }

            if (showPools && poolMats != null) SpawnPool(worldPoint, radius / texelsPerMeter);

            SplatCount++;
            return true;
        }

        void Stamp(float cx, float cy, float radius, float strength, bool ragged)
        {
            float reach = radius * (ragged ? 1.4f : 1.05f);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - reach));
            int x1 = Mathf.Min(width - 1, Mathf.CeilToInt(cx + reach));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - reach));
            int y1 = Mathf.Min(height - 1, Mathf.CeilToInt(cy + reach));
            if (x0 > x1 || y0 > y1) return;

            float p1 = Random.Range(0f, 6.28f), p2 = Random.Range(0f, 6.28f);
            int k1 = Random.Range(3, 6), k2 = Random.Range(6, 10);
            float stretch = Random.Range(0.75f, 1f);

            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - cx, dy = (y + 0.5f - cy) / stretch;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float edge = radius;
                if (ragged)
                {
                    float ang = Mathf.Atan2(dy, dx);
                    edge *= 1f + 0.22f * Mathf.Sin(k1 * ang + p1) + 0.1f * Mathf.Sin(k2 * ang + p2);
                }
                float t = d / Mathf.Max(0.001f, edge);
                if (t >= 1f) continue;
                float s = strength * (1f - Mathf.SmoothStep(0.55f, 1f, t));
                int i = y * width + x;
                SetAmount(i, 1f - (1f - amount[i]) * (1f - s));
            }

            GrowRect(x0, y0, x1, y1);
            dirty = true;
        }

        void SetAmount(int i, float value)
        {
            float old = amount[i];
            if (Mathf.Abs(value - old) < 0.0005f) return;
            if (old < coverageThreshold && value >= coverageThreshold) coveredCount++;
            else if (old >= coverageThreshold && value < coverageThreshold) coveredCount--;
            amount[i] = value;

            float a = value;
            float shade = tone[i] / 255f * (1f - 0.3f * a); // thicker = darker, wetter
            byte v = (byte)Mathf.RoundToInt(255f * shade);
            pixels[i] = new Color32(v, v, v, (byte)Mathf.RoundToInt(255f * a * maxOpacity));
        }

        void GrowRect(int x0, int y0, int x1, int y1)
        {
            if (rx0 < 0) { rx0 = x0; ry0 = y0; rx1 = x1; ry1 = y1; return; }
            rx0 = Mathf.Min(rx0, x0); ry0 = Mathf.Min(ry0, y0);
            rx1 = Mathf.Max(rx1, x1); ry1 = Mathf.Max(ry1, y1);
        }

        // ------------------------------------------------------------------ seeping

        void Update()
        {
            if (rx0 >= 0 && seepAmount > 0f)
            {
                seepTimer += Time.deltaTime;
                if (seepTimer >= seepInterval)
                {
                    seepTimer = 0f;
                    Seep();
                }
            }

            if (pools.Count > 0) UpdatePools();

            if (dirty)
            {
                texture.SetPixels32(pixels);
                texture.Apply(false);
                dirty = false;
            }
        }

        void Seep()
        {
            int x0 = Mathf.Max(0, rx0 - 1), x1 = Mathf.Min(width - 1, rx1 + 1);
            int y0 = Mathf.Max(0, ry0 - 1), y1 = Mathf.Min(height - 1, ry1 + 1);

            bool changed = false;
            for (int y = y0; y <= y1; y++)
            {
                int row = y * width;
                for (int x = x0; x <= x1; x++)
                {
                    int i = row + x;
                    float l = x > 0 ? amount[i - 1] : 0f;
                    float r = x < width - 1 ? amount[i + 1] : 0f;
                    float d = y > 0 ? amount[i - width] : 0f;
                    float u = y < height - 1 ? amount[i + width] : 0f;
                    float target = (l + r + d + u) * 0.25f * seepFalloff;
                    float c = amount[i];
                    scratch[i] = target > c ? c + (target - c) * seepAmount : c;
                }
            }

            for (int y = y0; y <= y1; y++)
            {
                int row = y * width;
                for (int x = x0; x <= x1; x++)
                {
                    int i = row + x;
                    if (scratch[i] - amount[i] > 0.002f) { SetAmount(i, scratch[i]); changed = true; }
                }
            }

            if (changed)
            {
                GrowRect(x0, y0, x1, y1);
                dirty = true;
            }
        }

        /// <summary>Wash the street clean.</summary>
        public void Clear()
        {
            System.Array.Clear(amount, 0, amount.Length);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);
            coveredCount = 0;
            for (int i = pools.Count - 1; i >= 0; i--) RecyclePool(i);
            SplatCount = 0;
            rx0 = -1;
            dirty = true;
        }

        // ------------------------------------------------------------------ bubbly pools

        void SpawnPool(Vector3 point, float radiusMeters)
        {
            Pool p;
            if (pools.Count >= maxPools)
            {
                p = pools[0];
                pools.RemoveAt(0);
            }
            else if (freePools.Count > 0)
            {
                p = freePools.Pop();
            }
            else
            {
                if (poolRoot == null) poolRoot = new GameObject("TomatoPools").transform;
                if (quadMesh == null)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    quadMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                    Destroy(tmp);
                }
                var go = new GameObject("TomatoPool");
                go.transform.SetParent(poolRoot, false);
                // No renderer: every pool of a variant is drawn in one instanced draw call.
                p = new Pool { T = go.transform, Draw = go.AddComponent<InstancedMember>() };
            }

            p.T.gameObject.SetActive(true);
            p.Draw.Set(quadMesh, poolMats[Random.Range(0, poolMats.Length)], false);
            float size = radiusMeters * 2f / 0.8f * Random.Range(0.95f, 1.15f);
            // Slight height step so newer pools sit on top of older ones.
            float lift = 0.012f + (pools.Count % 40) * 0.0004f;
            p.T.SetPositionAndRotation(new Vector3(point.x, groundHeight + lift, point.z),
                Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
            p.Scale = new Vector3(size, size * Random.Range(0.85f, 1f), 1f);
            p.Born = Time.time;
            p.Shown = -1f;
            SetPoolAlpha(p, 1f);
            pools.Add(p);
        }

        void UpdatePools()
        {
            float fadeStart = Mathf.Max(0f, poolLifetime - poolFade);
            for (int i = pools.Count - 1; i >= 0; i--)
            {
                var p = pools[i];
                float age = Time.time - p.Born;
                float a = 1f - Mathf.Clamp01((age - fadeStart) / Mathf.Max(0.01f, poolFade));
                if (a <= 0f) { RecyclePool(i); continue; }
                if (Mathf.Abs(a - p.Shown) > 0.01f) SetPoolAlpha(p, a);
            }
        }

        /// <summary>Fading = the bubbly pool shrinks back into the red stain underneath (keeps instancing intact).</summary>
        void SetPoolAlpha(Pool p, float a)
        {
            p.Shown = a;
            float s = Mathf.SmoothStep(0f, 1f, a);
            p.T.localScale = new Vector3(p.Scale.x * s, p.Scale.y * s, 1f);
        }

        void RecyclePool(int index)
        {
            var p = pools[index];
            pools.RemoveAt(index);
            p.T.gameObject.SetActive(false);
            freePools.Push(p);
        }

        void BuildPoolMaterials()
        {
            Material template = paintMaterial != null ? paintMaterial : CreateFallbackMaterial();
            poolMats = new Material[Mathf.Max(1, poolVariants)];
            for (int v = 0; v < poolMats.Length; v++)
            {
                GeneratePoolTextures(poolTextureSize, out Texture2D color, out Texture2D normal);
                var m = new Material(template) { name = $"TomatoPool_{v}" };
                MakeTransparent(m);
                m.SetTexture("_BaseMap", color);
                m.mainTexture = color;
                m.SetColor(BaseColorId, Color.white);
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", wetness);
                m.renderQueue = (int)RenderQueue.Transparent + 1; // always above the stain layer
                m.enableInstancing = true;
                poolMats[v] = m;
            }
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Procedural tomato-juice pool: glossy wobbly puddle, bubble ring at the rim, a few drops outside.</summary>
        void GeneratePoolTextures(int n, out Texture2D colorTex, out Texture2D normalTex)
        {
            var hgt = new float[n * n];
            var col = new Color[n * n];
            const float R = 0.40f; // pool radius in UV (quad spans 0..1)
            float p1 = Random.value * 6.28f, p2 = Random.value * 6.28f, p3 = Random.value * 6.28f;
            float seed = Random.value * 100f;

            // 1) puddle body
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n - 0.5f;
                float r = Mathf.Sqrt(u * u + v * v);
                float ang = Mathf.Atan2(v, u);
                float edge = R * (1f + 0.07f * Mathf.Sin(3f * ang + p1) + 0.04f * Mathf.Sin(7f * ang + p2) + 0.02f * Mathf.Sin(13f * ang + p3));
                float t = r / edge;
                float body = 1f - Smooth(0.9f, 1f, t);
                float noise = Mathf.PerlinNoise(seed + x * 0.035f, seed + y * 0.035f);
                // thick deep red in the middle, brighter orange-red film towards the rim
                Color c = Color.Lerp(juiceDeep, juiceLight, Mathf.Clamp01(noise * 0.7f + Smooth(0.5f, 1f, t) * 0.45f));
                c.a = body;
                col[y * n + x] = c;
                hgt[y * n + x] = (1f - Smooth(0.78f, 1f, t)) * 2.2f; // rounded liquid edge (in pixels)
            }

            // 2) bubbles: mostly a foamy ring at the rim, some inside, a few loose drops outside
            int total = bubbles;
            for (int i = 0; i < total + 10; i++)
            {
                bool drop = i >= total;
                float roll = Random.value;
                float dist, size;
                if (drop) { dist = Random.Range(1.08f, 1.22f); size = Random.Range(0.008f, 0.018f); }
                else if (roll < 0.8f) { dist = Random.Range(0.66f, 1.02f); size = Random.Range(0.006f, 0.020f); }
                else { dist = Random.Range(0.05f, 0.64f); size = Random.Range(0.004f, 0.012f); }

                float a = Random.Range(0f, Mathf.PI * 2f);
                float cx = (0.5f + Mathf.Cos(a) * dist * R) * n;
                float cy = (0.5f + Mathf.Sin(a) * dist * R) * n;
                float br = Mathf.Max(1.2f, size * n);

                int x0 = Mathf.Max(0, (int)(cx - br - 1)), x1 = Mathf.Min(n - 1, (int)(cx + br + 1));
                int y0 = Mathf.Max(0, (int)(cy - br - 1)), y1 = Mathf.Min(n - 1, (int)(cy + br + 1));
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / br;
                    if (d >= 1f) continue;
                    int k = y * n + x;
                    float dome = Mathf.Sqrt(1f - d * d);
                    hgt[k] = Mathf.Max(hgt[k], (drop ? 0f : hgt[k] * 0.5f) + dome * br * 0.45f);

                    // light orange bubble with a darker red rim
                    float rim = Smooth(0.6f, 1f, d);
                    Color bc = Color.Lerp(bubbleColor, juiceDeep, rim * 0.7f);
                    bc = Color.Lerp(col[k], bc, drop ? 1f : 0.7f);
                    bc.a = Mathf.Max(col[k].a, 1f - Smooth(0.85f, 1f, d));
                    col[k] = bc;
                }
            }

            // 3) normal map from the height field (encoded so both RGB and AG normal unpacking work)
            var nrm = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float hl = hgt[y * n + Mathf.Max(0, x - 1)], hr = hgt[y * n + Mathf.Min(n - 1, x + 1)];
                float hd = hgt[Mathf.Max(0, y - 1) * n + x], hu = hgt[Mathf.Min(n - 1, y + 1) * n + x];
                var nv = new Vector3(-(hr - hl) * 0.5f * bumpStrength, -(hu - hd) * 0.5f * bumpStrength, 1f).normalized;
                byte nx = (byte)Mathf.RoundToInt((nv.x * 0.5f + 0.5f) * 255f);
                byte ny = (byte)Mathf.RoundToInt((nv.y * 0.5f + 0.5f) * 255f);
                byte nz = (byte)Mathf.RoundToInt((nv.z * 0.5f + 0.5f) * 255f);
                nrm[y * n + x] = new Color32(nx, ny, nz, 255);
            }

            colorTex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "TomatoPool", wrapMode = TextureWrapMode.Clamp };
            colorTex.SetPixels(col);
            colorTex.Apply(true, true);

            normalTex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "TomatoPool_N", wrapMode = TextureWrapMode.Clamp };
            normalTex.SetPixels32(nrm);
            normalTex.Apply(true, true);
        }
    }
}
