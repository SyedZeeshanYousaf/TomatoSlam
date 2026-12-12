using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace TomatoSlam
{
    /// <summary>
    /// Small name + password account panel for the main menu (Sign up / Log in / Log out), on top of <see cref="CloudSave"/>.
    /// Build it once in edit mode (right-click this component: "Build Account Panel (Edit Mode)"); it lands under
    /// "Account Canvas" as normal objects you can move and restyle. Keep the object names listed in Bind().
    /// </summary>
    public class AccountPanel : MonoBehaviour
    {
        const string CanvasName = "Account Canvas";

        [Tooltip("Firebase Console > Authentication > Sign-in method > Google > Web SDK configuration > Web client ID")]
        [SerializeField] string googleWebClientId = "578423982837-g53op69a01998ebsoi21uuudh0rekuhe.apps.googleusercontent.com";

        Button accountButton, signUpButton, logInButton, logOutButton, closeButton, googleButton;
        GameObject orText;
        Text accountLabel, statusText, messageText;
        InputField nameField, passwordField;
        GameObject panel;
        bool busy;

        void Start()
        {
            if (!Bind())
            {
                // fallback when the panel has not been built into the scene yet
                Debug.LogWarning("[Account] 'Account Canvas' is not in the scene, building it at runtime. Use 'Build Account Panel (Edit Mode)' to edit it.");
                Build();
                if (!Bind()) return;
            }

            accountButton.onClick.AddListener(() => Show(true));
            closeButton.onClick.AddListener(() => Show(false));
            signUpButton.onClick.AddListener(SignUp);
            logInButton.onClick.AddListener(LogIn);
            logOutButton.onClick.AddListener(LogOut);
            if (googleButton != null) googleButton.onClick.AddListener(Google);
            if (!string.IsNullOrEmpty(googleWebClientId)) CloudSave.GoogleWebClientId = googleWebClientId.Trim();

            CloudSave.AccountChanged += Refresh;
            panel.SetActive(false);
            messageText.text = "";
            Refresh();
        }

        void OnDestroy() => CloudSave.AccountChanged -= Refresh;

        void Show(bool on)
        {
            if (busy) return;
            panel.SetActive(on);
            messageText.text = "";
            passwordField.text = "";
            if (on)
            {
                if (string.IsNullOrEmpty(nameField.text)) nameField.text = PlayerProfile.SavedName;
                Refresh();
                UISfx.Pop();
            }
        }

        void Refresh()
        {
            if (accountLabel == null) return;
            string account = CloudSave.AccountName;
            bool online = CloudSave.Ready;
            accountLabel.text = account != null ? account.ToUpperInvariant() : "SIGN UP / LOG IN";
            statusText.text = !online ? "Offline: account features are unavailable."
                : account != null ? "Signed in as  " + account + "\nYour progress is saved to this account."
                : "Playing as a guest.\nSign up to keep your progress on any phone.";

            bool signedIn = account != null;
            nameField.gameObject.SetActive(!signedIn);
            passwordField.gameObject.SetActive(!signedIn);
            signUpButton.gameObject.SetActive(!signedIn);
            logInButton.gameObject.SetActive(!signedIn);
            logOutButton.gameObject.SetActive(signedIn);
            if (orText != null) orText.SetActive(!signedIn);
            if (googleButton != null) googleButton.gameObject.SetActive(!signedIn);
            SetInteractable(online && !busy);
        }

        void SetInteractable(bool on)
        {
            signUpButton.interactable = on;
            logInButton.interactable = on;
            logOutButton.interactable = on;
            if (googleButton != null) googleButton.interactable = on;
        }

        void Google()
        {
            busy = true;
            SetInteractable(false);
            messageText.color = UIFactory.Cream;
            messageText.text = "Opening Google...";
            CloudSave.SignInWithGoogle((ok, error) =>
            {
                busy = false;
                if (ok)
                {
                    messageText.color = UIFactory.Saffron;
                    messageText.text = "Signed in with Google!";
                    UISfx.Ding(1.2f);
                }
                else ShowError(error);
                Refresh();
            });
        }

        void SignUp() => Run("Creating account...", done => CloudSave.SignUp(nameField.text, passwordField.text, done));

        void LogIn() => Run("Logging in...", done => CloudSave.LogIn(nameField.text, passwordField.text, done));

        void LogOut()
        {
            busy = true;
            SetInteractable(false);
            messageText.color = UIFactory.Cream;
            messageText.text = "Logging out...";
            CloudSave.LogOut(ok =>
            {
                busy = false;
                messageText.text = ok ? "Logged out. Playing as a guest." : "Couldn't log out. Try again.";
                Refresh();
            });
        }

        void Run(string working, System.Action<System.Action<bool, string>> action)
        {
            string err = CloudSave.Validate(nameField.text, passwordField.text);
            if (err != null) { ShowError(err); return; }

            busy = true;
            SetInteractable(false);
            messageText.color = UIFactory.Cream;
            messageText.text = working;
            action((ok, error) =>
            {
                busy = false;
                passwordField.text = "";
                if (ok)
                {
                    messageText.color = UIFactory.Saffron;
                    messageText.text = "Done!";
                    UISfx.Ding(1.2f);
                }
                else ShowError(error);
                Refresh();
            });
        }

        void ShowError(string text)
        {
            messageText.color = new Color(1f, 0.55f, 0.45f);
            messageText.text = text;
            UISfx.Pop();
        }

        // ================================================================== scene objects

        /// <summary>Finds the panel objects by name (so you can move and restyle them freely).</summary>
        bool Bind()
        {
            var r = FindCanvas();
            if (r == null) return false;
            accountButton = Find<Button>(r, "AccountButton");
            accountLabel = accountButton != null ? Find<Text>(accountButton.transform, "Label") : null;
            var p = Find<Transform>(r, "AccountPanel");
            statusText = Find<Text>(r, "StatusText");
            messageText = Find<Text>(r, "MessageText");
            nameField = Find<InputField>(r, "NameField");
            passwordField = Find<InputField>(r, "PasswordField");
            signUpButton = Find<Button>(r, "SignUpButton");
            logInButton = Find<Button>(r, "LogInButton");
            logOutButton = Find<Button>(r, "LogOutButton");
            closeButton = Find<Button>(r, "CloseButton");
            googleButton = Find<Button>(r, "GoogleButton");   // optional
            var or = Find<Transform>(r, "OrText");            // optional
            orText = or != null ? or.gameObject : null;
            if (accountButton == null || accountLabel == null || p == null || statusText == null || messageText == null ||
                nameField == null || passwordField == null || signUpButton == null || logInButton == null ||
                logOutButton == null || closeButton == null)
            {
                Debug.LogWarning("[Account] 'Account Canvas' is missing a named object (AccountButton/Label, AccountPanel, StatusText, " +
                                 "MessageText, NameField, PasswordField, SignUpButton, LogInButton, LogOutButton, CloseButton).");
                return false;
            }
            panel = p.gameObject;
            return true;
        }

        /// <summary>
        /// The account canvas in this scene: "Account Canvas", or (if you renamed it) the root object that holds
        /// both an "AccountButton" and an "AccountPanel".
        /// </summary>
        Transform FindCanvas()
        {
            var byName = GameObject.Find(CanvasName);
            if (byName != null) return byName.transform;
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (Find<Transform>(root.transform, "AccountButton") != null && Find<Transform>(root.transform, "AccountPanel") != null)
                    return root.transform;
            return null;
        }

        static T Find<T>(Transform root, string name) where T : Component
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.GetComponent<T>();
            return null;
        }

        /// <summary>Creates the default layout (used by the edit-mode builder, or at runtime as a fallback).</summary>
        void Build()
        {
            var root = UIFactory.CreateCanvas(CanvasName, 35).transform;

            // menu button (top right, under the TOMATO SHOP button)
            UIFactory.CreateButton("AccountButton", root, "SIGN UP / LOG IN", new Vector2(1f, 1f), new Vector2(-230f, -280f),
                new Vector2(400f, 62f), UIFactory.Azul, null, 24);

            var p = UIFactory.CreatePanel("AccountPanel", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(720f, 780f));
            p.raycastTarget = true;
            var t = p.transform;

            UIFactory.CreateHeading("Title", t, "ACCOUNT", 56, UIFactory.Saffron, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(660f, 72f));
            UIFactory.CreateButton("CloseButton", t, "X", new Vector2(1f, 1f), new Vector2(-46f, -46f),
                new Vector2(64f, 64f), UIFactory.DarkButton, null, 30);
            UIFactory.CreateText("StatusText", t, "", 26, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(660f, 70f));

            Field(t, "NameField", "Name", -230f, false);
            Field(t, "PasswordField", "Password", -330f, true);

            UIFactory.CreateText("MessageText", t, "", 26, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 310f), new Vector2(660f, 40f));

            UIFactory.CreateButton("SignUpButton", t, "SIGN UP", new Vector2(0.5f, 0f), new Vector2(-165f, 235f),
                new Vector2(300f, 76f), UIFactory.TomatoRed, null, 32);
            UIFactory.CreateButton("LogInButton", t, "LOG IN", new Vector2(0.5f, 0f), new Vector2(165f, 235f),
                new Vector2(300f, 76f), UIFactory.Olive, null, 32);
            UIFactory.CreateButton("LogOutButton", t, "LOG OUT", new Vector2(0.5f, 0f), new Vector2(0f, 235f),
                new Vector2(300f, 76f), UIFactory.DarkButton, null, 32);

            UIFactory.CreateText("OrText", t, "-------------  OR  -------------", 26, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 155f), new Vector2(660f, 36f));
            var google = UIFactory.CreateButton("GoogleButton", t, "SIGN IN WITH GOOGLE", new Vector2(0.5f, 0f), new Vector2(0f, 75f),
                new Vector2(520f, 76f), new Color(0.97f, 0.97f, 0.97f), null, 30);
            var gl = google.GetComponentInChildren<Text>();
            if (gl != null) gl.color = new Color(0.2f, 0.2f, 0.22f);
        }

        static void Field(Transform parent, string name, string placeholder, float y, bool password)
        {
            var bg = UIFactory.CreateImage(name, parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, y), new Vector2(520f, 76f), new Color(0.97f, 0.96f, 0.93f), RuntimeSprites.Rounded);
            bg.raycastTarget = true;
            var text = UIFactory.CreateText("Text", bg.transform, "", 34, new Color(0.15f, 0.1f, 0.08f), TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480f, 66f));
            text.supportRichText = false;
            var ph = UIFactory.CreateText("Placeholder", bg.transform, placeholder, 34, new Color(0.55f, 0.5f, 0.45f), TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480f, 66f));
            var field = bg.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            field.placeholder = ph;
            field.characterLimit = password ? 32 : CloudSave.MaxNameLength;
            field.contentType = password ? InputField.ContentType.Password : InputField.ContentType.Alphanumeric;
        }

