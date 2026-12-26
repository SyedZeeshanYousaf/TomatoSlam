using UnityEngine;
using UnityEngine.Rendering;

namespace TomatoSlam
{
    /// <summary>
    /// Each round happens in two phases:
    ///  1. The street surface slowly turns tomato red (faster with every missed tomato).
    ///  2. Once the street is fully red, thick tomato juice starts flooding it, rising with time
    ///     and with every tomato that misses and lands on the ground.
    /// Wading through it slows everyone down (and makes jumping harder).
    /// How deep it gets and how fast it rises is the game's difficulty level.
    /// </summary>
    [DisallowMultipleComponent]
    public class TomatoFlood : MonoBehaviour
    {
        [System.Serializable]
        public class Level
        {
            public string name;
            [Tooltip("Phase 1: seconds of play for the street to turn fully tomato red.")]
            public float reddenSeconds;
            [Tooltip("Deepest the juice gets (m). Capped at knee height (0.44 m).")]
            public float maxDepth;
            [Tooltip("Phase 2: seconds of flooding to reach max depth from time alone.")]
            public float riseSeconds;
            [Tooltip("Extra depth (m) for every missed tomato that lands on the ground.")]
            public float depthPerMiss;
            [Tooltip("Speed multiplier when standing in juice at max depth (1 = no slowdown).")]
            [Range(0.1f, 1f)] public float slowestSpeed;

            [Header("Fighters (every player and bot)")]
            [Tooltip("Walking speed (m/s). 0 = use the fighter prefab's own speed.")]
            public float walkSpeed;
            [Tooltip("Running / sprinting speed (m/s).")]
            public float runSpeed;
            [Tooltip("Chance a throw with an enemy on the crosshair hits (human players). 0.75 = 3 out of 4.")]
            [Range(0f, 1f)] public float crosshairHitChance;
            [Tooltip("Tomatoes every fighter starts each round with, and the most they can carry (carts refill up to this).")]
            public int startTomatoes;
            [Tooltip("Tomatoes a tomato cart gives each time (stand at a cart for the restock time).")]
            public int refillTomatoes;
        }

        /// <summary>The active difficulty's fighter tuning, or null when there's no flood/level set up (use the prefab values).</summary>
        public static Level Tuning => Instance != null && Instance.Current.walkSpeed > 0f ? Instance.Current : null;

        public static TomatoFlood Instance { get; private set; }

        [Header("Difficulty")]
        [Tooltip("On: use the difficulty picked in the main menu. Off: use the one below (for testing).")]
        [SerializeField] bool useMenuDifficulty = true;
        [SerializeField] Difficulty difficulty = Difficulty.Normal;
        [SerializeField] Level[] levels =
        {
            new Level { name = "Easy",    reddenSeconds = 60f, maxDepth = 0.10f, riseSeconds = 90f, depthPerMiss = 0.0015f, slowestSpeed = 0.85f, walkSpeed = 3.45f, runSpeed = 5.25f, crosshairHitChance = 0.75f, startTomatoes = 25, refillTomatoes = 5 },
            new Level { name = "Normal",  reddenSeconds = 40f, maxDepth = 0.22f, riseSeconds = 90f, depthPerMiss = 0.0025f, slowestSpeed = 0.65f, walkSpeed = 3.55f, runSpeed = 5.35f, crosshairHitChance = 0.60f, startTomatoes = 50, refillTomatoes = 10 },
            new Level { name = "Hard",    reddenSeconds = 30f, maxDepth = 0.34f, riseSeconds = 70f, depthPerMiss = 0.0035f, slowestSpeed = 0.45f, walkSpeed = 3.65f, runSpeed = 5.45f, crosshairHitChance = 0.45f, startTomatoes = 75, refillTomatoes = 15 },
            new Level { name = "Extreme", reddenSeconds = 20f, maxDepth = 0.44f, riseSeconds = 50f, depthPerMiss = 0.0050f, slowestSpeed = 0.30f, walkSpeed = 3.75f, runSpeed = 5.55f, crosshairHitChance = 0.30f, startTomatoes = 100, refillTomatoes = 25 },
        };

#if UNITY_EDITOR
        /// <summary>Fills the saved scene's levels with the speed / accuracy table (PhoneBridge "difficulty-tuning").</summary>
        public bool FillFighterTuningInEditor()
        {
            float[] walk = { 3.45f, 3.55f, 3.65f, 3.75f }, run = { 5.25f, 5.35f, 5.45f, 5.55f }, hit = { 0.75f, 0.60f, 0.45f, 0.30f };
            int[] start = { 25, 50, 75, 100 }, refill = { 5, 10, 15, 25 };
            if (levels == null || levels.Length < 4) return false;
            for (int i = 0; i < 4; i++) { levels[i].walkSpeed = walk[i]; levels[i].runSpeed = run[i]; levels[i].crosshairHitChance = hit[i]; levels[i].startTomatoes = start[i]; levels[i].refillTomatoes = refill[i]; }
            UnityEditor.EditorUtility.SetDirty(this);
            return true;
        }
#endif

