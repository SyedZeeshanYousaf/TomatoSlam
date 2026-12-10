using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TomatoSlam
{
    /// <summary>
    /// Draws many copies of the same mesh + material in one GPU-instanced draw call.
    /// Add an <see cref="InstancedMember"/> instead of a MeshRenderer to anything that appears
    /// in large numbers (splat blobs, juice drops, flying tomatoes, tomato pools).
    /// </summary>
    public class InstancedRenderer : MonoBehaviour
    {
        const int MaxPerCall = 1023;

        struct Key
        {
            public Mesh Mesh;
            public Material Material;
            public bool Shadows;

            public override int GetHashCode() =>
                (Mesh != null ? Mesh.GetHashCode() : 0) * 397 ^ (Material != null ? Material.GetHashCode() : 0) ^ (Shadows ? 1 : 0);

            public override bool Equals(object obj) =>
                obj is Key k && k.Mesh == Mesh && k.Material == Material && k.Shadows == Shadows;
        }

        static InstancedRenderer instance;
        static readonly Bounds HugeBounds = new Bounds(Vector3.zero, Vector3.one * 2000f);

        readonly Dictionary<Key, List<InstancedMember>> groups = new Dictionary<Key, List<InstancedMember>>();
        readonly Matrix4x4[] matrices = new Matrix4x4[MaxPerCall];
        readonly HashSet<Material> prepared = new HashSet<Material>();

        static InstancedRenderer Get()
        {
            if (instance == null)
            {
                var go = new GameObject("[InstancedRenderer]") { hideFlags = HideFlags.HideInHierarchy };
                instance = go.AddComponent<InstancedRenderer>();
            }
            return instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        internal static void Add(InstancedMember m)
        {
            if (m.Mesh == null || m.Material == null) return;
            var r = Get();
            var key = new Key { Mesh = m.Mesh, Material = m.Material, Shadows = m.CastShadows };
            if (!r.groups.TryGetValue(key, out var list)) r.groups[key] = list = new List<InstancedMember>();
            list.Add(m);
            if (r.prepared.Add(m.Material) && !m.Material.enableInstancing) m.Material.enableInstancing = true;
        }

        internal static void Remove(InstancedMember m)
        {
            if (instance == null || m.Mesh == null || m.Material == null) return;
            var key = new Key { Mesh = m.Mesh, Material = m.Material, Shadows = m.CastShadows };
            if (instance.groups.TryGetValue(key, out var list)) list.Remove(m);
        }

        void LateUpdate()
        {
            foreach (var pair in groups)
            {
                var list = pair.Value;
                if (list.Count == 0) continue;

                var rp = new RenderParams(pair.Key.Material)
                {
                    shadowCastingMode = pair.Key.Shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    receiveShadows = true,
                    worldBounds = HugeBounds,
                    layer = 0
                };

                int n = 0;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var m = list[i];
                    if (m == null) { list.RemoveAt(i); continue; }
                    matrices[n++] = m.transform.localToWorldMatrix;
                    if (n == MaxPerCall)
                    {
                        Graphics.RenderMeshInstanced(rp, pair.Key.Mesh, 0, matrices, n);
                        n = 0;
                    }
                }
                if (n > 0) Graphics.RenderMeshInstanced(rp, pair.Key.Mesh, 0, matrices, n);
            }
        }
    }
}
