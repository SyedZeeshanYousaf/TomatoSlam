using UnityEngine;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// CHOOSE YOUR TEAM: opened by PLAY. Tap a shirt to pick TEAM WHITE or TEAM BLUE (the other one becomes the enemy),
    /// then START. The pick is remembered. Normal scene objects; only the clicks are hooked up at runtime.
    /// </summary>
    public class TeamSelect : MonoBehaviour
    {
        [SerializeField] string arenaScene = "Arena";
        [SerializeField] Button openButton, whiteCard, blueCard, startButton, backButton;
        [SerializeField] GameObject panel, whiteFrame, blueFrame;
        [SerializeField] Text whiteTag, blueTag;

        void Start()
        {
            if (panel != null) panel.SetActive(false);
            Hook(openButton, () => { panel.SetActive(true); Refresh(); });
            Hook(backButton, () => panel.SetActive(false));
            Hook(whiteCard, () => Pick(Team.White));
            Hook(blueCard, () => Pick(Team.Blue));
            Hook(startButton, () => SceneFader.Go(arenaScene));
            Refresh();
        }

        static void Hook(Button b, UnityEngine.Events.UnityAction a)
        {
            if (b == null) return;
            b.onClick.AddListener(UISfx.Pop);
            b.onClick.AddListener(a);
        }

        void Pick(Team team)
        {
            GameSettings.PlayerTeam = team;
            Refresh();
        }

        void Refresh()
        {
            Show(GameSettings.PlayerTeam);
            var fighter = FindFirstObjectByType<MenuFighter>();   // your player in the plaza puts the shirt on
            if (fighter != null) fighter.ApplyTeam();
        }

        /// <summary>Marks one team as yours and the other as the enemy.</summary>
        public void Show(Team mine)
        {
            Mark(whiteFrame, whiteTag, mine == Team.White);
            Mark(blueFrame, blueTag, mine == Team.Blue);
        }

        static void Mark(GameObject frame, Text tag, bool mine)
        {
            if (frame != null) frame.SetActive(mine);
            if (tag == null) return;
            tag.text = mine ? "YOUR TEAM" : "ENEMY";
            tag.color = mine ? MenuKit.Gold : new Color(0.80f, 0.72f, 0.62f);
        }

        /// <summary>Builds the hidden panel in this canvas (used once, in edit mode).</summary>
        public static TeamSelect Build(Transform canvas, Button open)
        {
            var holder = UIFactory.Stretch("TeamSelect", canvas);
            var ts = holder.gameObject.AddComponent<TeamSelect>();
            ts.openButton = open;
            ts.panel = SettingsPanel.Dim("TeamPanel", holder);

            var mid = new Vector2(0.5f, 0.5f);
            var board = MenuKit.Board("TeamBoard", ts.panel.transform, mid, mid, Vector2.zero, new Vector2(1180f, 820f));
            MenuKit.Heading("Title", board, "CHOOSE YOUR TEAM", 64, MenuKit.Cream, TextAnchor.MiddleCenter, new Vector2(0f, 330f), new Vector2(1000f, 90f));
            Card(board, "White", Team.White, -290f, out ts.whiteCard, out ts.whiteFrame, out ts.whiteTag);
            Card(board, "Blue", Team.Blue, 290f, out ts.blueCard, out ts.blueFrame, out ts.blueTag);
            MenuKit.Heading("VS", board, "VS", 72, MenuKit.Gold, TextAnchor.MiddleCenter, new Vector2(0f, 30f), new Vector2(160f, 90f));

            ts.backButton = MenuKit.Pill("TeamBack", board, mid, mid, new Vector2(-290f, -318f), new Vector2(360f, 104f), MenuArt.IconBack, "BACK", 42);
            ts.startButton = MenuKit.Gloss("StartButton", board, mid, new Vector2(290f, -318f), new Vector2(400f, 112f), MenuKit.Green,
                MenuArt.IconPlay, "START", null, 50);
            ts.Show(Team.Blue);
            ts.panel.SetActive(false);
            return ts;
        }

        static void Card(Transform board, string name, Team team, float x, out Button button, out GameObject frame, out Text tag)
        {
            var mid = new Vector2(0.5f, 0.5f);
            var pos = new Vector2(x, 25f);
            var f = UIFactory.CreateImage(name + "Frame", board, mid, mid, pos, new Vector2(448f, 508f), MenuKit.Gold, MenuArt.Get(MenuArt.Swatch));
            f.raycastTarget = false;
            frame = f.gameObject;

            var bg = UIFactory.CreateImage(name + "Card", board, mid, mid, pos, new Vector2(420f, 480f), Color.white, MenuArt.Get(MenuArt.Square));
            bg.raycastTarget = true;
            button = MenuKit.MakeButton(bg);
            MenuKit.Icon("Shirt", bg.transform, MenuArt.IconShirt, mid, new Vector2(0f, 62f), 270f).color = TeamInfo.GetShirtColor(team);
            MenuKit.Heading("Name", bg.transform, "TEAM " + TeamInfo.GetName(team), 42, TeamInfo.GetLabelColor(team), TextAnchor.MiddleCenter,
                new Vector2(0f, -122f), new Vector2(390f, 60f));
            tag = MenuKit.Heading("Tag", bg.transform, "", 32, MenuKit.Gold, TextAnchor.MiddleCenter, new Vector2(0f, -178f), new Vector2(390f, 50f));
        }
    }
}
