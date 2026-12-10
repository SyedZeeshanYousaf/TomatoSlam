using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TomatoSlam
{
    /// <summary>
    /// Cheap tomato effects built from primitives: ground/wall splats (pooled) and a juice burst.
    /// Swap for decals and particle systems later without touching gameplay code.
    /// </summary>
    public static class SplatFX
    {
        const int MaxSurfaceSplats = 220;

        static readonly Queue<GameObject> SurfaceSplats = new Queue<GameObject>();
        static Transform container;
        static Material fallbackMaterial;
        static Mesh sphereMesh, cylinderMesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SurfaceSplats.Clear();
            container = null;
            fallbackMaterial = null;
            sphereMesh = null;
            cylinderMesh = null;
        }

        public static Material Resolve(Material material)
        {
            if (material != null) return material;
            if (fallbackMaterial == null)
            {
                fallbackMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    color = new Color(0.72f, 0.12f, 0.07f)
                };
            }
            return fallbackMaterial;
        }

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(go);
            return mesh;
        }

        static Mesh SphereMesh => sphereMesh != null ? sphereMesh : (sphereMesh = PrimitiveMesh(PrimitiveType.Sphere));
        static Mesh CylinderMesh => cylinderMesh != null ? cylinderMesh : (cylinderMesh = PrimitiveMesh(PrimitiveType.Cylinder));

        /// <summary>A juice blob without a renderer: all blobs are drawn together in one instanced draw call.</summary>
        public static GameObject CreateBlob(string name, Material material)
        {
            var go = new GameObject(name);
            go.AddComponent<InstancedMember>().Set(SphereMesh, Resolve(material), false);
            return go;
        }

        static Transform Container
        {
            get
            {
                if (container == null) container = new GameObject("Splats").transform;
                return container;
            }
        }

        public static void SurfaceSplat(Vector3 point, Vector3 normal, Material material)
        {
            GameObject go = null;
            if (SurfaceSplats.Count >= MaxSurfaceSplats) go = SurfaceSplats.Dequeue();
            if (go == null)
            {
                go = new GameObject("Splat");
                go.AddComponent<InstancedMember>().Set(CylinderMesh, Resolve(material), false);
                go.transform.SetParent(Container, false);
            }

            float size = Random.Range(0.5f, 1.1f);
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            go.transform.SetPositionAndRotation(point + normal * 0.012f, rot);
            go.transform.localScale = new Vector3(size, 0.004f, size * Random.Range(0.65f, 1f));
            SurfaceSplats.Enqueue(go);
        }

        public static void Burst(Vector3 point, Vector3 normal, Material material)
        {
            for (int i = 0; i < 6; i++)
            {
                var drop = CreateBlob("Juice", material);
                drop.transform.position = point + normal * 0.05f;
                drop.transform.localScale = Vector3.one * Random.Range(0.05f, 0.1f);
                var rb = drop.AddComponent<Rigidbody>();
                rb.mass = 0.01f;
                rb.linearVelocity = (normal + Random.insideUnitSphere * 0.9f).normalized * Random.Range(2f, 4.5f);
                Object.Destroy(drop, 0.7f);
            }
        }

        public static void ClearAll()
        {
            while (SurfaceSplats.Count > 0)
            {
                var go = SurfaceSplats.Dequeue();
                if (go != null) Object.Destroy(go);
            }
        }
    }
}