#if UNITY_EDITOR
        /// <summary>Right-click this component: puts the account panel into the scene as editable objects.</summary>
        [ContextMenu("Build Account Panel (Edit Mode)")]
        void BakeInEditor()
        {
            if (Application.isPlaying) { Debug.LogWarning("[Account] Stop Play mode first."); return; }
            var oldCanvas = FindCanvas();
            var old = oldCanvas != null ? oldCanvas.gameObject : null;
            if (old != null)
            {
                if (!EditorUtility.DisplayDialog("Build Account Panel", "This replaces 'Account Canvas' (and your edits in it). Continue?", "Build", "Cancel")) return;
                Undo.DestroyObjectImmediate(old);
            }

            bool hadEventSystem = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() != null;
            Build();
            var canvas = GameObject.Find(CanvasName);
            Undo.RegisterCreatedObjectUndo(canvas, "Build Account Panel");
            if (!hadEventSystem)
            {
                var es = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
                if (es != null) Undo.RegisterCreatedObjectUndo(es.gameObject, "Build Account Panel");
            }
            SaveSprites(canvas.transform);

            // Save it the way the game starts: panel closed, signed-out buttons showing.
            // The "SIGN UP / LOG IN" button (AccountButton) opens it in Play mode.
            var logOut = Find<Transform>(canvas.transform, "LogOutButton");
            if (logOut != null) logOut.gameObject.SetActive(false);
            var accountPanel = Find<Transform>(canvas.transform, "AccountPanel");
            if (accountPanel != null) accountPanel.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
            Debug.Log("[Account] Account panel built under 'Account Canvas' (saved closed: tick 'AccountPanel' in the Hierarchy to edit it). Move/restyle it (keep the names). Save with Ctrl+S.");
        }

        /// <summary>The UI sprites are generated in code; save copies as assets so they stay in the scene.</summary>
        static void SaveSprites(Transform root)
        {
            const string parent = "Assets/_TomatoSlam/Art/Textures";
            const string dir = parent + "/AccountUI";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(parent, "AccountUI");
            var map = new System.Collections.Generic.Dictionary<Sprite, Sprite>();
            int n = 0;
            foreach (var img in root.GetComponentsInChildren<Image>(true))
            {
                var sp = img.sprite;
                if (sp == null || EditorUtility.IsPersistent(sp)) continue;
                if (!map.TryGetValue(sp, out var saved))
                {
                    string name = "AccountUI_" + (string.IsNullOrEmpty(sp.name) ? "Sprite" + n : sp.name) + "_" + n;
                    n++;
                    string path = dir + "/" + name + ".asset";
                    if (AssetDatabase.LoadMainAssetAtPath(path) != null) AssetDatabase.DeleteAsset(path);
                    var src = sp.texture;
                    var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { name = name, wrapMode = src.wrapMode, filterMode = src.filterMode };
                    tex.SetPixels32(src.GetPixels32());
                    tex.Apply();
                    AssetDatabase.CreateAsset(tex, path);
                    saved = Sprite.Create(tex, sp.rect, new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height),
                        sp.pixelsPerUnit, 0, SpriteMeshType.FullRect, sp.border);
                    saved.name = name;
                    AssetDatabase.AddObjectToAsset(saved, path);
                    map[sp] = saved;
                }
                img.sprite = saved;
            }
            AssetDatabase.SaveAssets();
        }
#endif
    }
}
