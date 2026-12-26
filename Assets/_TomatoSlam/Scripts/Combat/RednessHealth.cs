using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// The "health" of Tomato Slam: how red a fighter's clothes are (0 = clean, 1 = soaked).
    /// At 100% the fighter is out. The shirt colour blends to red and splat blobs stick to the body.
    /// </summary>
    [DisallowMultipleComponent]
    public class RednessHealth : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Raised for every hit on any fighter: (victim, attacker or null).</summary>
        public static event Action<RednessHealth, TeamMember> AnyHit;

        [Header("Clothes")]
        [SerializeField] Renderer[] clothRenderers;
        [SerializeField] Color cleanColor = new Color(0.97f, 0.96f, 0.93f);
        [SerializeField] Color soakedColor = new Color(0.78f, 0.14f, 0.09f);

        [Tooltip("Single-mesh fighters: the shirt is a slot of this palette.")]
        [SerializeField] PaletteRenderer palette;
        [SerializeField] int clothSlot = -1;

        [Header("Splats")]
        [SerializeField] Transform visualRoot;
        [SerializeField] Material splatMaterial;
        [SerializeField] int maxBodySplats = 28;
        [Tooltip("Local height range of the shirt, where splats stick.")]
        [SerializeField] Vector2 shirtHeightRange = new Vector2(0.85f, 1.55f);
        [Tooltip("Half width (x) and half depth (y) of the shirt.")]
        [SerializeField] Vector2 shirtHalfSize = new Vector2(0.27f, 0.18f);

        [Header("Rigged characters")]
        [Tooltip("Bone the splats stick to so they move with the body (e.g. Spine). Defaults to Visual Root.")]
        [SerializeField] Transform splatAnchor;
        [Tooltip("Tip the body over in code when out. Turn off when a fall animation is used.")]
        [SerializeField] bool proceduralFall = true;

        readonly Queue<GameObject> bodySplats = new Queue<GameObject>();
        MaterialPropertyBlock block;
        Coroutine fallRoutine;
        Vector3 visualRestPosition;
        Quaternion visualRestRotation = Quaternion.identity;

        public float Redness { get; private set; }
        public bool IsOut { get; private set; }

        public event Action<float> RednessChanged;
        public event Action<RednessHealth, TeamMember> Eliminated;

        static void ClearStaticEvents() => AnyHit = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ClearStaticEvents();

        void Awake()
        {
            if (visualRoot != null)
            {
                visualRestPosition = visualRoot.localPosition;
                visualRestRotation = visualRoot.localRotation;
            }
            ApplyTint();
        }

        /// <summary>Editor/builder hook.</summary>
        public void Configure(Renderer[] cloth, Transform visual, Material splat)
        {
            clothRenderers = cloth;
            visualRoot = visual;
            splatMaterial = splat;
        }

        /// <summary>Editor/builder hook for palette (single-mesh) fighters.</summary>
        public void ConfigurePalette(PaletteRenderer p, int slot)
        {
            palette = p;
            clothSlot = slot;
        }

        /// <summary>Editor/builder hook for rigged characters.</summary>
        public void ConfigureRig(Transform anchor, Vector2 heightRange, Vector2 halfSize, bool useProceduralFall)
        {
            splatAnchor = anchor;
            shirtHeightRange = heightRange;
            shirtHalfSize = halfSize;
            proceduralFall = useProceduralFall;
        }

        public void ApplyHit(float amount, Vector3 worldPoint, TeamMember attacker)
        {
            if (IsOut) return;

            Redness = Mathf.Clamp01(Redness + amount);
            ApplyTint();
            AddBodySplat(worldPoint);
            RednessChanged?.Invoke(Redness);
            AnyHit?.Invoke(this, attacker);

            if (Redness >= 0.999f) Eliminate(attacker);
        }

        // ------------------------------------------------------------------ online (clients)

        /// <summary>Client: mirror the host's redness / out state.</summary>
        public void ApplyRemote(float redness, bool isOut)
        {
            bool roundReset = (IsOut && !isOut) || (Redness > 0.001f && redness <= 0.001f);
            if (roundReset)
            {
                ResetState();
                var cc = GetComponent<CharacterController>();
                if (cc != null) cc.enabled = true;
            }

            if (Mathf.Abs(redness - Redness) > 0.0005f)
            {
                Redness = Mathf.Clamp01(redness);
                ApplyTint();
                RednessChanged?.Invoke(Redness);
            }

            if (isOut && !IsOut) Eliminate(null);
        }

        /// <summary>Client: the host says a tomato hit here (point relative to this fighter).</summary>
        public void AddRemoteSplat(Vector3 localPoint, TeamMember attacker)
        {
            AddBodySplat(transform.TransformPoint(localPoint));
            AnyHit?.Invoke(this, attacker);
        }

        void Eliminate(TeamMember attacker)
        {
            IsOut = true;
            Redness = 1f;
            ApplyTint();

            // Out players stop blocking movement and tomatoes.
            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            if (visualRoot != null && proceduralFall)
            {
                if (fallRoutine != null) StopCoroutine(fallRoutine);
                fallRoutine = StartCoroutine(FallOver());
            }

            Eliminated?.Invoke(this, attacker);
        }

        IEnumerator FallOver()
        {
            Quaternion fromRot = visualRoot.localRotation;
            Quaternion toRot = visualRestRotation * Quaternion.Euler(-82f, 0f, 0f);
            Vector3 fromPos = visualRoot.localPosition;
            Vector3 toPos = visualRestPosition + new Vector3(0f, 0.18f, 0f);

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.45f;
                float e = 1f - (1f - Mathf.Clamp01(t)) * (1f - Mathf.Clamp01(t));
                visualRoot.localRotation = Quaternion.Slerp(fromRot, toRot, e);
                visualRoot.localPosition = Vector3.Lerp(fromPos, toPos, e);
                yield return null;
            }
            fallRoutine = null;
        }

        public void ResetState()
        {
            if (fallRoutine != null)
            {
                StopCoroutine(fallRoutine);
                fallRoutine = null;
            }

            IsOut = false;
            Redness = 0f;

            while (bodySplats.Count > 0)
            {
                var s = bodySplats.Dequeue();
                if (s != null) Destroy(s);
            }

            if (visualRoot != null)
            {
                visualRoot.localPosition = visualRestPosition;
                visualRoot.localRotation = visualRestRotation;
            }

            ApplyTint();
            RednessChanged?.Invoke(Redness);
        }

        /// <summary>The shirt colour at 0% red (the team colour).</summary>
        public void SetCleanColor(Color c)
        {
            cleanColor = c;
            ApplyTint();
        }

        void ApplyTint()
        {
            Color c = Color.Lerp(cleanColor, soakedColor, Mathf.SmoothStep(0f, 1f, Redness));
            if (palette != null && clothSlot >= 0) palette.SetColor(clothSlot, c);

            if (clothRenderers == null) return;
            if (block == null) block = new MaterialPropertyBlock();

            foreach (var r in clothRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                r.SetPropertyBlock(block);
            }
        }

        void AddBodySplat(Vector3 worldPoint)
        {
            if (visualRoot == null) return;

            // Project the hit onto an ellipse around the shirt so the blob sits on the cloth.
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            Vector2 dir = new Vector2(local.x, local.z);
            if (dir.sqrMagnitude < 0.0001f) dir = new Vector2(0f, 1f);
            dir.Normalize();

            float a = shirtHalfSize.x, b = shirtHalfSize.y;
            float radius = 1f / Mathf.Sqrt(dir.x * dir.x / (a * a) + dir.y * dir.y / (b * b));
            float y = Mathf.Clamp(local.y, shirtHeightRange.x, shirtHeightRange.y);

            Vector3 localPos = new Vector3(dir.x * radius * 0.92f, y, dir.y * radius * 0.92f);
            Vector3 worldNormal = transform.TransformDirection(new Vector3(dir.x, 0f, dir.y));

            var splat = SplatFX.CreateBlob("BodySplat", splatMaterial);
            splat.transform.SetPositionAndRotation(transform.TransformPoint(localPos), Quaternion.LookRotation(worldNormal));
            splat.transform.SetParent(splatAnchor != null ? splatAnchor : visualRoot, true);
            float size = UnityEngine.Random.Range(0.13f, 0.24f);
            splat.transform.localScale = new Vector3(size, size * UnityEngine.Random.Range(0.7f, 1.1f), 0.06f);

            bodySplats.Enqueue(splat);
            while (bodySplats.Count > maxBodySplats)
            {
                var old = bodySplats.Dequeue();
                if (old != null) Destroy(old);
            }
        }
    }
}
