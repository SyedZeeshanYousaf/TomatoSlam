using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// The player's own profile, saved on this device: display name and the dummy's look
    /// (skin, hair, trousers, shoes). The shirt stays white so tomato hits show, and the bands
    /// always take the team colour.
    /// A look travels as one int ("packed"): 4 bits per part.
    /// </summary>
    public static class PlayerProfile
    {
        public enum Part { Skin, Hair, Pants, Shoes }
        public const int PartCount = 4;
        public const int MaxNameLength = 12;

        // Index 0 of each list is the dummy's original colour.
        public static readonly Color[] Skins =
        {
            new Color(0.88f, 0.67f, 0.51f), new Color(0.98f, 0.80f, 0.68f), new Color(0.78f, 0.56f, 0.40f),
            new Color(0.62f, 0.42f, 0.28f), new Color(0.45f, 0.29f, 0.18f), new Color(0.30f, 0.19f, 0.12f)
        };

        public static readonly Color[] Hairs =
        {
            new Color(0.16f, 0.11f, 0.08f), new Color(0.05f, 0.04f, 0.04f), new Color(0.42f, 0.25f, 0.12f),
            new Color(0.85f, 0.66f, 0.30f), new Color(0.66f, 0.24f, 0.10f), new Color(0.72f, 0.72f, 0.72f),
            new Color(0.15f, 0.35f, 0.75f), new Color(0.85f, 0.30f, 0.55f)
        };

        public static readonly Color[] Pants =
        {
            new Color(0.17f, 0.23f, 0.33f), new Color(0.12f, 0.12f, 0.13f), new Color(0.30f, 0.42f, 0.62f),
            new Color(0.62f, 0.52f, 0.36f), new Color(0.24f, 0.33f, 0.18f), new Color(0.45f, 0.14f, 0.12f),
            new Color(0.48f, 0.48f, 0.50f), new Color(0.40f, 0.22f, 0.48f)
        };

        public static readonly Color[] Shoes =
        {
            new Color(0.92f, 0.90f, 0.86f), new Color(0.10f, 0.10f, 0.11f), new Color(0.80f, 0.16f, 0.12f),
            new Color(0.15f, 0.35f, 0.75f), new Color(0.45f, 0.30f, 0.18f), new Color(0.97f, 0.74f, 0.18f)
        };

        public static Color[] Options(Part part)
        {
            switch (part)
            {
                case Part.Skin: return Skins;
                case Part.Hair: return Hairs;
                case Part.Pants: return Pants;
                default: return Shoes;
            }
        }

        public static string Label(Part part)
        {
            switch (part)
            {
                case Part.Skin: return "SKIN";
                case Part.Hair: return "HAIR";
                case Part.Pants: return "TROUSERS";
                default: return "SHOES";
            }
        }

        // ------------------------------------------------------------------ saved values

        const string NameKey = "TomatoSlam.PlayerName";
        const string PartKey = "TomatoSlam.Look.";

        public static string Name
        {
            get
            {
                string n = Clean(PlayerPrefs.GetString(NameKey, ""));
                return string.IsNullOrEmpty(n) ? "Player" : n;
            }
            set
            {
                PlayerPrefs.SetString(NameKey, Clean(value));
                PlayerPrefs.Save();
            }
        }

        /// <summary>The name exactly as saved (empty if the player never typed one).</summary>
        public static string SavedName => Clean(PlayerPrefs.GetString(NameKey, ""));

        public static int Get(Part part)
        {
            int count = Options(part).Length;
            return Mathf.Clamp(PlayerPrefs.GetInt(PartKey + part, 0), 0, count - 1);
        }

        public static void Set(Part part, int index)
        {
            int count = Options(part).Length;
            PlayerPrefs.SetInt(PartKey + part, ((index % count) + count) % count);
            PlayerPrefs.Save();
        }

        public static void Cycle(Part part, int step) => Set(part, Get(part) + step);

        public static void Randomize()
        {
            for (int i = 0; i < PartCount; i++)
            {
                var part = (Part)i;
                Set(part, Random.Range(0, Options(part).Length));
            }
        }

        /// <summary>This player's look as one int.</summary>
        public static int Look => Pack(Get(Part.Skin), Get(Part.Hair), Get(Part.Pants), Get(Part.Shoes));

        // ------------------------------------------------------------------ packing

        public static int Pack(int skin, int hair, int pants, int shoes) =>
            (skin & 15) | ((hair & 15) << 4) | ((pants & 15) << 8) | ((shoes & 15) << 12);

        public static int Unpack(int look, Part part) => (look >> (4 * (int)part)) & 15;

        public static Color ColorOf(int look, Part part)
        {
            var options = Options(part);
            return options[Mathf.Clamp(Unpack(look, part), 0, options.Length - 1)];
        }

        /// <summary>A random look for a bot.</summary>
        public static int RandomLook() =>
            Pack(Random.Range(0, Skins.Length), Random.Range(0, Hairs.Length),
                 Random.Range(0, Pants.Length), Random.Range(0, Shoes.Length));

        /// <summary>Letters, digits, spaces and a few symbols; max 12 characters.</summary>
        public static string Clean(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var sb = new System.Text.StringBuilder(MaxNameLength);
            foreach (char c in name)
            {
                if (sb.Length >= MaxNameLength) break;
                if (IsAllowed(c)) sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        public static bool IsAllowed(char c) =>
            char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-' || c == '.';
    }
}
