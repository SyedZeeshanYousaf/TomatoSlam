using UnityEngine;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// "RED CAP WINNER" popup over the final leaderboard: the top scorer's name, a character picture,
    /// and the red cap flying in and landing on the character's head. Then an X button closes it (back to the leaderboard).
    /// All PNGs (Art/UI/CapPopup). Saved in the Arena's HUD Canvas by PhoneBridge "cap-popup".
    /// </summary>
    public class CapWinnerPopup : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] RectTransform board, rays, character, cap, closeButton;
        [SerializeField] Text nameText, subText;
        [Tooltip("Seconds after FINAL RESULTS appear before the popup opens (lets the leaderboard count up first).")]
        [SerializeField] float delayAfterLeaderboard = 3f;
        [Tooltip("Seconds the cap takes to fly onto the head.")]
        [SerializeField] float flyTime = 0.9f;
        [Tooltip("Where the cap lands, relative to the character picture's centre (picture size = 1).")]
        [SerializeField] Vector2 capOnHead = new Vector2(0f, 0.348f);

        enum Phase { Waiting, Flying, Landed, Done }
        Phase phase = Phase.Done;
        bool shownThisMatch;
        float t, overTime = -1f;
        Vector2 capStart, capEnd;

        void Start()
        {
            if (panel != null) panel.SetActive(false);
            var b = closeButton != null ? closeButton.GetComponent<Button>() : null;
            if (b != null) b.onClick.AddListener(() => { UISfx.Pop(); Close(); });
        }

        void Update()
        {
            var match = MatchManager.Instance;
            if (match == null) return;
            float dt = Time.unscaledDeltaTime;

            if (match.State == MatchState.MatchOver)
            {
                if (overTime < 0f) overTime = Time.unscaledTime;
                if (!shownThisMatch && Time.unscaledTime - overTime >= delayAfterLeaderboard)
                {
                    shownThisMatch = true;
                    var top = CapKeeper.FindTop(match.Fighters, out int score);
                    if (top != null) Show(top.DisplayName, score);
                }
            }
            else { overTime = -1f; shownThisMatch = false; if (panel != null && panel.activeSelf) Close(); }

            if (panel == null || !panel.activeSelf) return;
            t += dt;
            if (rays != null) rays.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 18f);
            float pop = 1f + 0.15f * Mathf.Exp(-t * 9f) * Mathf.Sin(t * 22f);                   // board pops in
            if (board != null) board.localScale = Vector3.one * Mathf.Min(1f, t * 6f) * pop;

            if (phase == Phase.Flying)
            {
                float k = Mathf.Clamp01((t - 0.35f) / flyTime);                                      // a short wait, then fly
                float e = 1f - Mathf.Pow(1f - k, 3f);
                Vector2 p = Vector2.Lerp(capStart, capEnd, e) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 180f;   // arc
                cap.anchoredPosition = p;
                cap.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(40f, -6f, e) + Mathf.Sin(k * Mathf.PI * 3f) * 20f * (1f - k));
                cap.localScale = Vector3.one * Mathf.Lerp(1.7f, 1f, e);
                if (k >= 1f) { phase = Phase.Landed; t = 0f; UISfx.Ding(1.2f); UISfx.Pop(); }
            }
            else if (phase == Phase.Landed)
            {
                float sq = Mathf.Exp(-t * 10f) * Mathf.Sin(t * 30f) * 0.2f;                        // squash on the head
                cap.localScale = new Vector3(1f + sq, 1f - sq, 1f);
                if (character != null) character.localScale = new Vector3(1f - sq * 0.4f, 1f + sq * 0.4f, 1f);
                if (subText != null) subText.color = new Color(subText.color.r, subText.color.g, subText.color.b, Mathf.Clamp01(t * 4f));
                if (closeButton != null && t > 0.45f)
                {
                    if (!closeButton.gameObject.activeSelf) { closeButton.gameObject.SetActive(true); UISfx.Pop(); }
                    float c = Mathf.Clamp01((t - 0.45f) * 5f);
                    closeButton.localScale = Vector3.one * (c + Mathf.Sin(c * Mathf.PI) * 0.25f);
                }
                if (t > 1.5f) phase = Phase.Done;
            }
        }

        /// <summary>Opens the popup for this player and starts the cap flight.</summary>
        public void Show(string playerName, int points)
        {
            if (panel == null || cap == null || character == null) return;
            panel.SetActive(true);
            if (nameText != null) nameText.text = playerName.ToUpperInvariant();
            if (subText != null)
            {
                subText.text = $"{points} PTS  ·  WEARS THE RED CAP!";
                subText.color = new Color(subText.color.r, subText.color.g, subText.color.b, 0f);
            }
            if (closeButton != null) closeButton.gameObject.SetActive(false);
            Vector2 size = character.sizeDelta;
            capEnd = character.anchoredPosition + new Vector2(capOnHead.x * size.x, capOnHead.y * size.y);
            capStart = capEnd + new Vector2(520f, 420f);
            cap.anchoredPosition = capStart;
            character.localScale = Vector3.one;
            t = 0f;
            phase = Phase.Flying;
            UISfx.Whoosh();
        }

        public void Close()
        {
            if (panel != null) panel.SetActive(false);
            phase = Phase.Done;
        }