        [Tooltip("Hard limit for every level: the juice never rises above the fighters' knees (m).")]
        [SerializeField] float kneeHeight = 0.44f;

        [Header("Phase 1: street turns red")]
        [Tooltip("Palette of the merged environment mesh (set by the builder).")]
        [SerializeField] PaletteRenderer streetPalette;
        [Tooltip("Palette slots of the street surface (cobbles, curbs).")]
        [SerializeField] int[] streetSlots = new int[0];
        [Tooltip("Separate ground object (its own material, so its colour can be set by hand). It turns red with the street. Leave empty to use only the palette slots.")]
        [SerializeField] Renderer groundRenderer;
        [SerializeField] Color streetRed = new Color(0.66f, 0.11f, 0.06f);
        [Tooltip("Wet look of the reddened street (smoothness).")]
        [SerializeField, Range(0f, 1f)] float streetRedSmoothness = 0.7f;
        [Tooltip("Extra redness (0..1) for every missed tomato that lands on the ground.")]
        [SerializeField, Range(0f, 0.1f)] float rednessPerMiss = 0.006f;
        [Tooltip("How fast the street is washed clean at the start of a new round (per second).")]
        [SerializeField] float washSpeed = 0.8f;

        [Header("Behaviour")]
        [Tooltip("Max rise speed (m/s) so the level creeps up instead of jumping.")]
        [SerializeField] float riseSpeed = 0.05f;
        [Tooltip("How fast it drains at the start of a new round (m/s).")]
        [SerializeField] float drainSpeed = 0.6f;
        [Tooltip("Jump height multiplier when knee-deep.")]
        [SerializeField, Range(0.2f, 1f)] float deepJump = 0.55f;
        [Tooltip("Depth (m) where the jump penalty is full.")]
        [SerializeField] float jumpPenaltyDepth = 0.44f;

        [Header("Rising")]
        [Tooltip("The juice covers the whole street and only rises upward (Y). It starts at ground level.")]
        [SerializeField] float startHeight = 0f;

        [Header("Area (centred on this object)")]
        [SerializeField] Vector2 areaSize = new Vector2(64f, 90f);
        [SerializeField] float groundHeight = 0f;

        [Header("Look")]
        [SerializeField] Material floodMaterial;
        [Tooltip("Metres covered by one repeat of the juice texture.")]
        [SerializeField] float tileSize = 5f;
        [SerializeField] Vector2 flow = new Vector2(0.02f, 0.035f);
        [SerializeField] Color juiceDeep = new Color(0.62f, 0.04f, 0.02f, 0.9f);
        [SerializeField] Color juiceLight = new Color(0.92f, 0.18f, 0.05f, 0.9f);
        [SerializeField] Color bubbleColor = new Color(1f, 0.42f, 0.2f, 0.97f);
        [SerializeField, Range(0f, 1f)] float wetness = 0.95f;
        [SerializeField, Range(0f, 4f)] float rippleStrength = 1.2f;

        public Difficulty ActiveDifficulty => useMenuDifficulty ? GameSettings.Difficulty : difficulty;
        public Level Current => levels[Mathf.Clamp((int)ActiveDifficulty, 0, levels.Length - 1)];
        /// <summary>Max depth of the active level, never above the knees.</summary>
        public float MaxDepth => Mathf.Min(Current.maxDepth, kneeHeight);
        /// <summary>Current juice depth in metres.</summary>
        public float Depth { get; private set; }
        public float SurfaceHeight => groundHeight + startHeight + Depth;
        /// <summary>0..1 how tomato-red the street surface is (phase 1).</summary>
        public float StreetRedness { get; private set; }
        /// <summary>True once the street is fully red and the juice is rising.</summary>
        public bool Flooding => RemoteControlled ? remoteFlooding : floodElapsed > 0f;

