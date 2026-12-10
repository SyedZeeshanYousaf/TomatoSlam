using UnityEngine;

namespace TomatoSlam
{
    /// <summary>Makes this object drawn by the <see cref="InstancedRenderer"/> (no MeshRenderer needed).</summary>
    [DisallowMultipleComponent]
    public class InstancedMember : MonoBehaviour
    {
        [SerializeField] Mesh mesh;
        [SerializeField] Material material;
        [SerializeField] bool castShadows;

        bool registered;

        public Mesh Mesh => mesh;
        public Material Material => material;
        public bool CastShadows => castShadows;

        public void Set(Mesh newMesh, Material newMaterial, bool shadows)
        {
            if (registered) { InstancedRenderer.Remove(this); registered = false; }
            mesh = newMesh;
            material = newMaterial;
            castShadows = shadows;
            if (Application.isPlaying && isActiveAndEnabled) { InstancedRenderer.Add(this); registered = true; }
        }

        void OnEnable()
        {
            if (registered) return;
            InstancedRenderer.Add(this);
            registered = true;
        }

        void OnDisable()
        {
            if (!registered) return;
            InstancedRenderer.Remove(this);
            registered = false;
        }
    }
}
