using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// One material for a whole multi-coloured model: every part's UVs point at one pixel of a tiny
    /// palette texture (RGB = colour, A = smoothness). That turns ~15 draw calls into 1.
    /// Slots can be recoloured at runtime (shirt redness, team colours) for this object only.
    /// </summary>
    [DisallowMultipleComponent]
    public class PaletteRenderer : MonoBehaviour
    {
        public const int Size = 8; // 8x8 = 64 colour slots

        [SerializeField] Renderer target;
        [SerializeField] Material material;
        [Tooltip("RGB = colour, A = smoothness.")]
        [SerializeField] Color[] slots = new Color[0];

        Texture2D texture;
        Material instance;
        bool dirty;

        /// <summary>UV that samples the centre of a palette pixel.</summary>
        public static Vector2 SlotUV(int slot) =>
            new Vector2((slot % Size + 0.5f) / Size, (slot / Size + 0.5f) / Size);

        public void Configure(Renderer renderer, Material baseMaterial, Color[] colors)
        {
            target = renderer;
            material = baseMaterial;
            slots = colors;
        }

        void Awake() => Init();

        void Init()
        {
            if (texture != null || target == null || material == null) return;
            texture = CreateTexture(slots);
            instance = new Material(material) { name = material.name + " (instance)" };
            instance.SetTexture("_BaseMap", texture);
            instance.mainTexture = texture;
            target.sharedMaterial = instance;
        }

        void OnDestroy()
        {
            if (texture != null) Destroy(texture);
            if (instance != null) Destroy(instance);
        }

        public Color GetColor(int slot) => slot >= 0 && slot < slots.Length ? slots[slot] : Color.white;

        /// <summary>Recolour one slot including its smoothness (alpha).</summary>
        public void SetSlot(int slot, Color colorAndSmoothness)
        {
            if (slot < 0 || slot >= slots.Length) return;
            Init();
            slots[slot] = colorAndSmoothness;
            if (texture == null) return;
            texture.SetPixel(slot % Size, slot / Size, colorAndSmoothness);
            dirty = true;
        }

        /// <summary>Recolour one slot (keeps its smoothness).</summary>
        public void SetColor(int slot, Color color)
        {
            if (slot < 0 || slot >= slots.Length) return;
            Init();
            float smooth = slots[slot].a;
            slots[slot] = new Color(color.r, color.g, color.b, smooth);
            if (texture == null) return;
            texture.SetPixel(slot % Size, slot / Size, slots[slot]);
            dirty = true;
        }

        void LateUpdate()
        {
            if (!dirty) return;
            texture.Apply(false);
            dirty = false;
        }

        public static Texture2D CreateTexture(Color[] colors)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "Palette",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[Size * Size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = i < colors.Length ? colors[i] : Color.white;
            tex.SetPixels(pixels);
            tex.Apply(false);
            return tex;
        }

        /// <summary>URP Lit setup: colour from the palette, smoothness from the palette's alpha.</summary>
        public static void SetupMaterial(Material mat)
        {
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 1f);
            mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1f);
            mat.enableInstancing = true;
        }
    }
}
