using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Recolours a palette fighter's skin, hair, trousers and shoes for a player's look.
    /// The palette slots are found by their original colours the first time, so the fighter
    /// prefab doesn't need rebuilding. Still one material and one draw call per fighter.
    /// </summary>
    [DisallowMultipleComponent]
    public class AvatarLook : MonoBehaviour
    {
        // The dummy's original colours (RGB + smoothness), as the builder made them.
        static readonly Color[] Defaults =
        {
            new Color(0.88f, 0.67f, 0.51f, 0.3f),  // skin
            new Color(0.16f, 0.11f, 0.08f, 0.25f), // hair
            new Color(0.17f, 0.23f, 0.33f, 0.15f), // trousers
            new Color(0.92f, 0.90f, 0.86f, 0.2f)   // shoes
        };

        PaletteRenderer palette;
        int[] slots;

        public int Current { get; private set; } = -1;

        /// <summary>The AvatarLook of a fighter (added on demand). Null if it has no palette.</summary>
        public static AvatarLook On(Component fighter)
        {
            if (fighter == null || fighter.GetComponent<PaletteRenderer>() == null) return null;
            var look = fighter.GetComponent<AvatarLook>();
            if (look == null) look = fighter.gameObject.AddComponent<AvatarLook>();
            return look;
        }

        void FindSlots()
        {
            if (slots != null) return;
            palette = GetComponent<PaletteRenderer>();
            slots = new int[PlayerProfile.PartCount];
            for (int p = 0; p < slots.Length; p++)
            {
                slots[p] = -1;
                float best = 0.03f;
                for (int s = 0; s < PaletteRenderer.Size * PaletteRenderer.Size; s++)
                {
                    Color c = palette.GetColor(s);
                    Color d = Defaults[p];
                    float diff = Mathf.Abs(c.r - d.r) + Mathf.Abs(c.g - d.g) + Mathf.Abs(c.b - d.b) + Mathf.Abs(c.a - d.a) * 0.5f;
                    if (diff < best) { best = diff; slots[p] = s; }
                }
                if (slots[p] < 0) Debug.LogWarning($"[Tomato Slam] Avatar: no palette slot for {(PlayerProfile.Part)p} on {name}.");
            }
        }

        public void Apply(int look)
        {
            if (look < 0) return;
            FindSlots();
            if (palette == null) return;
            Current = look;
            for (int p = 0; p < slots.Length; p++)
                if (slots[p] >= 0) palette.SetColor(slots[p], PlayerProfile.ColorOf(look, (PlayerProfile.Part)p));
        }
    }
}
