using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace TomatoSlam
{
    /// <summary>
    /// CharacterCustomization scene: BACK (to the lobby), TOUCH CONTROLS, TOMATO SHOP and the YOUR PLAYER board
    /// (name, skin / hair / trousers / shoes, random look). Your fighter stands in the street next to the board and
    /// can be turned by dragging.
    /// The UI is a normal object tree under "Customize Canvas" (built once in edit mode: right-click this component,
    /// "Build Customize UI (Edit Mode)"). Buttons are connected by name at runtime, so keep the names.
    /// </summary>
    public class CustomizeMenu : MonoBehaviour
    {
        public const string CanvasName = "Customize Canvas";

        [SerializeField] string lobbyScene = "GameLobby";
        [SerializeField] string shopScene = "Shop";

        readonly Image[] swatches = new Image[PlayerProfile.PartCount];
        Text controlsLabel;
        InputField nameField;
        MenuFighter fighter;

        void Start()
        {
            PlayerController.SetCursorLocked(false);
            CashSystem.WalletBadgeVisible = false;

            var canvas = GameObject.Find(CanvasName);
            if (canvas == null)
            {
                Build();
                canvas = GameObject.Find(CanvasName);
            }
            Bind(canvas.transform);
            fighter = FindFirstObjectByType<MenuFighter>();
            RefreshLook();
        }

        void OnDestroy() => CashSystem.WalletBadgeVisible = true;

        // ------------------------------------------------------------------ behaviour

        void Bind(Transform root)
        {
            MenuKit.Wire(root, "BackButton", Back);
            MenuKit.Wire(root, "ShopButton", () => { SaveName(); ShopScene.ReturnTo = gameObject.scene.name; SceneFader.Go(shopScene); });
            var controls = MenuKit.Wire(root, "ControlsButton", CycleControls);
            if (controls != null) controlsLabel = MenuKit.Find<Text>(controls.transform, "Label");
            MenuKit.Wire(root, "RandomButton", RandomLook);

            for (int i = 0; i < PlayerProfile.PartCount; i++)
            {
                var part = (PlayerProfile.Part)i;
                MenuKit.Wire(root, part + "Prev", () => ChangePart(part, -1));
                MenuKit.Wire(root, part + "Next", () => ChangePart(part, 1));
                swatches[i] = MenuKit.Find<Image>(MenuKit.Find(root, part + "Swatch"), "Color");
            }

            nameField = MenuKit.Find<InputField>(root, "NameField");
            if (nameField != null)
            {
                nameField.characterLimit = PlayerProfile.MaxNameLength;
                nameField.onValidateInput += (t, i, c) => PlayerProfile.IsAllowed(c) ? c : '\0';
                nameField.text = PlayerProfile.SavedName;
                nameField.onEndEdit.AddListener(v =>
                {
                    PlayerProfile.Name = v;
                    nameField.text = PlayerProfile.SavedName;
                });
            }
            RefreshControls();
        }

        void Back()
        {
            SaveName();
            SceneFader.Go(lobbyScene);
        }

        void SaveName()
        {
            if (nameField != null) PlayerProfile.Name = nameField.text;
        }

        void CycleControls()
        {
            GameSettings.TouchControls = GameSettings.Next(GameSettings.TouchControls);
            RefreshControls();
        }

        void RefreshControls()
        {
            string mode = GameSettings.TouchControls switch
            {
                TouchControlsMode.On => "ON",
                TouchControlsMode.Off => "OFF",
                _ => "AUTO"
            };
            if (controlsLabel != null) controlsLabel.text = $"TOUCH CONTROLS: {mode}";
        }

        void ChangePart(PlayerProfile.Part part, int step)
        {
            PlayerProfile.Cycle(part, step);
            RefreshLook();
        }

        void RandomLook()
        {
            PlayerProfile.Randomize();
            UISfx.Ding(1.1f);
            RefreshLook();
        }

        void RefreshLook()
        {
            int look = PlayerProfile.Look;
            for (int i = 0; i < swatches.Length; i++)
                if (swatches[i] != null) swatches[i].color = PlayerProfile.ColorOf(look, (PlayerProfile.Part)i);
            if (fighter != null) fighter.ApplyLook();
        }

        // ------------------------------------------------------------------ layout (built once in edit mode)

        /// <summary>Creates the customization UI under "Customize Canvas".</summary>
        public void Build()
        {
            var canvas = MenuKit.MakeCanvas(CanvasName, 0);
            Transform root = canvas.transform;

            var back = MenuKit.Pill("BackButton", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -36f),
                new Vector2(300f, 96f), MenuArt.IconBack, "BACK", 40);
            AddIntro(back.gameObject, new Vector2(-400f, 0f), 0.05f);

            var cash = MenuKit.CashBadge(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -150f));
            AddIntro(cash.gameObject, new Vector2(-400f, 0f), 0.12f);

            var controls = MenuKit.Pill("ControlsButton", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -36f),
                new Vector2(500f, 88f), MenuArt.IconCar, "TOUCH CONTROLS: AUTO", 30);
            AddIntro(controls.gameObject, new Vector2(0f, 200f), 0.1f);
            var shop = MenuKit.Pill("ShopButton", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -136f),
                new Vector2(500f, 88f), MenuArt.IconTomato, "TOMATO SHOP", 32);
            AddIntro(shop.gameObject, new Vector2(0f, 300f), 0.16f);

            // YOUR PLAYER board
            var board = MenuKit.Board("PlayerBoard", root, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-60f, -106f),
                new Vector2(740f, 740f));
            AddIntro(board.gameObject, new Vector2(820f, 0f), 0.15f);
            var top = new Vector2(0.5f, 1f);
            MenuKit.Plank("Header", board, top, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(520f, 104f), MenuKit.Gold, "YOUR PLAYER", 52);

            MenuKit.Heading("NameLabel", board, "NAME:", 32, MenuKit.Cream, TextAnchor.MiddleLeft, new Vector2(-300f, -92f), new Vector2(300f, 44f), top,
                new Vector2(0f, 0.5f));
            MenuKit.Field("NameField", board, top, new Vector2(0f, -158f), new Vector2(620f, 92f), "TYPE YOUR NAME", 42, PlayerProfile.MaxNameLength);

            for (int i = 0; i < PlayerProfile.PartCount; i++)
            {
                var part = (PlayerProfile.Part)i;
                float y = -270f - i * 98f;
                MenuKit.Heading(part + "Label", board, PlayerProfile.Label(part).ToUpperInvariant(), 34, MenuKit.Cream, TextAnchor.MiddleLeft,
                    new Vector2(-300f, y), new Vector2(260f, 50f), top, new Vector2(0f, 0.5f));
                MenuKit.Square(part + "Prev", board, top, new Vector2(70f, y), 80f, MenuArt.IconLeft);
                var frame = UIFactory.CreateImage(part + "Swatch", board, top, new Vector2(0.5f, 0.5f), new Vector2(180f, y),
                    new Vector2(116f, 80f), Color.white, MenuArt.Get(MenuArt.Square));
                UIFactory.CreateImage("Color", frame.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f),
                    new Vector2(84f, 50f), Color.white, MenuArt.Get(MenuArt.Swatch));
                MenuKit.Square(part + "Next", board, top, new Vector2(290f, y), 80f, MenuArt.IconRight);
            }

            MenuKit.Gloss("RandomButton", board, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(460f, 96f), MenuKit.Orange,
                MenuArt.IconHanger, "RANDOM LOOK", null, 38);

            // hint under the 3D character
            var hint = MenuKit.Body("DragHint", root, "<   DRAG TO TURN   >", 30, MenuKit.Cream, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(560f, 40f), new Vector2(500f, 40f));
            AddIntro(hint.gameObject, new Vector2(0f, -120f), 0.5f);
        }

        static void AddIntro(GameObject go, Vector2 from, float delay)
        {
            var i = go.AddComponent<UIIntro>();
            i.from = from;
            i.delay = delay;
        }

#if UNITY_EDITOR
        /// <summary>Right-click this component: puts the customization UI into the scene as editable objects.</summary>
        [ContextMenu("Build Customize UI (Edit Mode)")]
        void BakeInEditor()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Customize] Stop Play mode first."); return; }
            var old = GameObject.Find(CanvasName);
            if (old != null)
            {
                if (!EditorUtility.DisplayDialog("Build Customize UI", "This replaces 'Customize Canvas' (and your edits in it). Continue?", "Build", "Cancel")) return;
                Undo.DestroyObjectImmediate(old);
            }
            MenuArt.EnsureAll();
            Build();
            Undo.RegisterCreatedObjectUndo(GameObject.Find(CanvasName), "Build Customize UI");
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log("[Customize] UI built under 'Customize Canvas'. Move/restyle it (keep the names). Save with Ctrl+S.");
        }
#endif
    }
}
