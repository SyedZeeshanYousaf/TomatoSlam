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
            ApplyTeam();
        }

        /// <summary>Wears the shirt of the team picked in the lobby.</summary>
        public void ApplyTeam()
        {
            if (member == null) member = GetComponent<TeamMember>();
            if (member != null) member.SetTeam(GameSettings.PlayerTeam);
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
}
