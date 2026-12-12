using UnityEngine;

namespace TomatoSlam
{
    /// <summary>Builds the blocky dummy character (same style as the fighters) out of cubes, for the shop scene.</summary>
    public class BlockyDummy
    {
        public Transform Root, Torso, Head, ArmL, ArmR, LegL, LegR;
        public Vector3 TorsoBaseScale;
        /// <summary>Rest rotations of the limbs (identity for the cube dummy; the bind pose for the game character).</summary>
        public Quaternion ArmLRest = Quaternion.identity, ArmRRest = Quaternion.identity, LegLRest = Quaternion.identity, LegRRest = Quaternion.identity;
        /// <summary>True for the game's fighter character (skinned mesh with limb bones), false for the cube dummy.</summary>
        public bool IsRigged;

        static Shader shader;

        /// <summary>Set by the edit-mode builder so materials are saved as assets (not lost when the scene is saved).</summary>
        public static System.Func<Color, Material> MaterialOverride;

        public static Material Mat(Color c) => MaterialOverride != null ? MaterialOverride(c) : NewMat(c);

        public static Material NewMat(Color c)
        {
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { color = c };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
            return m;
        }

        public static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) { if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col); }
            go.GetComponent<Renderer>().sharedMaterial = Mat(color);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            return go.transform;
        }

        /// <summary>The character looks toward +Z. Rotate the root to turn him.</summary>
        public static BlockyDummy Build(string name, Transform parent, Color skin, Color shirt, Color pants, bool uncle)
        {
            var d = new BlockyDummy();
            d.Root = new GameObject(name).transform;
            d.Root.SetParent(parent, false);

            float tw = uncle ? 1.05f : 0.78f;   // torso width
            float td = uncle ? 0.62f : 0.42f;   // torso depth (uncle has a belly)
            float th = uncle ? 0.95f : 0.9f;

            Prim(PrimitiveType.Cube, "LegL", d.Root, new Vector3(-0.2f, 0.4f, 0f), new Vector3(0.3f, 0.8f, 0.32f), pants);
            Prim(PrimitiveType.Cube, "LegR", d.Root, new Vector3(0.2f, 0.4f, 0f), new Vector3(0.3f, 0.8f, 0.32f), pants);
            Prim(PrimitiveType.Cube, "ShoeL", d.Root, new Vector3(-0.2f, 0.06f, 0.06f), new Vector3(0.32f, 0.12f, 0.44f), new Color(0.12f, 0.1f, 0.1f));
            Prim(PrimitiveType.Cube, "ShoeR", d.Root, new Vector3(0.2f, 0.06f, 0.06f), new Vector3(0.32f, 0.12f, 0.44f), new Color(0.12f, 0.1f, 0.1f));

            d.Torso = Prim(PrimitiveType.Cube, "Torso", d.Root, new Vector3(0f, 0.8f + th * 0.5f, 0f), new Vector3(tw, th, td), shirt);
            d.TorsoBaseScale = d.Torso.localScale;

            float shoulderY = 0.8f + th - 0.1f;
            d.ArmL = MakeArm("ArmL", d.Root, new Vector3(-(tw * 0.5f + 0.13f), shoulderY, 0f), shirt, skin);
            d.ArmR = MakeArm("ArmR", d.Root, new Vector3(tw * 0.5f + 0.13f, shoulderY, 0f), shirt, skin);

            float headY = 0.8f + th + 0.3f;
            d.Head = new GameObject("Head").transform;
            d.Head.SetParent(d.Root, false);
            d.Head.localPosition = new Vector3(0f, headY, 0f);
            Prim(PrimitiveType.Cube, "Skull", d.Head, Vector3.zero, new Vector3(0.46f, 0.46f, 0.46f), skin);
            Prim(PrimitiveType.Cube, "EyeL", d.Head, new Vector3(-0.11f, 0.05f, 0.235f), new Vector3(0.07f, 0.07f, 0.02f), new Color(0.05f, 0.04f, 0.04f));
            Prim(PrimitiveType.Cube, "EyeR", d.Head, new Vector3(0.11f, 0.05f, 0.235f), new Vector3(0.07f, 0.07f, 0.02f), new Color(0.05f, 0.04f, 0.04f));
            Prim(PrimitiveType.Cube, "Nose", d.Head, new Vector3(0f, -0.04f, 0.26f), new Vector3(0.1f, 0.12f, 0.08f), Color.Lerp(skin, new Color(0.7f, 0.25f, 0.2f), 0.35f));

            if (uncle)
            {
                var dark = new Color(0.08f, 0.06f, 0.05f);
                // big moustache, flat cap, bushy eyebrows and a white apron: this is Uncle Fumy
                Prim(PrimitiveType.Cube, "MoustacheMid", d.Head, new Vector3(0f, -0.115f, 0.255f), new Vector3(0.3f, 0.07f, 0.06f), dark);
                Prim(PrimitiveType.Cube, "MoustacheL", d.Head, new Vector3(-0.17f, -0.15f, 0.25f), new Vector3(0.1f, 0.14f, 0.06f), dark);
                Prim(PrimitiveType.Cube, "MoustacheR", d.Head, new Vector3(0.17f, -0.15f, 0.25f), new Vector3(0.1f, 0.14f, 0.06f), dark);
                Prim(PrimitiveType.Cube, "BrowL", d.Head, new Vector3(-0.11f, 0.13f, 0.24f), new Vector3(0.14f, 0.04f, 0.03f), new Color(0.55f, 0.55f, 0.55f));
                Prim(PrimitiveType.Cube, "BrowR", d.Head, new Vector3(0.11f, 0.13f, 0.24f), new Vector3(0.14f, 0.04f, 0.03f), new Color(0.55f, 0.55f, 0.55f));
                Prim(PrimitiveType.Cylinder, "Cap", d.Head, new Vector3(0f, 0.26f, 0f), new Vector3(0.56f, 0.05f, 0.56f), new Color(0.22f, 0.3f, 0.45f));
                Prim(PrimitiveType.Cube, "CapBrim", d.Head, new Vector3(0f, 0.22f, 0.3f), new Vector3(0.4f, 0.04f, 0.2f), new Color(0.18f, 0.24f, 0.38f));
                Prim(PrimitiveType.Cube, "Apron", d.Root, new Vector3(0f, 0.8f + th * 0.42f, td * 0.5f + 0.02f), new Vector3(tw * 0.8f, th * 0.82f, 0.04f), new Color(0.97f, 0.96f, 0.92f));
                Prim(PrimitiveType.Cube, "ApronPocket", d.Root, new Vector3(0f, 0.8f + th * 0.25f, td * 0.5f + 0.05f), new Vector3(0.4f, 0.2f, 0.03f), new Color(0.85f, 0.2f, 0.15f));
            }
            else
            {
                Prim(PrimitiveType.Cube, "Hair", d.Head, new Vector3(0f, 0.25f, -0.02f), new Vector3(0.5f, 0.12f, 0.5f), new Color(0.55f, 0.25f, 0.12f));
            }

            return d;
        }

        /// <summary>
        /// Re-attach to a character that is already in the scene (edit mode), found by part names anywhere under it:
        /// works for the cube dummy and for the game's fighter character (Torso, Head, ArmL, ArmR, LegL, LegR bones).
        /// </summary>
        public static BlockyDummy Bind(Transform root)
        {
            var d = new BlockyDummy
            {
                Root = root, Torso = FindDeep(root, "Torso"), Head = FindDeep(root, "Head"),
                ArmL = FindDeep(root, "ArmL"), ArmR = FindDeep(root, "ArmR"), LegL = FindDeep(root, "LegL"), LegR = FindDeep(root, "LegR")
            };
            if (d.Torso == null || d.Head == null || d.ArmL == null || d.ArmR == null) return null;
            d.IsRigged = root.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
            d.TorsoBaseScale = d.Torso.localScale;
            d.ArmLRest = d.ArmL.localRotation;
            d.ArmRRest = d.ArmR.localRotation;
            if (d.LegL != null) d.LegLRest = d.LegL.localRotation;
            if (d.LegR != null) d.LegRRest = d.LegR.localRotation;
            return d;
        }

        /// <summary>Finds a child (any depth) by name.</summary>
        public static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var hit = FindDeep(root.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        static Transform MakeArm(string name, Transform root, Vector3 shoulder, Color sleeve, Color skin)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(root, false);
            pivot.localPosition = shoulder;
            Prim(PrimitiveType.Cube, "Sleeve", pivot, new Vector3(0f, -0.2f, 0f), new Vector3(0.24f, 0.45f, 0.26f), sleeve);
            Prim(PrimitiveType.Cube, "Hand", pivot, new Vector3(0f, -0.5f, 0f), new Vector3(0.22f, 0.2f, 0.24f), skin);
            return pivot;
        }
    }
}
