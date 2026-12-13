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

        Button accountButton, signUpButton, logInButton, logOutButton, closeButton, googleButton, forgotButton;
        const string LastEmailKey = "TomatoSlam.LastEmail";
        // message colours: bright on the brown panel, with a dark outline (see StyleMessage)
        static readonly Color OkColor = new Color(0.62f, 1f, 0.45f);
        static readonly Color ErrorColor = new Color(1f, 0.58f, 0.48f);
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
            if (forgotButton != null) forgotButton.onClick.AddListener(ForgotPassword);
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
                if (string.IsNullOrEmpty(nameField.text)) nameField.text = PlayerPrefs.GetString(LastEmailKey, "");
                Refresh();
                UISfx.Pop();
            }
        }

        void Refresh()
        {
            if (accountLabel == null) return;
            string account = CloudSave.AccountName;
            bool online = CloudSave.Ready;
            accountLabel.text = account != null ? account.ToUpperInvariant() : "LOG IN / SIGN UP";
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
            if (forgotButton != null) forgotButton.gameObject.SetActive(!signedIn);
            SetInteractable(online && !busy);
        }

        void SetInteractable(bool on)
        {
            signUpButton.interactable = on;
            logInButton.interactable = on;
            logOutButton.interactable = on;
            if (googleButton != null) googleButton.interactable = on;
            if (forgotButton != null) forgotButton.interactable = on;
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
                    messageText.color = OkColor;
                    messageText.text = "Signed in with Google!";
                    UISfx.Ding(1.2f);
                }
                else ShowError(error);
                Refresh();
            });
        }

        // The first field (named "NameField" in the scene) is the EMAIL field.
        void SignUp() => Run("Creating account...", CloudSave.ValidateSignUp(nameField.text, passwordField.text),
            done => CloudSave.SignUp(nameField.text, passwordField.text, done));

        void LogIn() => Run("Logging in...", CloudSave.ValidateLogIn(nameField.text, passwordField.text),
            done => CloudSave.LogIn(nameField.text, passwordField.text, done));

        /// <summary>FORGOT PASSWORD?: sends Firebase's reset email to the address typed in the Email field.</summary>
        void ForgotPassword()
        {
            if (busy) return;
            busy = true;
            SetInteractable(false);
            messageText.color = UIFactory.Cream;
            messageText.text = "Sending reset email...";
            CloudSave.ResetPassword(nameField.text, (ok, message) =>
            {
                busy = false;
                if (ok)
                {
                    PlayerPrefs.SetString(LastEmailKey, nameField.text.Trim());
                    messageText.color = OkColor;
                    messageText.text = message;
                    UISfx.Ding(1.2f);
                }
                else ShowError(message);
                Refresh();
            });
        }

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

        void Run(string working, string validationError, System.Action<System.Action<bool, string>> action)
        {
            if (validationError != null) { ShowError(validationError); return; }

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
                    if (nameField.text.Contains("@")) PlayerPrefs.SetString(LastEmailKey, nameField.text.Trim());
                    messageText.color = OkColor;
                    messageText.text = "Done!";
                    UISfx.Ding(1.2f);
                }
                else ShowError(error);
                Refresh();
            });
        }

        void ShowError(string text)
        {
            messageText.color = ErrorColor;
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
            forgotButton = Find<Button>(r, "ForgotButton");   // optional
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

        /// <summary>LOG IN / SIGN UP: blue glossy button with a person icon, top right under the cash badge.</summary>
        static void BuildAccountButton(Transform root)
        {
            MenuKit.Gloss("AccountButton", root, new Vector2(1f, 1f), new Vector2(-228f, -186f), new Vector2(376f, 80f),
                MenuKit.Blue, MenuArt.IconUser, "LOG IN / SIGN UP", null, 30);
        }

#if UNITY_EDITOR
        /// <summary>Replaces only the AccountButton with the new look (keeps the rest of the account canvas as it is).</summary>
        public bool RestyleAccountButtonInEditor()
        {
            var canvas = FindCanvas();
            var old = canvas != null ? Find<Transform>(canvas, "AccountButton") : null;
            if (old == null) return false;
            var parent = old.parent;
            int index = old.GetSiblingIndex();
            Undo.DestroyObjectImmediate(old.gameObject);
            BuildAccountButton(parent);
            var made = parent.Find("AccountButton");
            made.SetSiblingIndex(index);
            Undo.RegisterCreatedObjectUndo(made.gameObject, "Restyle Account button");
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
            return true;
        }
#endif

        /// <summary>Creates the default layout (used by the edit-mode builder, or at runtime as a fallback).</summary>
        void Build()
        {
            var root = UIFactory.CreateCanvas(CanvasName, 35).transform;

            BuildAccountButton(root);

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

            Field(t, "NameField", "Email", -230f, false);   // (kept the object name "NameField" so older scenes still work)
            Field(t, "PasswordField", "Password", -330f, true);
            BuildForgotButton(t);

            StyleMessage(UIFactory.CreateText("MessageText", t, "", 26, UIFactory.Cream, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 310f), new Vector2(660f, 40f)));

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
            field.characterLimit = password ? 32 : CloudSave.MaxEmailLength;
            field.contentType = password ? InputField.ContentType.Password : InputField.ContentType.EmailAddress;
        }

        /// <summary>
        /// The message line (errors, "reset link sent"...): wraps inside the panel, shrinks long messages to fit,
        /// and has a dark outline so it reads on the brown panel.
        /// </summary>
        static Text StyleMessage(Text t)
        {
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 322f);   // between FORGOT PASSWORD? and the SIGN UP / LOG IN buttons
            rt.sizeDelta = new Vector2(640f, 92f);
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.fontSize = 26;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 18;
            t.resizeTextMaxSize = 26;
            t.lineSpacing = 0.95f;
            var o = t.GetComponent<Outline>();
            if (o == null) o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.12f, 0.05f, 0.02f, 0.95f);
            o.effectDistance = new Vector2(2f, -2f);
            return t;
        }