        /// <summary>Online clients: depth and street colour come from the host.</summary>
        public bool RemoteControlled { get; set; }
        float remoteDepth, remoteRedness;
        bool remoteFlooding;

        public void ApplyRemote(float depth, float redness, bool flooding, Difficulty hostDifficulty)
        {
            RemoteControlled = true;
            remoteDepth = depth;
            remoteRedness = redness;
            remoteFlooding = flooding;
            useMenuDifficulty = false;
            difficulty = hostDifficulty;
        }

        Transform surface;
        Material runtimeMaterial;
        Texture2D colorTex, normalTex;
        float elapsed, floodElapsed, shownRedness = -1f;
        int groundMissesAtRoundStart, groundMissesAtFloodStart;
        Color[] streetBase;
        Color groundBase; float groundBaseSmooth;
        MaterialPropertyBlock groundBlock;
        MatchManager match;
        bool subscribed;

        public void Configure(Vector2 size, Material material)
        {
            areaSize = size;
            floodMaterial = material;
        }

        /// <summary>Builder hook: which palette slots are the street surface.</summary>
        public void ConfigureStreet(PaletteRenderer palette, int[] slots)
        {
            streetPalette = palette;
            streetSlots = slots;
        }

        void Awake()
        {
            Instance = this;
            BuildSurface();
            if (streetPalette != null)
            {
                streetBase = new Color[streetSlots.Length];
                for (int i = 0; i < streetSlots.Length; i++) streetBase[i] = streetPalette.GetColor(streetSlots[i]);
            }
            if (groundRenderer != null && groundRenderer.sharedMaterial != null)
            {
                var gm = groundRenderer.sharedMaterial;
                groundBase = gm.HasProperty("_BaseColor") ? gm.GetColor("_BaseColor") : gm.color;
                groundBaseSmooth = gm.HasProperty("_Smoothness") ? gm.GetFloat("_Smoothness") : 0.15f;
                groundBlock = new MaterialPropertyBlock();
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (subscribed && match != null) match.StateChanged -= OnStateChanged;
            if (runtimeMaterial != null) Destroy(runtimeMaterial);
            if (colorTex != null) Destroy(colorTex);
            if (normalTex != null) Destroy(normalTex);
        }

        void OnStateChanged(MatchState state)
        {
            if (state == MatchState.Countdown)
            {
                elapsed = 0f;
                floodElapsed = 0f;
                groundMissesAtRoundStart = MatchStats.All.OnGround;
            }
        }

        void Update()
        {
            if (!subscribed)
            {
                match = MatchManager.Instance;
                if (match != null)
                {
                    match.StateChanged += OnStateChanged;
                    subscribed = true;
                    groundMissesAtRoundStart = MatchStats.All.OnGround;
                }
            }

            var lvl = Current;

            if (RemoteControlled)
            {
                float dt = Time.deltaTime;
                Depth = Mathf.MoveTowards(Depth, remoteDepth, 0.5f * dt);
                StreetRedness = Mathf.MoveTowards(StreetRedness, remoteRedness, 1f * dt);
                ApplyStreetColor();
                bool visible = Depth > 0.002f;
                if (surface.gameObject.activeSelf != visible) surface.gameObject.SetActive(visible);
                if (visible) UpdateSurface();
                return;
            }

            float target = 0f;
            bool playing = match != null && match.State == MatchState.Playing;
            bool countdown = match != null && match.State == MatchState.Countdown;
            if (playing) elapsed += Time.deltaTime;

            // Phase 1: the street turns red with time + missed tomatoes.
            float redTarget = 0f;
            if (!countdown)
            {
                int missesThisRound = Mathf.Max(0, MatchStats.All.OnGround - groundMissesAtRoundStart);
                redTarget = Mathf.Clamp01(elapsed / Mathf.Max(1f, lvl.reddenSeconds) + missesThisRound * rednessPerMiss);
            }
            StreetRedness = redTarget < StreetRedness
                ? Mathf.MoveTowards(StreetRedness, redTarget, washSpeed * Time.deltaTime)
                : Mathf.MoveTowards(StreetRedness, redTarget, 0.5f * Time.deltaTime);
            ApplyStreetColor();

            // Phase 2: once the street is fully red, the flood rises.
            if (playing && StreetRedness >= 0.995f)
            {
                if (floodElapsed <= 0f) groundMissesAtFloodStart = MatchStats.All.OnGround;
                floodElapsed += Time.deltaTime;
            }

            if (!countdown && floodElapsed > 0f)
            {
                float t = Mathf.Clamp01(floodElapsed / Mathf.Max(1f, lvl.riseSeconds));
                float max = MaxDepth;
                float fromTime = max * t * t * (3f - 2f * t);
                float fromMisses = Mathf.Max(0, MatchStats.All.OnGround - groundMissesAtFloodStart) * lvl.depthPerMiss;
                target = Mathf.Min(max, fromTime + fromMisses);
            }

            float speed = target < Depth ? drainSpeed : riseSpeed;
            Depth = Mathf.MoveTowards(Depth, target, speed * Time.deltaTime);

            // Surface: whole street, only its height changes.
            bool show = Depth > 0.002f;
            if (surface.gameObject.activeSelf != show) surface.gameObject.SetActive(show);
            if (show) UpdateSurface();

            ApplyWading(lvl);
        }

        void UpdateSurface()
        {
            // Scale up along Y only: the juice level climbs from the ground.
            var p = surface.position;
            surface.position = new Vector3(p.x, groundHeight + startHeight + Depth, p.z);
            runtimeMaterial.mainTextureOffset += flow * Time.deltaTime;
            float alpha = Mathf.Clamp01(Depth / 0.02f); // first 2 cm: thin film fading in
            runtimeMaterial.SetColor("_BaseColor", new Color(1f, 1f, 1f, alpha));
        }

        void ApplyStreetColor()
        {
            bool palette = streetPalette != null && streetBase != null;
            if (!palette && groundBlock == null) return;
            if (Mathf.Abs(StreetRedness - shownRedness) < 0.003f) return;
            shownRedness = StreetRedness;
            float k = StreetRedness * StreetRedness * (3f - 2f * StreetRedness);
            if (groundBlock != null)   // the separate ground: its own colour (set in its material) fades to tomato red
            {
                groundRenderer.GetPropertyBlock(groundBlock);
                groundBlock.SetColor("_BaseColor", Color.Lerp(groundBase, streetRed, k));
                groundBlock.SetFloat("_Smoothness", Mathf.Lerp(groundBaseSmooth, streetRedSmoothness, k));
                groundRenderer.SetPropertyBlock(groundBlock);
            }
            if (!palette) return;
            for (int i = 0; i < streetSlots.Length; i++)
            {
                Color b = streetBase[i];
                Color c = Color.Lerp(b, streetRed, k);
                c.a = Mathf.Lerp(b.a, streetRedSmoothness, k);
                streetPalette.SetSlot(streetSlots[i], c);
            }
        }

        void ApplyWading(Level lvl)
        {
            if (match == null) return;
            Vector3 c = transform.position;
            foreach (var f in match.Fighters)
            {
                if (f == null || f.Motor == null) continue;
                Vector3 pos = f.transform.position;
                bool inside = Mathf.Abs(pos.x - c.x) <= areaSize.x * 0.5f && Mathf.Abs(pos.z - c.z) <= areaSize.y * 0.5f;
                float wade = inside ? Mathf.Max(0f, SurfaceHeight - pos.y) : 0f;

                float max = MaxDepth;
                float slow = max > 0.001f ? Mathf.Clamp01(wade / max) : 0f;
                f.Motor.WadeMultiplier = Mathf.Lerp(1f, lvl.slowestSpeed, slow);
                f.Motor.JumpMultiplier = Mathf.Lerp(1f, deepJump, Mathf.Clamp01(wade / Mathf.Max(0.05f, jumpPenaltyDepth)));
            }
        }

        // ------------------------------------------------------------------ visuals

        void BuildSurface()
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "JuiceSurface";
            Destroy(quad.GetComponent<Collider>());
            surface = quad.transform;
            surface.SetParent(transform, false);
            surface.position = new Vector3(transform.position.x, groundHeight, transform.position.z);
            surface.rotation = Quaternion.Euler(90f, 0f, 0f);
            surface.localScale = new Vector3(areaSize.x, areaSize.y, 1f);

            GenerateTextures(256);

            Material template = floodMaterial;
            if (template == null)
            {
                template = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                GroundPaint.MakeTransparent(template);
            }
            runtimeMaterial = new Material(template) { name = "TomatoFlood" };
            GroundPaint.MakeTransparent(runtimeMaterial);
            runtimeMaterial.SetColor("_BaseColor", Color.white);
            runtimeMaterial.SetTexture("_BaseMap", colorTex);
            runtimeMaterial.mainTexture = colorTex;
            runtimeMaterial.SetTexture("_BumpMap", normalTex);
            runtimeMaterial.SetFloat("_BumpScale", 1f);
            runtimeMaterial.EnableKeyword("_NORMALMAP");
            if (runtimeMaterial.HasProperty("_Smoothness")) runtimeMaterial.SetFloat("_Smoothness", wetness);
            runtimeMaterial.renderQueue = (int)RenderQueue.Transparent + 2; // above stains and pools
            runtimeMaterial.mainTextureScale = new Vector2(areaSize.x / tileSize, areaSize.y / tileSize);

            var r = quad.GetComponent<Renderer>();
            r.sharedMaterial = runtimeMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            quad.SetActive(false);
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Tileable thick-juice texture: slow ripples plus floating bubbles.</summary>
        void GenerateTextures(int n)
        {
            var hgt = new float[n * n];
            var col = new Color[n * n];
            const float Tau = Mathf.PI * 2f;

            // Ripples: integer frequencies so the texture tiles seamlessly.
            int waves = 6;
            var kx = new int[waves]; var ky = new int[waves]; var ph = new float[waves]; var amp = new float[waves];
            for (int i = 0; i < waves; i++)
            {
                kx[i] = Random.Range(-4, 5);
                ky[i] = Random.Range(1, 5);
                ph[i] = Random.value * Tau;
                amp[i] = Random.Range(0.6f, 1.4f) / (Mathf.Abs(kx[i]) + ky[i]);
            }

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (float)x / n, v = (float)y / n, h = 0f;
                for (int i = 0; i < waves; i++) h += amp[i] * Mathf.Sin(Tau * (kx[i] * u + ky[i] * v) + ph[i]);
                hgt[y * n + x] = h * 3f;
                float m = Mathf.Clamp01(h * 0.8f + 0.5f);
                col[y * n + x] = Color.Lerp(juiceDeep, juiceLight, m * 0.6f);
            }

            // Floating bubbles (wrap around the edges so tiling stays seamless).
            for (int b = 0; b < 140; b++)
            {
                float cx = Random.value * n, cy = Random.value * n;
                float br = Random.Range(1.2f, 5f);
                int r = Mathf.CeilToInt(br) + 1;
                for (int oy = -r; oy <= r; oy++)
                for (int ox = -r; ox <= r; ox++)
                {
                    int x = ((Mathf.FloorToInt(cx) + ox) % n + n) % n;
                    int y = ((Mathf.FloorToInt(cy) + oy) % n + n) % n;
                    float dx = Mathf.FloorToInt(cx) + ox + 0.5f - cx, dy = Mathf.FloorToInt(cy) + oy + 0.5f - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / br;
                    if (d >= 1f) continue;
                    int k = y * n + x;
                    hgt[k] += Mathf.Sqrt(1f - d * d) * br * 0.45f;
                    float rim = Smooth(0.6f, 1f, d);
                    Color bc = Color.Lerp(bubbleColor, juiceDeep, rim * 0.7f);
                    col[k] = Color.Lerp(col[k], bc, 0.75f);
                }
            }

            var nrm = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float hl = hgt[y * n + (x - 1 + n) % n], hr = hgt[y * n + (x + 1) % n];
                float hd = hgt[((y - 1 + n) % n) * n + x], hu = hgt[((y + 1) % n) * n + x];
                var nv = new Vector3(-(hr - hl) * 0.5f * rippleStrength, -(hu - hd) * 0.5f * rippleStrength, 1f).normalized;
                nrm[y * n + x] = new Color32(
                    (byte)Mathf.RoundToInt((nv.x * 0.5f + 0.5f) * 255f),
                    (byte)Mathf.RoundToInt((nv.y * 0.5f + 0.5f) * 255f),
                    (byte)Mathf.RoundToInt((nv.z * 0.5f + 0.5f) * 255f), 255);
            }

            colorTex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "TomatoFlood", wrapMode = TextureWrapMode.Repeat };
            colorTex.SetPixels(col);
            colorTex.Apply(true, true);
            normalTex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "TomatoFlood_N", wrapMode = TextureWrapMode.Repeat };
            normalTex.SetPixels32(nrm);
            normalTex.Apply(true, true);
        }
    }
}
