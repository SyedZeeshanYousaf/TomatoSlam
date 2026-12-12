using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// The player's fighter standing in a menu scene: wears the saved look, breathes a little and (if draggable)
    /// can be turned by dragging anywhere that isn't UI. Its gameplay scripts are switched off when it is placed.
    /// </summary>
    public class MenuFighter : MonoBehaviour
    {
        [Tooltip("Drag (mouse or finger) on the 3D scene to turn the character.")]
        public bool draggable;
        [Tooltip("Degrees per screen pixel while dragging.")]
        public float dragSpeed = 0.4f;
        [Tooltip("Gentle idle turn back and forth, in degrees (0 = still).")]
        public float idleSway = 5f;

        TeamMember member;
        float baseYaw, dragYaw, spin, idleTime;
        bool dragging;
        Vector2 lastPointer;
        int shownLook = -1, frames;

        void Start()
        {
            member = GetComponent<TeamMember>();
            baseYaw = transform.eulerAngles.y;
            ApplyLook();
        }

        /// <summary>Re-dress with the saved look (call after changing colours).</summary>
        public void ApplyLook(bool force = false)
        {
            int look = PlayerProfile.Look;
            if (member != null && (force || look != shownLook || member.Look != look))
            {
                shownLook = look;
                member.SetLook(look);
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            idleTime += dt;
            ApplyLook(frames++ < 3); // first frames: re-apply in case other scripts were still setting up

            if (draggable)
            {
                var pointer = Pointer.current;
                if (pointer != null)
                {
                    Vector2 pos = pointer.position.ReadValue();
                    if (pointer.press.wasPressedThisFrame && !OverUI(pos)) { dragging = true; lastPointer = pos; spin = 0f; }
                    if (!pointer.press.isPressed) dragging = false;
                    if (dragging)
                    {
                        float dx = pos.x - lastPointer.x;
                        lastPointer = pos;
                        dragYaw -= dx * dragSpeed;
                        spin = -dx * dragSpeed / Mathf.Max(dt, 0.001f);
                    }
                }
                if (!dragging)
                {
                    dragYaw += spin * dt;                      // flick keeps spinning a little
                    spin = Mathf.Lerp(spin, 0f, 1f - Mathf.Exp(-4f * dt));
                }
            }

            float sway = dragging || Mathf.Abs(spin) > 5f ? 0f : Mathf.Sin(idleTime * 0.8f) * idleSway;
            transform.rotation = Quaternion.Euler(0f, baseYaw + dragYaw + sway, 0f);
        }

        static readonly List<RaycastResult> hits = new List<RaycastResult>();

        static bool OverUI(Vector2 screen)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var data = new PointerEventData(es) { position = screen };
            hits.Clear();
            es.RaycastAll(data, hits);
            return hits.Count > 0;
        }

#if UNITY_EDITOR
        /// <summary>Editor: switches the gameplay scripts off on a fighter used for display.</summary>
        public static void MakeDisplayOnly(GameObject go)
        {
            foreach (var b in go.GetComponents<Behaviour>())
                if (b is CharacterMotor || b is PlayerController || b is BotBrain || b is TomatoThrower ||
                    b is TrajectoryPreview || b is BlockyAnimator || b is RednessHealth)
                    b.enabled = false;
            var cc = go.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            var line = go.GetComponent<LineRenderer>();
            if (line != null) line.enabled = false;
            var marker = MenuKit.Find(go.transform, "LandingMarker");
            if (marker != null) marker.gameObject.SetActive(false);
        }
#endif
    }

    /// <summary>Slow, dreamy camera drift for menu scenes (moves around where you placed the camera).</summary>
    public class MenuCameraDrift : MonoBehaviour
    {
        [Tooltip("How far the camera floats on each local axis (metres).")]
        public Vector3 amount = new Vector3(0.35f, 0.12f, 0.25f);
        [Tooltip("Gentle look-around, in degrees.")]
        public float lookAmount = 0.8f;
        [Tooltip("Cycles per minute.")]
        public float speed = 4f;

        Vector3 p0;
        Quaternion r0;

        void Start()
        {
            p0 = transform.position;
            r0 = transform.rotation;
        }

        void LateUpdate()
        {
            float t = Time.unscaledTime * speed / 60f * Mathf.PI * 2f;
            var local = new Vector3(Mathf.Sin(t) * amount.x, Mathf.Sin(t * 0.73f + 1.3f) * amount.y, Mathf.Sin(t * 0.51f + 0.4f) * amount.z);
            transform.position = p0 + r0 * local;
            transform.rotation = r0 * Quaternion.Euler(Mathf.Sin(t * 0.83f + 2f) * lookAmount * 0.5f, Mathf.Sin(t * 0.61f) * lookAmount, 0f);
        }
    }

    /// <summary>Quick fade to a warm colour between the menu scenes.</summary>
    public class SceneFader : MonoBehaviour
    {
        static SceneFader current;
        Image image;

        /// <summary>Fades out, loads the scene, fades back in.</summary>
        public static void Go(string scene)
        {
            if (current != null) return; // already switching
            var go = new GameObject("[Scene Fader]");
            DontDestroyOnLoad(go);
            current = go.AddComponent<SceneFader>();
            current.StartCoroutine(current.Run(scene));
        }

        IEnumerator Run(string scene)
        {
            var canvas = UIFactory.CreateCanvas("Fade Canvas", 900);
            canvas.transform.SetParent(transform, false);
            image = UIFactory.Stretch("Fade", canvas.transform).gameObject.AddComponent<Image>();
            image.color = new Color(0.24f, 0.11f, 0.04f, 0f);
            image.raycastTarget = true;

            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.22f) { SetAlpha(t); yield return null; }
            SetAlpha(1f);
            var op = SceneManager.LoadSceneAsync(scene);
            while (op != null && !op.isDone) yield return null;
            yield return null;
            for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.3f) { SetAlpha(t); yield return null; }
            current = null;
            Destroy(gameObject);
        }

        void SetAlpha(float a)
        {
            var c = image.color;
            c.a = Mathf.SmoothStep(0f, 1f, a);
            image.color = c;
        }
    }
}
