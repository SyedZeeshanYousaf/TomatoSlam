using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// Build-time mesh merging that keeps draw calls (batches) low:
    /// - MergeStatic: every coloured primitive of a scene's environment becomes ONE mesh with ONE palette material.
    /// - BakeSkinned: a fighter's ~15 primitives become ONE skinned mesh bound to its pivots.
    /// - BakeStatic: a small prop (tomato + stem) becomes one mesh.
    /// Colliders are kept; only the renderers are replaced.
    /// </summary>
    public static class MeshBaker
    {
        const string LitShaderName = "Universal Render Pipeline/Lit";

        /// <summary>Maps materials to palette slots (RGB = colour, A = smoothness).</summary>
        public class Palette
        {
            public readonly List<Color> Colors = new List<Color>();
            readonly Dictionary<Material, int> slots = new Dictionary<Material, int>();

            public int SlotFor(Material m)
            {
                if (slots.TryGetValue(m, out int slot)) return slot;
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                c.a = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.2f;
                slot = Colors.Count;
                if (slot >= PaletteRenderer.Size * PaletteRenderer.Size)
                    Debug.LogError($"[Tomato Slam] Palette full, '{m.name}' shares the last slot.");
                slot = Mathf.Min(slot, PaletteRenderer.Size * PaletteRenderer.Size - 1);
                Colors.Add(c);
                slots[m] = slot;
                return slot;
            }

            public bool Has(Material m) => slots.ContainsKey(m);
        }

        public static bool CanBake(Material m) =>
            m != null && m.shader != null && m.shader.name == LitShaderName &&
            (!m.HasProperty("_Surface") || m.GetFloat("_Surface") < 0.5f) && m.GetTexture("_BaseMap") == null;

        /// <summary>Saves (or replaces) a palette texture + palette material as assets.</summary>
        public static Material CreatePaletteMaterial(Palette palette, string texturePath, string materialPath, Shader lit)
        {
            AssetDatabase.DeleteAsset(texturePath);
            var tex = PaletteRenderer.CreateTexture(palette.Colors.ToArray());
            AssetDatabase.CreateAsset(tex, texturePath);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, materialPath);
            }
            mat.shader = lit;
            PaletteRenderer.SetupMaterial(mat);
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SaveMesh(Mesh mesh, string path)
        {
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
        }

        static void Append(MeshFilter mf, Matrix4x4 toTarget, Vector2 uv, int boneIndex,
            List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris, List<BoneWeight> weights)
        {
            Mesh src = mf.sharedMesh;
            if (src == null) return;
            Matrix4x4 nm = toTarget.inverse.transpose;
            int b = verts.Count;
            var sv = src.vertices;
            var sn = src.normals;
            for (int i = 0; i < sv.Length; i++)
            {
                verts.Add(toTarget.MultiplyPoint3x4(sv[i]));
                normals.Add(i < sn.Length ? nm.MultiplyVector(sn[i]).normalized : Vector3.up);
                uvs.Add(uv);
                if (weights != null) weights.Add(new BoneWeight { boneIndex0 = boneIndex, weight0 = 1f });
            }

            bool flip = toTarget.determinant < 0f;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    if (flip) { tris.Add(b + t[i]); tris.Add(b + t[i + 2]); tris.Add(b + t[i + 1]); }
                    else { tris.Add(b + t[i]); tris.Add(b + t[i + 1]); tris.Add(b + t[i + 2]); }
                }
            }
        }

        static Mesh BuildMesh(string name, List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris)
        {
            var mesh = new Mesh { name = name, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Merges every bakeable MeshRenderer under the roots into one world-space mesh drawn with the palette material.
        /// Prefab instances under the roots are unpacked. Non-bakeable renderers (textured/transparent) are left alone.
        /// </summary>
        public static GameObject MergeStatic(string name, IEnumerable<Transform> roots, Palette palette, Material paletteMaterial, string meshPath)
        {
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            int merged = 0;

            foreach (var root in roots)
            {
                if (root == null) continue;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                        PrefabUtility.UnpackPrefabInstance(t.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                }

                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var r = mf.GetComponent<MeshRenderer>();
                    if (r == null || !r.enabled || !mf.gameObject.activeInHierarchy) continue;
                    var mat = r.sharedMaterial;
                    if (!CanBake(mat)) continue;

                    Append(mf, mf.transform.localToWorldMatrix, PaletteRenderer.SlotUV(palette.SlotFor(mat)), 0, verts, normals, uvs, tris, null);
                    Object.DestroyImmediate(r);
                    Object.DestroyImmediate(mf);
                    merged++;
                }
            }

            var mesh = BuildMesh(name, verts, normals, uvs, tris);
            SaveMesh(mesh, meshPath);

            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = paletteMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

            Debug.Log($"[Tomato Slam] {name}: merged {merged} renderers into 1 mesh ({verts.Count} vertices, {palette.Colors.Count} colours).");
            return go;
        }

        /// <summary>Removes leftover empty GameObjects (no components, no children) under a root.</summary>
        public static void PruneEmpty(Transform root)
        {
            bool removed = true;
            while (removed)
            {
                removed = false;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t == root || t.childCount > 0) continue;
                    if (t.GetComponents<Component>().Length > 1) continue;
                    Object.DestroyImmediate(t.gameObject);
                    removed = true;
                }
            }
        }

        /// <summary>
        /// Bakes all renderers under `parts` into one SkinnedMeshRenderer. Each part follows the nearest
        /// ancestor in `bones` (rigid, weight 1), so pivot animation keeps working. Part GameObjects are destroyed.
        /// </summary>
        public static SkinnedMeshRenderer BakeSkinned(Transform owner, Transform rootBone, Transform[] bones,
            IEnumerable<Renderer> parts, Palette palette, Material material, string meshPath)
        {
            var body = new GameObject("Body").transform;
            body.SetParent(owner, false);

            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>();
            var tris = new List<int>(); var weights = new List<BoneWeight>();
            var toDestroy = new List<GameObject>();

            foreach (var r in parts)
            {
                if (r == null) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null) continue;

                int bone = 0;
                for (Transform p = r.transform; p != null; p = p.parent)
                {
                    int idx = System.Array.IndexOf(bones, p);
                    if (idx >= 0) { bone = idx; break; }
                }

                Matrix4x4 toBody = body.worldToLocalMatrix * r.transform.localToWorldMatrix;
                Append(mf, toBody, PaletteRenderer.SlotUV(palette.SlotFor(r.sharedMaterial)), bone, verts, normals, uvs, tris, weights);
                toDestroy.Add(r.gameObject);
            }

            var mesh = BuildMesh("FighterBody", verts, normals, uvs, tris);
            mesh.boneWeights = weights.ToArray();
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) bind[i] = bones[i].worldToLocalMatrix * body.localToWorldMatrix;
            mesh.bindposes = bind;
            SaveMesh(mesh, meshPath);

            var smr = body.gameObject.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = rootBone;
            smr.sharedMaterial = material;
            smr.quality = SkinQuality.Bone1;
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(new Vector3(0f, 0.2f, 0f), new Vector3(2.6f, 2.8f, 2.6f));
            smr.shadowCastingMode = ShadowCastingMode.On;

            foreach (var go in toDestroy) Object.DestroyImmediate(go);
            return smr;
        }

        /// <summary>Bakes renderers under a root into one local-space mesh (for instanced props). Renderers are removed.</summary>
        public static Mesh BakeStatic(Transform root, Palette palette, string meshPath)
        {
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || !CanBake(r.sharedMaterial)) continue;
                Matrix4x4 toRoot = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Append(mf, toRoot, PaletteRenderer.SlotUV(palette.SlotFor(r.sharedMaterial)), 0, verts, normals, uvs, tris, null);
                Object.DestroyImmediate(r);
                Object.DestroyImmediate(mf);
            }
            var mesh = BuildMesh(root.name + "Mesh", verts, normals, uvs, tris);
            SaveMesh(mesh, meshPath);
            return mesh;
        }
    }
}
