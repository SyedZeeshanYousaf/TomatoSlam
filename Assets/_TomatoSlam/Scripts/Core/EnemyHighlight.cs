using System.Collections.Generic;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Focus aid: every living enemy (the team opposite to the local player) gets a pulsing yellow
    /// ring on the ground, a bobbing, spinning yellow arrow above the head, and a yellow Fresnel rim glow
    /// around the body (material Resources/Materials/EnemyFresnel.mat, shader TomatoSlam/Enemy Fresnel).
    /// Nothing to set up: it creates itself when the game starts and does nothing outside a match.
    /// Turn it off with EnemyHighlight.Enabled = false (saved in PlayerPrefs).
    /// </summary>
    public class EnemyHighlight : MonoBehaviour
    {
        const string PrefKey = "TomatoSlam.EnemyHighlight";

        static readonly Color Dim = new Color(1.00f, 0.80f, 0.05f);
        static readonly Color Bright = new Color(1.00f, 0.95f, 0.35f);

        const float PulseSpeed = 5f;
        const float ArrowHeight = 2.25f;

        static bool? enabledCache;
        static Mesh ringMesh;
        static Mesh arrowMesh;

        class Marker
        {
            public GameObject Root;
            public Transform Ring;
            public Transform Arrow;
            public float Phase;
            public Renderer[] Body;     // the fighter's own renderers (not the ring/arrow), which get the Fresnel glow
        }

        static Material fresnel;
        static bool fresnelLoaded;
        static readonly List<Material> matScratch = new List<Material>();

        /// <summary>The Fresnel rim material (a real asset you can tune); null if it's missing.</summary>
        static Material Fresnel
        {
            get
            {
                if (!fresnelLoaded)
                {
                    fresnelLoaded = true;
                    fresnel = Resources.Load<Material>("Materials/EnemyFresnel");
                    if (fresnel == null) Debug.LogWarning("[EnemyHighlight] Resources/Materials/EnemyFresnel.mat is missing: no rim glow.");
                }
                return fresnel;
            }
        }

        /// <summary>Adds or removes the Fresnel glow as an extra material on the fighter's body renderers.</summary>
        static void SetGlow(Marker m, bool on)
        {
            var glow = Fresnel;
            if (glow == null || m == null || m.Body == null) return;
            foreach (var r in m.Body)
            {
                if (r == null) continue;
                r.GetSharedMaterials(matScratch);
                bool has = matScratch.Contains(glow);
                if (on == has) continue;
                if (on) matScratch.Add(glow);
                else matScratch.RemoveAll(x => x == glow);
                r.sharedMaterials = matScratch.ToArray();
            }
        }

        readonly Dictionary<TeamMember, Marker> markers = new Dictionary<TeamMember, Marker>();
        readonly List<TeamMember> removeList = new List<TeamMember>();
        Material material;

        public static bool Enabled
        {
            get
            {
                if (!enabledCache.HasValue) enabledCache = PlayerPrefs.GetInt(PrefKey, 1) == 1;
                return enabledCache.Value;
            }
            set
            {
                enabledCache = value;
                PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindFirstObjectByType<EnemyHighlight>() != null) return;
            var go = new GameObject("Enemy Highlight");
            DontDestroyOnLoad(go);
            go.AddComponent<EnemyHighlight>();
        }

        void OnDestroy()
        {
            if (material != null) Destroy(material);
        }

        void LateUpdate()
        {
            Prune();

            var mm = MatchManager.Instance;
            var local = mm != null ? mm.LocalPlayer : null;
            if (!Enabled || mm == null || local == null)
            {
                SetAllVisible(false);
                return;
            }

            float t = Time.time;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * PulseSpeed);

            if (material != null)
            {
                Color c = Color.Lerp(Dim, Bright, pulse);
                material.SetColor("_BaseColor", c);
                material.color = c;
                material.SetColor("_EmissionColor", c * (0.6f + 0.8f * pulse));
            }

            foreach (var f in mm.Fighters)
            {
                if (f == null) continue;

                bool isEnemy = f.Team != local.Team && f.IsAlive;
                markers.TryGetValue(f, out Marker m);

                if (!isEnemy)
                {
                    if (m != null && m.Root != null) m.Root.SetActive(false);
                    SetGlow(m, false);
                    continue;
                }

                if (m == null || m.Root == null)
                {
                    if (material == null) material = MakeMaterial(f);
                    if (material == null) continue;
                    m = CreateMarker(f);
                    markers[f] = m;
                }

                if (!m.Root.activeSelf) m.Root.SetActive(true);
                SetGlow(m, true);   // (re-adds it if the fighter's look replaced its materials)

                // The ring breathes outward, the arrow bobs and spins.
                m.Ring.localScale = Vector3.one * (1f + 0.25f * pulse);
                var p = m.Arrow.localPosition;
                p.y = ArrowHeight + 0.12f * Mathf.Sin(t * 4f + m.Phase);
                m.Arrow.localPosition = p;
                m.Arrow.localRotation = Quaternion.Euler(0f, t * 120f + m.Phase * 57f, 0f);
                m.Arrow.localScale = Vector3.one * (1f + 0.12f * pulse);
            }
        }

        void Prune()
        {
            removeList.Clear();
            foreach (var kv in markers)
                if (kv.Key == null || kv.Value.Root == null) removeList.Add(kv.Key);
            foreach (var key in removeList) markers.Remove(key);
        }

        void SetAllVisible(bool visible)
        {
            foreach (var kv in markers)
            {
                if (kv.Value.Root != null && kv.Value.Root.activeSelf != visible)
                    kv.Value.Root.SetActive(visible);
                if (!visible) SetGlow(kv.Value, false);
            }
        }

        Marker CreateMarker(TeamMember fighter)
        {
            EnsureMeshes();
            var body = fighter.GetComponentsInChildren<Renderer>(true);   // before the marker parts exist

            var root = new GameObject("EnemyMarker");
            root.transform.SetParent(fighter.transform, false);

            var m = new Marker
            {
                Root = root,
                Ring = MakePart("Ring", root.transform, ringMesh),
                Arrow = MakePart("Arrow", root.transform, arrowMesh),
                Phase = Random.value * 6.28f,
                Body = body
            };
            m.Arrow.localPosition = new Vector3(0f, ArrowHeight, 0f);
            return m;
        }

        Transform MakePart(string partName, Transform parent, Mesh mesh)
        {
            var go = new GameObject(partName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        /// <summary>
        /// Reuses the fighter's own (URP) material as a base so the shader is guaranteed to be in the build,
        /// then swaps in a plain white texture so the colour is just our yellow.
        /// </summary>
        static Material MakeMaterial(TeamMember fighter)
        {
            Material src = null;
            foreach (var r in fighter.GetComponentsInChildren<Renderer>())
            {
                var sm = r.sharedMaterial;
                if (sm == null || sm.shader == null) continue;
                string n = sm.shader.name;
                if (n.Contains("Lit") && !n.Contains("Unlit") && !r.name.Contains("Splat")) { src = sm; break; }
            }

            Material m;
            if (src != null)
            {
                m = new Material(src);
            }
            else
            {
                var sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh == null) sh = Shader.Find("Sprites/Default");
                if (sh == null) return null;
                m = new Material(sh);
            }
            m.name = "EnemyHighlight (instance)";

            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply(false);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;

            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);          // visible from both sides
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            m.EnableKeyword("_EMISSION");
            m.enableInstancing = false;
            return m;
        }

        static void EnsureMeshes()
        {
            if (ringMesh == null) ringMesh = BuildRing(0.55f, 0.82f, 40, 0.04f);
            if (arrowMesh == null) arrowMesh = BuildArrow(0.30f, 0.50f);
        }

        /// <summary>Flat ring lying on the ground.</summary>
        static Mesh BuildRing(float inner, float outer, int segments, float y)
        {
            var verts = new Vector3[segments * 2];
            var normals = new Vector3[segments * 2];
            var tris = new int[segments * 6];

            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                verts[i * 2] = new Vector3(cos * inner, y, sin * inner);
                verts[i * 2 + 1] = new Vector3(cos * outer, y, sin * outer);
                normals[i * 2] = Vector3.up;
                normals[i * 2 + 1] = Vector3.up;
            }

            for (int i = 0; i < segments; i++)
            {
                int i0 = i * 2, i1 = i * 2 + 1;
                int n0 = ((i + 1) % segments) * 2, n1 = n0 + 1;
                int k = i * 6;
                tris[k] = i0; tris[k + 1] = i1; tris[k + 2] = n0;
                tris[k + 3] = n0; tris[k + 4] = i1; tris[k + 5] = n1;
            }

            var mesh = new Mesh { name = "EnemyRing" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Four-sided pyramid pointing down, tip at the origin.</summary>
        static Mesh BuildArrow(float radius, float height)
        {
            var verts = new Vector3[]
            {
                new Vector3(0f, 0f, 0f),                 // 0 tip
                new Vector3(radius, height, 0f),         // 1
                new Vector3(0f, height, radius),         // 2
                new Vector3(-radius, height, 0f),        // 3
                new Vector3(0f, height, -radius)         // 4
            };
            var tris = new int[]
            {
                0, 2, 1,
                0, 3, 2,
                0, 4, 3,
                0, 1, 4,
                1, 2, 3,
                1, 3, 4
            };

            var mesh = new Mesh { name = "EnemyArrow" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
