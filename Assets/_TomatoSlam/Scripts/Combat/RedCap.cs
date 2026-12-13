using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// The red cap of last match's top scorer. Sits on the fighter's head (switched off unless worn).
    /// A tomato that hits the CAP reddens the wearer more (Damage Multiplier); body hits stay the same as everyone's.
    /// </summary>
    public class RedCap : MonoBehaviour
    {
        [Tooltip("The collider that counts as a cap hit.")]
        [SerializeField] Collider hitZone;
        [Tooltip("A tomato on the cap reddens the wearer this many times more than a body hit.")]
        [SerializeField, Range(1f, 5f)] float damageMultiplier = 2f;

        public float DamageMultiplier => damageMultiplier;
        public bool Worn => gameObject.activeInHierarchy;
        /// <summary>Cap centre relative to the fighter (for crosshair lock-on).</summary>
        public Vector3 LocalCentreIn(Transform fighter) =>
            fighter.InverseTransformPoint(hitZone != null ? hitZone.bounds.center : transform.position);

        void Awake()
        {
            if (hitZone == null) hitZone = GetComponent<Collider>();
            // never bump into its own wearer's capsule
            var cc = GetComponentInParent<CharacterController>();
            if (cc != null && hitZone != null) Physics.IgnoreCollision(hitZone, cc, true);
        }

        public void SetWorn(bool on)
        {
            if (gameObject.activeSelf != on) gameObject.SetActive(on);
        }

        /// <summary>The worn cap this collider belongs to, or null.</summary>
        public static RedCap HitBy(Collider c)
        {
            var cap = c != null ? c.GetComponent<RedCap>() : null;
            return cap != null && cap.Worn && cap.hitZone == c ? cap : null;
        }

#if UNITY_EDITOR
        const string MatPath = "Assets/_TomatoSlam/Art/Materials/RedCap.mat";
        const string PrefabPath = "Assets/_TomatoSlam/Prefabs/Red Cap.prefab";
        const string ModelPath = "Assets/_TomatoSlam/Art/Models/cap.fbx";

        /// <summary>Puts the user's cap.fbx under the cap: crown centred on the head, crown width = head width x 1.12,
        /// peak turned to face forward (+Z), red material. Sizes the hit box to it.</summary>
        static void FitModel(GameObject model, Transform cap, float headWidth, Material mat, BoxCollider box, System.Text.StringBuilder sb)
        {
            var mi = UnityEditor.AssetImporter.GetAtPath(ModelPath) as UnityEditor.ModelImporter;
            if (mi != null && (mi.importCameras || mi.importLights || mi.materialImportMode != UnityEditor.ModelImporterMaterialImportMode.None))
            { mi.importCameras = false; mi.importLights = false; mi.materialImportMode = UnityEditor.ModelImporterMaterialImportMode.None; mi.SaveAndReimport(); }

            var inst = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(model);
            UnityEditor.PrefabUtility.UnpackPrefabInstance(inst, UnityEditor.PrefabUnpackMode.Completely, UnityEditor.InteractionMode.AutomatedAction);
            inst.name = "Cap Model";
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                if (t != inst.transform && t.GetComponent<MeshFilter>() == null && t.childCount == 0) Object.DestroyImmediate(t.gameObject);   // the FBX's empty camera node

            // all vertices in the model's own space
            var pts = new System.Collections.Generic.List<Vector3>();
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                foreach (var v in mf.sharedMesh.vertices) pts.Add(inst.transform.InverseTransformPoint(mf.transform.TransformPoint(v)));
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null) { var mats = new Material[mf.sharedMesh.subMeshCount]; for (int i = 0; i < mats.Length; i++) mats[i] = mat; mr.sharedMaterials = mats; }
            }
            Vector3 mn = Vector3.one * 1e9f, mx = Vector3.one * -1e9f;
            foreach (var p in pts) { mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p); }
            float h = mx.y - mn.y;
            // the crown = the upper part of the cap; the peak sticks out on one side of it
            Vector3 cmn = Vector3.one * 1e9f, cmx = Vector3.one * -1e9f;
            foreach (var p in pts) if (p.y > mn.y + h * 0.35f) { cmn = Vector3.Min(cmn, p); cmx = Vector3.Max(cmx, p); }
            Vector3 crown = (cmn + cmx) * 0.5f;
            float crownW = Mathf.Max(0.0001f, cmx.x - cmn.x);
            float centreZ = (mn.z + mx.z) * 0.5f;
            bool peakBack = centreZ < crown.z;                 // peak points to -Z: turn it round to face forward
            float s = headWidth * 1.12f / crownW;
            Quaternion rot = Quaternion.Euler(0f, peakBack ? 180f : 0f, 0f);

            inst.transform.SetParent(cap, false);
            inst.transform.localRotation = rot;
            inst.transform.localScale = Vector3.one * s;
            Vector3 anchor = new Vector3(crown.x, mn.y, crown.z);   // bottom-centre of the crown
            inst.transform.localPosition = -(rot * (anchor * s)) + new Vector3(0f, -0.05f, 0f);   // sink a little onto the head

            // hit box around the fitted cap (in cap space)
            Vector3 bmn = Vector3.one * 1e9f, bmx = Vector3.one * -1e9f;
            foreach (var p in pts) { var q = inst.transform.localPosition + rot * (p * s); bmn = Vector3.Min(bmn, q); bmx = Vector3.Max(bmx, q); }
            box.center = (bmn + bmx) * 0.5f;
            box.size = (bmx - bmn) + Vector3.one * 0.04f;
            sb.AppendLine($"  cap.fbx fitted: scale {s:0.0000}, peak was {(peakBack ? "backwards (turned 180)" : "forward")}, size {(bmx - bmn)}");
        }

        /// <summary>Creates the Red Cap prefab (red P-cap: rounded crown, button, curved peak) and puts it on the Head of
        /// Fighter + NetFighter, sized from the head mesh, switched off. Returns a report.</summary>
        public static string BuildAndAttachInEditor()
        {
            var sb = new System.Text.StringBuilder();
            var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(sh) { name = "RedCap" };
                mat.SetColor("_BaseColor", new Color(0.86f, 0.06f, 0.05f));
                mat.SetFloat("_Smoothness", 0.35f);
                UnityEditor.AssetDatabase.CreateAsset(mat, MatPath);
                sb.AppendLine("material created");
            }

            foreach (var fp in new[] { "Assets/_TomatoSlam/Prefabs/Fighter.prefab", "Assets/_TomatoSlam/Network/Resources/NetFighter.prefab" })
            {
                var root = UnityEditor.PrefabUtility.LoadPrefabContents(fp);
                try
                {
                    var head = FindDeep(root.transform, "Head");
                    var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (head == null || smr == null) { sb.AppendLine(fp + ": no Head / skinned body"); continue; }
                    HeadBox(smr, head, out float top, out float width, out float depth, out float centreZ);

                    var old = head.Find("Red Cap");
                    if (old != null) Object.DestroyImmediate(old.gameObject);

                    var cap = new GameObject("Red Cap");
                    cap.transform.SetParent(head, false);
                    cap.transform.localPosition = new Vector3(0f, top, centreZ);
                    var box = cap.AddComponent<BoxCollider>();   // the cap hit zone, sized to the cap below
                    var model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                    if (model != null) FitModel(model, cap.transform, width, mat, box, sb);
                    else
                    {
                        // no cap.fbx: generated P-cap (rounded crown, top button, curved peak at the front)
                        float rx = width * 0.58f, rz = depth * 0.58f, crownH = Mathf.Max(0.12f, width * 0.42f);
                        float brimLen = Mathf.Max(0.14f, depth * 0.6f);
                        MeshPart("Crown", cap.transform, new Vector3(0f, -0.03f, -depth * 0.03f), SaveMesh(Dome(rx, crownH, rz, 20, 8), "RedPCap_Crown"), mat);
                        MeshPart("Button", cap.transform, new Vector3(0f, crownH - 0.04f, -depth * 0.03f), SaveMesh(Dome(width * 0.07f, 0.035f, width * 0.07f, 10, 3), "RedPCap_Button"), mat);
                        MeshPart("Peak", cap.transform, new Vector3(0f, -0.015f, -depth * 0.03f), SaveMesh(Peak(rx, rz, brimLen), "RedPCap_Brim"), mat);
                        box.center = new Vector3(0f, crownH * 0.42f, brimLen * 0.4f);
                        box.size = new Vector3(rx * 2.15f, crownH + 0.08f, rz * 2.1f + brimLen * 0.7f);
                    }
                    var rc = cap.AddComponent<RedCap>();
                    rc.hitZone = box;
                    cap.SetActive(false);

                    UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, fp);
                    sb.AppendLine($"{fp}: cap on Head (top {top:0.00}, width {width:0.00}, depth {depth:0.00})");

                    if (fp.Contains("/Prefabs/Fighter"))   // also keep a standalone copy to reuse / restyle
                    {
                        var copy = Object.Instantiate(cap); copy.name = "Red Cap"; copy.SetActive(true);
                        UnityEditor.PrefabUtility.SaveAsPrefabAsset(copy, PrefabPath);
                        Object.DestroyImmediate(copy);
                    }
                }
                finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); }
            }
            return sb.ToString();
        }

        /// <summary>Sets the cap mesh (LOW) transform on Fighter + NetFighter + Red Cap.prefab and re-sizes the hit box to it.</summary>
        public static string SetModelTransformInEditor(Vector3 pos, Vector3 euler, float scale)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var fp in new[] { "Assets/_TomatoSlam/Prefabs/Fighter.prefab", "Assets/_TomatoSlam/Network/Resources/NetFighter.prefab", PrefabPath })
            {
                var root = UnityEditor.PrefabUtility.LoadPrefabContents(fp);
                try
                {
                    var rc = root.GetComponentInChildren<RedCap>(true);
                    var low = rc != null ? FindDeep(rc.transform, "LOW") : null;
                    if (low == null) { sb.AppendLine(fp + ": no Red Cap / LOW"); continue; }
                    low.localPosition = pos; low.localEulerAngles = euler; low.localScale = Vector3.one * scale;
                    var mf = low.GetComponent<MeshFilter>();
                    var box = rc.GetComponent<BoxCollider>();
                    if (mf != null && box != null)
                    {
                        Vector3 mn = Vector3.one * 1e9f, mx = Vector3.one * -1e9f;
                        foreach (var v in mf.sharedMesh.vertices)
                        { var q = rc.transform.InverseTransformPoint(low.TransformPoint(v)); mn = Vector3.Min(mn, q); mx = Vector3.Max(mx, q); }
                        box.center = (mn + mx) * 0.5f; box.size = (mx - mn) + Vector3.one * 0.04f;
                        sb.AppendLine($"{fp}: LOW set, hit box {box.size}");
                    }
                    UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, fp);
                }
                finally { UnityEditor.PrefabUtility.UnloadPrefabContents(root); }
            }
            return sb.ToString();
        }

        static void MeshPart(string name, Transform parent, Vector3 pos, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>Saves (or replaces) a generated mesh as an asset in Art/Meshes so the prefab keeps it.</summary>
        static Mesh SaveMesh(Mesh m, string name)
        {
            System.IO.Directory.CreateDirectory("Assets/_TomatoSlam/Art/Meshes");
            string path = "Assets/_TomatoSlam/Art/Meshes/" + name + ".asset";
            m.name = name;
            var existing = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { UnityEditor.EditorUtility.CopySerialized(m, existing); UnityEditor.AssetDatabase.SaveAssets(); return existing; }
            UnityEditor.AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Upper half of an ellipsoid (the cap's crown), open at the bottom.</summary>
        static Mesh Dome(float rx, float h, float rz, int seg, int rings)
        {
            var verts = new System.Collections.Generic.List<Vector3>(); var tris = new System.Collections.Generic.List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float a = r / (float)rings * Mathf.PI * 0.5f;            // 0 = rim, 90deg = top
                float ring = Mathf.Cos(a), y = Mathf.Sin(a) * h;
                for (int i = 0; i <= seg; i++)
                {
                    float b = i / (float)seg * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Sin(b) * rx * ring, y, Mathf.Cos(b) * rz * ring));
                }
            }
            int row = seg + 1;
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < seg; i++)
                {
                    int a0 = r * row + i, a1 = a0 + 1, b0 = a0 + row, b1 = b0 + 1;
                    tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                }
            var m = new Mesh(); m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>The peak: a half-ring in front of the crown, bending down at the tip and the sides. Two-sided.</summary>
        static Mesh Peak(float rx, float rz, float len)
        {
            var verts = new System.Collections.Generic.List<Vector3>(); var tris = new System.Collections.Generic.List<int>();
            int seg = 16, steps = 5;
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                for (int i = 0; i <= seg; i++)
                {
                    float u = i / (float)seg * 2f - 1f;                         // -1 (left) .. 1 (right)
                    float ang = u * Mathf.PI * 0.42f;
                    float ex = Mathf.Sin(ang) * rx, ez = Mathf.Cos(ang) * rz;   // point on the crown rim
                    float reach = len * t * Mathf.Lerp(1f, 0.45f, Mathf.Abs(u));
                    Vector3 dir = new Vector3(Mathf.Sin(ang) * 0.35f, 0f, Mathf.Cos(ang)).normalized;
                    float y = -len * 0.18f * t * t - 0.03f * u * u * t;        // curves down at the tip and the sides
                    verts.Add(new Vector3(ex + dir.x * reach, y, ez + dir.z * reach));
                }
            }
            int row = seg + 1, n = verts.Count;
            for (int s = 0; s < steps; s++)
                for (int i = 0; i < seg; i++)
                {
                    int a0 = s * row + i, a1 = a0 + 1, b0 = a0 + row, b1 = b0 + 1;
                    tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });          // top
                }
            verts.AddRange(verts.GetRange(0, n));                              // underside (same points, flipped)
            int top = tris.Count;
            for (int k = 0; k < top; k += 3) tris.AddRange(new[] { tris[k] + n, tris[k + 2] + n, tris[k + 1] + n });
            var m = new Mesh(); m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = FindDeep(c, name); if (f != null) return f; }
            return null;
        }

        /// <summary>Top / width / depth of the head part of the skinned mesh, in Head-bone space.</summary>
        static void HeadBox(SkinnedMeshRenderer smr, Transform head, out float top, out float width, out float depth, out float centreZ)
        {
            top = 0.32f; width = 0.4f; depth = 0.4f; centreZ = 0f;
            var mesh = smr.sharedMesh; int hi = System.Array.IndexOf(smr.bones, head);
            if (mesh == null || hi < 0) return;
            var bw = mesh.boneWeights; var v = mesh.vertices; var bind = mesh.bindposes[hi];
            Vector3 min = Vector3.one * 999f, max = Vector3.one * -999f; int n = 0;
            for (int i = 0; i < v.Length && i < bw.Length; i++)
            {
                if (bw[i].boneIndex0 != hi || bw[i].weight0 < 0.5f) continue;
                Vector3 p = bind.MultiplyPoint3x4(v[i]);
                min = Vector3.Min(min, p); max = Vector3.Max(max, p); n++;
            }
            if (n == 0) return;
            top = max.y; width = max.x - min.x; depth = max.z - min.z; centreZ = (max.z + min.z) * 0.5f;
        }
#endif
    }
}