#if UNITY_EDITOR
        /// <summary>Saved scene: applies the message style above to the existing MessageText.</summary>
        public bool StyleMessageInEditor()
        {
            var canvas = FindCanvas();
            var t = canvas != null ? Find<Text>(canvas, "MessageText") : null;
            if (t == null) return false;
            Undo.RecordObject(t, "Message style");
            Undo.RecordObject(t.rectTransform, "Message style");
            if (t.GetComponent<Outline>() == null) Undo.AddComponent<Outline>(t.gameObject);
            StyleMessage(t);
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
            return true;
        }
#endif

        /// <summary>"FORGOT PASSWORD?" link under the password field (right aligned).</summary>
        static void BuildForgotButton(Transform panel)
        {
            var label = UIFactory.CreateText("ForgotButton", panel, "FORGOT PASSWORD?", 24, UIFactory.Saffron, TextAnchor.MiddleRight,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(110f, -392f), new Vector2(300f, 40f));
            label.raycastTarget = true;
            var button = label.gameObject.AddComponent<Button>();
            button.targetGraphic = label;
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.92f, 0.75f);
            colors.pressedColor = new Color(0.8f, 0.7f, 0.5f);
            button.colors = colors;
        }

#if UNITY_EDITOR
        /// <summary>Saved scene: turns the Name field into the Email field and adds FORGOT PASSWORD? (keeps everything else).</summary>
        public bool UpdateForEmailInEditor()
        {
            var canvas = FindCanvas();
            if (canvas == null) return false;
            bool changed = false;
            var field = Find<InputField>(canvas, "NameField");
            if (field != null)
            {
                Undo.RecordObject(field, "Email field");
                field.characterLimit = CloudSave.MaxEmailLength;
                field.contentType = InputField.ContentType.EmailAddress;
                if (field.placeholder is Text ph) { Undo.RecordObject(ph, "Email field"); ph.text = "Email"; }
                changed = true;
            }
            var panelT = Find<Transform>(canvas, "AccountPanel");
            if (panelT != null && Find<Transform>(canvas, "ForgotButton") == null)
            {
                BuildForgotButton(panelT);
                Undo.RegisterCreatedObjectUndo(panelT.Find("ForgotButton").gameObject, "Forgot password");
                changed = true;
            }
            if (changed) EditorSceneManager.MarkSceneDirty(gameObject.scene);
            return changed;
        }
#endif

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