#if UNITY_EDITOR
        const string Art = "Assets/_TomatoSlam/Art/UI/CapPopup/";

        static Sprite Png(string name)
        {
            string path = Art + name + ".png";
            var ti = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.TextureImporter;
            if (ti != null && (ti.textureType != UnityEditor.TextureImporterType.Sprite || ti.mipmapEnabled))
            {
                ti.textureType = UnityEditor.TextureImporterType.Sprite;
                ti.spriteImportMode = UnityEditor.SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Image Pic(string name, Transform parent, Sprite s, Vector2 pos, Vector2 size)
        {
            var img = UIFactory.CreateImage(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size, Color.white);
            img.sprite = s; img.preserveAspect = true; img.raycastTarget = false;
            return img;
        }

        /// <summary>Builds the popup (hidden) in this canvas, on top of everything.</summary>
        public static CapWinnerPopup BuildInEditor(Transform canvas)
        {
            var old = canvas.Find("CapWinnerPopup");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var holder = UIFactory.Stretch("CapWinnerPopup", canvas);
            holder.SetAsLastSibling();
            var p = holder.gameObject.AddComponent<CapWinnerPopup>();

            var dim = UIFactory.CreateImage("Panel", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.65f));
            var dr = dim.rectTransform; dr.anchorMin = Vector2.zero; dr.anchorMax = Vector2.one; dr.sizeDelta = Vector2.zero;
            dim.raycastTarget = true;
            p.panel = dim.gameObject;

            p.board = MenuKit.Board("Board", dim.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 860f));
            MenuKit.Heading("Title", p.board, "RED CAP WINNER!", 62, MenuKit.Gold, TextAnchor.MiddleCenter, new Vector2(0f, 360f), new Vector2(700f, 90f));
            p.rays = Pic("Rays", p.board, Png("CapPopup_Rays"), new Vector2(0f, 40f), new Vector2(600f, 600f)).rectTransform;
            p.character = Pic("Character", p.board, Png("CapPopup_Character"), new Vector2(0f, 20f), new Vector2(440f, 440f)).rectTransform;
            p.cap = Pic("Cap", p.board, Png("CapPopup_RedCap"), new Vector2(0f, 20f + 0.348f * 440f), new Vector2(216f, 127f)).rectTransform;
            p.nameText = MenuKit.Heading("PlayerName", p.board, "PLAYER", 56, MenuKit.Cream, TextAnchor.MiddleCenter, new Vector2(0f, -250f), new Vector2(700f, 80f));
            p.subText = MenuKit.Body("Points", p.board, "0 PTS  ·  WEARS THE RED CAP!", 30, MenuKit.Gold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -315f), new Vector2(700f, 44f));
            var close = UIFactory.CreateImage("CloseButton", p.board, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(330f, 380f), new Vector2(110f, 110f), Color.white);
            close.sprite = Png("CapPopup_Close"); close.preserveAspect = true; close.raycastTarget = true;
            close.gameObject.AddComponent<Button>();
            p.closeButton = close.rectTransform;
            close.gameObject.SetActive(false);

            dim.gameObject.SetActive(false);
            return p;
        }
#endif
    }
}
