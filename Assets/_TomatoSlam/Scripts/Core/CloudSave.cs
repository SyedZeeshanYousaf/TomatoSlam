using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TomatoSlam
{
    /// <summary>What a cloud provider must do. The Firebase version lives in the TomatoSlam.Firebase assembly.</summary>
    public interface ICloudBackend
    {
        /// <summary>Starts the SDK and signs in (anonymous). ready(true) when it can be used.</summary>
        void Init(Action<bool> ready);
        string UserId { get; }
        /// <summary>The player's saved document, or null when there is none (or on error).</summary>
        void Load(Action<Dictionary<string, object>> done);
        /// <summary>Writes the player's document and their public leaderboard entry together.</summary>
        void Save(Dictionary<string, object> player, Dictionary<string, object> leaderboard, Action<bool> done);
        /// <summary>Top leaderboard entries by XP (each has a "uid" key).</summary>
        void LoadLeaderboard(int count, Action<List<Dictionary<string, object>>> done);

        /// <summary>The account name when signed in with name + password; null while playing as a guest.</summary>
        string AccountName { get; }
        /// <summary>Creates a name + password account. A guest's progress is kept (the guest account is upgraded).</summary>
        void SignUp(string name, string password, Action<bool, string> done);
        /// <summary>Signs in to an existing name + password account (error text on failure).</summary>
        void LogIn(string name, string password, Action<bool, string> done);
        /// <summary>Signs out and continues as a new guest.</summary>
        void LogOut(Action<bool> done);
        /// <summary>
        /// Signs in with a Google ID token. A guest is upgraded (progress kept); if that Google account already has a
        /// Tomato Slam account, it signs in to it instead (switched = true, so its save must be loaded).
        /// </summary>
        void SignInWithGoogle(string idToken, Action<bool, string, bool> done);
    }

    /// <summary>One row of the global leaderboard.</summary>
    public class LeaderboardRow
    {
        public int Position;
        public string Name, Rank, UserId;
        public int Xp, BestScore, Wins, Matches;
        public bool IsMe;
    }

    /// <summary>
    /// Online backup of the whole save: settings, name, character colours, cash, tomato stock, career stats and rank.
    /// The game still saves on the device first (PlayerPrefs); this copies it to the cloud a moment after anything
    /// changes, when the app goes to the background, and restores it on a fresh install (reinstall / cleared data).
    /// It is a small invisible service (no scene objects). Without the Firebase SDK it simply stays offline.
    /// </summary>
    public class CloudSave : MonoBehaviour
    {
        /// <summary>Set by the Firebase assembly when the Firebase SDK is installed.</summary>
        public static ICloudBackend Backend;

        public static bool Ready { get; private set; }
        public static string Status { get; private set; } = "Offline";

        /// <summary>Turn off to silence the [CloudSave] messages in the Console.</summary>
        public static bool Verbose = true;

        static void SetStatus(string status, string detail = null)
        {
            Status = status;
            if (Verbose) Debug.Log("[CloudSave] " + status + (string.IsNullOrEmpty(detail) ? "" : "  -  " + detail));
        }
        public static event Action Restored;
        /// <summary>Raised after sign-in, sign-up, log-in and log-out.</summary>
        public static event Action AccountChanged;

        /// <summary>Signed-in account name, or null while playing as a guest (or offline).</summary>
        public static string AccountName => Backend != null && Ready ? Backend.AccountName : null;
        public static bool IsGuest => AccountName == null;

        const string SaveTimeKey = "TomatoSlam.SaveTime";   // set once this device has its own save
        const float CheckEvery = 2f;                           // seconds between "did anything change?" checks
        const float PushDelay = 1.5f;                          // wait for a burst of changes to finish

        static CloudSave instance;
        bool loaded;
        string lastFingerprint;
        float nextCheck, pushAt = -1f;
        bool pushing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (instance != null) return;
            var go = new GameObject("CloudSave") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CloudSave>();
        }

        void Start()
        {
            if (Backend == null)
            {
                SetStatus("Offline (Firebase SDK not installed)", "the cloud backup is off; the game still saves on this device");
                return;
            }
            SetStatus("Signing in...", "starting Firebase and signing in anonymously");
            bool freshInstall = !PlayerPrefs.HasKey(SaveTimeKey);
            Backend.Init(ok =>
            {
                Ready = ok;
                if (!ok) { SetStatus("Offline (sign-in failed)", "see the warning above; the game still saves on this device"); return; }
                SetStatus("Signed in", "player id " + Backend.UserId + (freshInstall ? "  (fresh install: will restore a cloud save if there is one)" : ""));
                SetStatus("Loading save...", "reading players/" + Backend.UserId);
                AccountChanged?.Invoke();
                Backend.Load(doc => OnLoaded(doc, freshInstall));
            });
        }

        void OnLoaded(Dictionary<string, object> doc, bool freshInstall)
        {
            loaded = true;
            if (doc != null && freshInstall)
            {
                Apply(doc);
                SetStatus("Save restored", "cloud save copied to this device: name, look, settings, cash, tomatoes, stats (" + CareerStats.Current.matches + " matches, " + CareerStats.Current.xp + " XP, " + CareerStats.Rank + ")");
                lastFingerprint = Fingerprint();
                MarkLocalSave();
                Restored?.Invoke();
                // reload menu / shop so they show the restored name, colours and cash (never in the middle of a match)
                ReloadMenuOrShop();
                return;
            }
            SetStatus(doc == null ? "No cloud save yet" : "Cloud save found (this device's save is kept)",
                doc == null ? "the first upload happens in a moment" : "this device already has its own save, so it will upload over the cloud copy");
            lastFingerprint = null; // push this device's save now
        }

        void Update()
        {
            if (!Ready || !loaded || Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + CheckEvery;

            string fp = Fingerprint();
            if (fp != lastFingerprint)
            {
                if (Verbose && lastFingerprint != null) Debug.Log("[CloudSave] Change detected  -  upload in " + PushDelay + " s");
                lastFingerprint = fp;
                MarkLocalSave();
                pushAt = Time.unscaledTime + PushDelay;
            }
            if (pushAt > 0f && Time.unscaledTime >= pushAt && !pushing) Push();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && Ready && loaded)
            {
                if (Verbose) Debug.Log("[CloudSave] App paused  -  uploading now");
                Push();
            }
        }

        void OnApplicationQuit()
        {
            if (Ready && loaded) Push();
        }

        /// <summary>Upload now (also done automatically).</summary>
        public static void SaveNow()
        {
            if (instance != null && Ready && instance.loaded) instance.Push();
        }

        void Push()
        {
            pushAt = -1f;
            pushing = true;
            var c = CareerStats.Current;
            SetStatus("Saving...", "players/" + Backend.UserId + " and leaderboard/" + Backend.UserId +
                "  (name '" + PlayerProfile.SavedName + "', cash " + CashSystem.Wallet + ", tomatoes " + ShopSystem.Stock +
                ", " + c.matches + " matches, " + c.xp + " XP, " + CareerStats.Rank + ")");
            float started = Time.realtimeSinceStartup;
            Backend.Save(BuildPlayer(), BuildLeaderboard(), ok =>
            {
                pushing = false;
                int ms = Mathf.RoundToInt((Time.realtimeSinceStartup - started) * 1000f);
                if (ok) SetStatus("Synced", "saved in " + ms + " ms");
                else SetStatus("Offline (will retry)", "save failed after " + ms + " ms, trying again in 10 s");
                if (!ok) pushAt = Time.unscaledTime + 10f;
            });
        }

        static void MarkLocalSave()
        {
            PlayerPrefs.SetString(SaveTimeKey, DateTime.UtcNow.ToString("o"));
            PlayerPrefs.Save();
        }

        // ------------------------------------------------------------------ account (name + password)

        public const int MinNameLength = 3, MaxNameLength = 12, MinPasswordLength = 6;

        /// <summary>Checks a name and password before sending them. Returns an error message, or null when fine.</summary>
        public static string Validate(string name, string password)
        {
            name = name == null ? "" : name.Trim();
            if (name.Length < MinNameLength || name.Length > MaxNameLength)
                return $"Name must be {MinNameLength} to {MaxNameLength} characters.";
            foreach (char ch in name)
                if (!(char.IsLetterOrDigit(ch) && ch < 128) && ch != '_')
                    return "Name can use letters, numbers and _ only.";
            if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
                return $"Password must be at least {MinPasswordLength} characters.";
            return null;
        }

        /// <summary>Creates an account. Your current progress moves into it. done(ok, error).</summary>
        public static void SignUp(string name, string password, Action<bool, string> done)
        {
            string err = Validate(name, password);
            if (err != null) { done(false, err); return; }
            if (Backend == null || !Ready) { done(false, "Offline: can't create an account right now."); return; }
            name = name.Trim();
            SetStatus("Signing up...", "creating account '" + name + "'");
            Backend.SignUp(name, password, (ok, error) =>
            {
                if (ok)
                {
                    PlayerProfile.Name = name;          // the account name is also the player name
                    SetStatus("Signed up", "account '" + name + "', player id " + Backend.UserId + " (progress kept)");
                    SaveNow();
                    AccountChanged?.Invoke();
                }
                else SetStatus("Sign-up failed", error);
                done(ok, error);
            });
        }

        /// <summary>Signs in to an account and loads its save (replacing this device's save). done(ok, error).</summary>
        public static void LogIn(string name, string password, Action<bool, string> done)
        {
            string err = Validate(name, password);
            if (err != null) { done(false, err); return; }
            if (Backend == null || !Ready) { done(false, "Offline: can't log in right now."); return; }
            name = name.Trim();
            SetStatus("Logging in...", "account '" + name + "'");
            Backend.LogIn(name, password, (ok, error) =>
            {
                if (!ok) { SetStatus("Log-in failed", error); done(false, error); return; }
                SetStatus("Logged in", "account '" + name + "', player id " + Backend.UserId + "; loading its save");
                AccountChanged?.Invoke();
                LoadAccountSave(done);
            });
        }

        /// <summary>After switching to another account: loads its save onto this device (or uploads ours if it has none).</summary>
        static void LoadAccountSave(Action<bool, string> done)
        {
            Backend.Load(doc =>
            {
                if (doc != null)
                {
                    Apply(doc);
                    MarkLocalSave();
                    if (instance != null) instance.lastFingerprint = Fingerprint();
                    SetStatus("Save restored", "account save loaded (" + CareerStats.Current.matches + " matches, " +
                                               CareerStats.Current.xp + " XP, " + CareerStats.Rank + ")");
                    Restored?.Invoke();
                    done(true, null);
                    ReloadMenuOrShop();
                }
                else
                {
                    SetStatus("Account has no save yet", "uploading this device's save to it");
                    SaveNow();
                    done(true, null);
                }
            });
        }

        // ------------------------------------------------------------------ Google sign-in (Android)

        /// <summary>
        /// The "Web client ID" from Firebase Console > Authentication > Sign-in method > Google > Web SDK configuration.
        /// Set by AccountPanel from its Inspector field.
        /// </summary>
        public static string GoogleWebClientId = "";

        static Action<bool, string> googleDone;

        /// <summary>Shows Google's account picker (Android phones only), then signs in to Firebase. done(ok, error).</summary>
        public static void SignInWithGoogle(Action<bool, string> done)
        {
            if (Backend == null || !Ready) { done(false, "Offline: can't sign in right now."); return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (string.IsNullOrEmpty(GoogleWebClientId)) { done(false, "Google sign-in is not set up (Web client ID missing)."); return; }
            if (instance == null) { done(false, "Not ready yet, try again."); return; }
            googleDone = done;
            SetStatus("Google sign-in...", "showing the Google account picker");
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var bridge = new AndroidJavaClass("com.gamebuzzz.tomatoslam.GoogleSignInBridge"))
                    bridge.CallStatic("signIn", activity, GoogleWebClientId, instance.gameObject.name);
            }
            catch (Exception e)
            {
                googleDone = null;
                SetStatus("Google sign-in failed", e.Message);
                done(false, "Google sign-in is not available on this phone.");
            }
#else
            done(false, "Google sign-in works on Android phones only.");
#endif
        }

        // called by GoogleSignInBridge.java through UnitySendMessage (this object is named "CloudSave")
        void OnGoogleIdToken(string idToken)
        {
            var done = googleDone;
            googleDone = null;
            if (done == null) return;
            SetStatus("Google account chosen", "signing in to Firebase");
            Backend.SignInWithGoogle(idToken, (ok, error, switched) =>
            {
                if (!ok) { SetStatus("Google sign-in failed", error); done(false, error); return; }
                if (string.IsNullOrEmpty(PlayerProfile.SavedName) && !string.IsNullOrEmpty(AccountName))
                    PlayerProfile.Name = AccountName; // use the Google name if the player never typed one
                AccountChanged?.Invoke();
                if (switched)
                {
                    SetStatus("Signed in with Google", "existing account " + Backend.UserId + "; loading its save");
                    LoadAccountSave(done);
                }
                else
                {
                    SetStatus("Signed in with Google", "player id " + Backend.UserId + " (progress kept)");
                    SaveNow();
                    done(true, null);
                }
            });
        }

        void OnGoogleError(string message)
        {
            var done = googleDone;
            googleDone = null;
            if (done == null) return;
            bool cancelled = message == "cancelled";
            SetStatus(cancelled ? "Google sign-in cancelled" : "Google sign-in failed", cancelled ? null : message);
            done(false, cancelled ? "Google sign-in cancelled." : "Google sign-in failed: " + message);
        }

        /// <summary>Signs out and continues as a new guest (this device keeps its save).</summary>
        public static void LogOut(Action<bool> done)
        {
            if (Backend == null || !Ready) { done(false); return; }
            SetStatus("Logging out...", "account '" + AccountName + "'");
            Backend.LogOut(ok =>
            {
                if (instance != null) instance.lastFingerprint = Fingerprint(); // don't copy the old account's save to the new guest right away
                SetStatus(ok ? "Logged out" : "Log-out failed", ok ? "playing as guest " + Backend.UserId : null);
                AccountChanged?.Invoke();
                done(ok);
            });
        }

        static void ReloadMenuOrShop()
        {
            var scene = SceneManager.GetActiveScene().name;
            if (scene == "GameLobby" || scene == "CharacterCustomization" || scene == "MainMenu" || scene == "Shop") SceneManager.LoadScene(scene);
        }

        // ------------------------------------------------------------------ leaderboard

        /// <summary>Top players by XP. Calls back with an empty list when offline.</summary>
        public static void LoadLeaderboard(int count, Action<List<LeaderboardRow>> done)
        {
            var rows = new List<LeaderboardRow>();
            if (Backend == null || !Ready) { done(rows); return; }
            string me = Backend.UserId;
            if (Verbose) Debug.Log("[CloudSave] Loading leaderboard (top " + count + " by XP)");
            Backend.LoadLeaderboard(count, list =>
            {
                if (Verbose) Debug.Log("[CloudSave] Leaderboard loaded: " + list.Count + " players");
                for (int i = 0; i < list.Count; i++)
                {
                    var d = list[i];
                    string uid = Str(d, "uid");
                    rows.Add(new LeaderboardRow
                    {
                        Position = i + 1, UserId = uid, IsMe = uid == me,
                        Name = Str(d, "name"), Rank = Str(d, "rank"),
                        Xp = Int(d, "xp"), BestScore = Int(d, "bestScore"), Wins = Int(d, "wins"), Matches = Int(d, "matches")
                    });
                }
                done(rows);
            });
        }

        // ------------------------------------------------------------------ snapshot <-> device save

        static string Fingerprint()
        {
            var c = CareerStats.Current;
            return string.Join("|", PlayerProfile.SavedName, PlayerProfile.Look, (int)GameSettings.Difficulty,
                (int)GameSettings.TouchControls, EnemyHighlight.Enabled, CashSystem.Wallet, ShopSystem.Stock,
                c.matches, c.xp, c.hits, c.outs, c.bestScore);
        }

        static Dictionary<string, object> BuildPlayer()
        {
            var c = CareerStats.Current;
            var look = new Dictionary<string, object>();
            for (int i = 0; i < PlayerProfile.PartCount; i++)
                look[((PlayerProfile.Part)i).ToString()] = PlayerProfile.Get((PlayerProfile.Part)i);

            return new Dictionary<string, object>
            {
                { "version", 1 },
                { "name", PlayerProfile.SavedName },
                { "look", look },
                { "settings", new Dictionary<string, object>
                    {
                        { "difficulty", (int)GameSettings.Difficulty },
                        { "touchControls", (int)GameSettings.TouchControls },
                        { "enemyHighlight", EnemyHighlight.Enabled }
                    }
                },
                { "cash", CashSystem.Wallet },
                { "tomatoStock", ShopSystem.Stock },
                { "stats", new Dictionary<string, object>
                    {
                        { "matches", c.matches }, { "wins", c.wins }, { "losses", c.losses }, { "roundsWon", c.roundsWon },
                        { "thrown", c.thrown }, { "hits", c.hits }, { "misses", c.misses }, { "outs", c.outs },
                        { "bestScore", c.bestScore }, { "xp", c.xp }
                    }
                },
                { "xp", c.xp },
                { "rank", CareerStats.Rank }
            };
        }

        static Dictionary<string, object> BuildLeaderboard()
        {
            var c = CareerStats.Current;
            return new Dictionary<string, object>
            {
                { "name", PlayerProfile.Name },
                { "xp", c.xp },
                { "rank", CareerStats.Rank },
                { "bestScore", c.bestScore },
                { "wins", c.wins },
                { "matches", c.matches }
            };
        }

        /// <summary>Writes a cloud save back into the device save.</summary>
        static void Apply(Dictionary<string, object> d)
        {
            string name = Str(d, "name");
            if (!string.IsNullOrEmpty(name)) PlayerProfile.Name = name;

            if (d.TryGetValue("look", out var lookObj) && lookObj is Dictionary<string, object> look)
                for (int i = 0; i < PlayerProfile.PartCount; i++)
                {
                    var part = (PlayerProfile.Part)i;
                    if (look.ContainsKey(part.ToString())) PlayerProfile.Set(part, Int(look, part.ToString()));
                }

            if (d.TryGetValue("settings", out var setObj) && setObj is Dictionary<string, object> s)
            {
                if (s.ContainsKey("difficulty")) GameSettings.Difficulty = (Difficulty)Int(s, "difficulty");
                if (s.ContainsKey("touchControls")) GameSettings.TouchControls = (TouchControlsMode)Int(s, "touchControls");
                if (s.TryGetValue("enemyHighlight", out var eh) && eh is bool b) EnemyHighlight.Enabled = b;
            }

            // cash and stock have no public setters (on purpose), so they are written straight to the device save
            PlayerPrefs.SetInt("TomatoSlam.Cash", Mathf.Max(0, Int(d, "cash")));
            PlayerPrefs.SetInt("TomatoSlam.TomatoStock", Mathf.Max(0, Int(d, "tomatoStock")));

            if (d.TryGetValue("stats", out var stObj) && stObj is Dictionary<string, object> st)
                CareerStats.Replace(new CareerStats.Data
                {
                    matches = Int(st, "matches"), wins = Int(st, "wins"), losses = Int(st, "losses"), roundsWon = Int(st, "roundsWon"),
                    thrown = Int(st, "thrown"), hits = Int(st, "hits"), misses = Int(st, "misses"), outs = Int(st, "outs"),
                    bestScore = Int(st, "bestScore"), xp = Int(st, "xp")
                });

            PlayerPrefs.Save();
        }

        // Firestore returns whole numbers as long and decimals as double
        static int Int(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.TryGetValue(key, out var v) || v == null) return 0;
            if (v is int) return (int)v;
            if (v is long) return (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, (long)v));
            if (v is double) return (int)Math.Round((double)v);
            if (v is float) return Mathf.RoundToInt((float)v);
            int parsed;
            return int.TryParse(v.ToString(), out parsed) ? parsed : 0;
        }

        static string Str(Dictionary<string, object> d, string key) =>
            d != null && d.TryGetValue(key, out var v) && v != null ? v.ToString() : "";
    }
}
