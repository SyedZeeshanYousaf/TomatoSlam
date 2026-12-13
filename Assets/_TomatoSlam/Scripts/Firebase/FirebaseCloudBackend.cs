using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;
using Firebase.Firestore;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Cloud save on Firebase: anonymous sign-in + Cloud Firestore.
    ///   players/{uid}      the player's whole save (private: only that player can read/write it)
    ///   leaderboard/{uid}  name, xp, rank, bestScore, wins, matches (everyone signed in can read it)
    /// This assembly is only compiled when the Firebase Firestore package (com.google.firebase.firestore) is installed.
    /// </summary>
    public class FirebaseCloudBackend : ICloudBackend
    {
        const string Players = "players";
        const string Board = "leaderboard";

        FirebaseAuth auth;
        FirebaseFirestore db;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => CloudSave.Backend = new FirebaseCloudBackend();

        public string UserId => auth != null && auth.CurrentUser != null ? auth.CurrentUser.UserId : null;

        public void Init(Action<bool> ready)
        {
            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(dep =>
            {
                if (dep.IsFaulted || dep.Result != DependencyStatus.Available)
                {
                    Debug.LogWarning("[CloudSave] Firebase is not available: " + (dep.IsFaulted ? dep.Exception?.Message : dep.Result.ToString()));
                    ready(false);
                    return;
                }

                Debug.Log("[CloudSave] Firebase ready (" + FirebaseApp.DefaultInstance.Options.ProjectId + ")");
                auth = FirebaseAuth.DefaultInstance;
                db = FirebaseFirestore.DefaultInstance;
                if (auth.CurrentUser != null) { ready(true); return; } // signed in on an earlier launch

                auth.SignInAnonymouslyAsync().ContinueWithOnMainThread(signIn =>
                {
                    if (signIn.IsFaulted || signIn.IsCanceled)
                    {
                        Debug.LogWarning("[CloudSave] Anonymous sign-in failed: " + signIn.Exception?.Message);
                        ready(false);
                        return;
                    }
                    ready(true);
                });
            });
        }

        public void Load(Action<Dictionary<string, object>> done)
        {
            db.Collection(Players).Document(UserId).GetSnapshotAsync().ContinueWithOnMainThread(t =>
            {
                if (t.IsFaulted || t.IsCanceled)
                {
                    Debug.LogWarning("[CloudSave] Load failed: " + t.Exception?.Message);
                    done(null);
                    return;
                }
                if (!t.Result.Exists) { done(null); return; }
                done(t.Result.ToDictionary());
            });
        }

        public void Save(Dictionary<string, object> player, Dictionary<string, object> leaderboard, Action<bool> done)
        {
            player["updatedAt"] = FieldValue.ServerTimestamp;
            leaderboard["updatedAt"] = FieldValue.ServerTimestamp;

            var batch = db.StartBatch(); // both documents are written together, or neither
            batch.Set(db.Collection(Players).Document(UserId), player);
            batch.Set(db.Collection(Board).Document(UserId), leaderboard);
            batch.CommitAsync().ContinueWithOnMainThread(t =>
            {
                if (t.IsFaulted || t.IsCanceled) Debug.LogWarning("[CloudSave] Save failed: " + t.Exception?.Message);
                done(!(t.IsFaulted || t.IsCanceled));
            });
        }

        // ------------------------------------------------------------------ email + password accounts

        // Accounts are made with a real email (so FORGOT PASSWORD can send a reset link).
        // Accounts from before that used a name, stored as name@players.tomatoslam.game: typing that name still logs in.
        const string EmailDomain = CloudSave.OldNameDomain;

        static string EmailOf(string emailOrName)
        {
            string id = emailOrName.Trim().ToLowerInvariant();
            return id.Contains("@") ? id : id + EmailDomain;
        }

        public string AccountName
        {
            get
            {
                var u = auth != null ? auth.CurrentUser : null;
                if (u == null || u.IsAnonymous) return null;
                string email = u.Email ?? "";
                if (email.EndsWith(EmailDomain)) return email.Substring(0, email.Length - EmailDomain.Length); // name + password account
                // Google account: first word of the Google name (max 12 letters/numbers), else the e-mail name
                string display = u.DisplayName;
                if (!string.IsNullOrEmpty(display))
                {
                    var sb = new System.Text.StringBuilder();
                    foreach (char ch in display.Split(' ')[0])
                        if (char.IsLetterOrDigit(ch) && sb.Length < 12) sb.Append(ch);
                    if (sb.Length > 0) return sb.ToString();
                }
                int at = email.IndexOf('@');
                return at > 0 ? email.Substring(0, at) : (email.Length > 0 ? email : "Google");
            }
        }

        public void SignUp(string email, string password, Action<bool, string> done)
        {
            var user = auth.CurrentUser;
            // If the email is already registered, Firebase refuses (EmailAlreadyInUse) and ErrorText says so.
            var task = user != null && user.IsAnonymous
                ? user.LinkWithCredentialAsync(EmailAuthProvider.GetCredential(EmailOf(email), password)) // guest -> account, same player id
                : auth.CreateUserWithEmailAndPasswordAsync(EmailOf(email), password);
            task.ContinueWithOnMainThread(t => done(!(t.IsFaulted || t.IsCanceled), ErrorText(t.Exception)));
        }

        public void LogIn(string emailOrName, string password, Action<bool, string> done)
        {
            auth.SignInWithEmailAndPasswordAsync(EmailOf(emailOrName), password)
                .ContinueWithOnMainThread(t => done(!(t.IsFaulted || t.IsCanceled), ErrorText(t.Exception)));
        }

        public void SendPasswordReset(string email, Action<bool, string> done)
        {
            auth.SendPasswordResetEmailAsync(EmailOf(email)).ContinueWithOnMainThread(t =>
            {
                if (!(t.IsFaulted || t.IsCanceled)) { done(true, null); return; }
                // with email enumeration protection off, Firebase says when nobody uses the email
                foreach (var inner in t.Exception.Flatten().InnerExceptions)
                    if (inner is FirebaseException fe && (AuthError)fe.ErrorCode == AuthError.UserNotFound)
                    { done(false, "No account uses that email. Check it, or SIGN UP."); return; }
                done(false, ErrorText(t.Exception));
            });
        }

        public void LogOut(Action<bool> done)
        {
            auth.SignOut();
            auth.SignInAnonymouslyAsync().ContinueWithOnMainThread(t =>
            {
                if (t.IsFaulted || t.IsCanceled) Debug.LogWarning("[CloudSave] Guest sign-in after log-out failed: " + t.Exception?.Message);
                done(!(t.IsFaulted || t.IsCanceled));
            });
        }

        public void SignInWithGoogle(string idToken, Action<bool, string, bool> done)
        {
            Credential credential = GoogleAuthProvider.GetCredential(idToken, null);
            var user = auth.CurrentUser;
            if (user != null && user.IsAnonymous)
            {
                // guest -> Google account, same player id and save
                user.LinkWithCredentialAsync(credential).ContinueWithOnMainThread(link =>
                {
                    if (!(link.IsFaulted || link.IsCanceled)) { done(true, null, false); return; }
                    if (!IsAlreadyInUse(link.Exception)) { done(false, ErrorText(link.Exception), false); return; }
                    // this Google account already has a Tomato Slam account: switch to it
                    SignInGoogleCredential(GoogleAuthProvider.GetCredential(idToken, null), done);
                });
                return;
            }
            SignInGoogleCredential(credential, done);
        }

        void SignInGoogleCredential(Credential credential, Action<bool, string, bool> done)
        {
            string before = UserId;
            auth.SignInWithCredentialAsync(credential).ContinueWithOnMainThread(t =>
            {
                if (t.IsFaulted || t.IsCanceled) { done(false, ErrorText(t.Exception), false); return; }
                done(true, null, UserId != before);
            });
        }

        static bool IsAlreadyInUse(AggregateException e)
        {
            if (e == null) return false;
            foreach (var inner in e.Flatten().InnerExceptions)
            {
                var fe = inner as FirebaseException;
                if (fe != null && ((AuthError)fe.ErrorCode == AuthError.CredentialAlreadyInUse ||
                                   (AuthError)fe.ErrorCode == AuthError.AccountExistsWithDifferentCredentials))
                    return true;
            }
            return false;
        }

        /// <summary>Turns a Firebase error into a short message for the player.</summary>
        static string ErrorText(AggregateException e)
        {
            if (e == null) return null;
            foreach (var inner in e.Flatten().InnerExceptions)
            {
                var fe = inner as FirebaseException;
                if (fe == null) continue;
                Debug.LogWarning("[CloudSave] Firebase auth error " + (AuthError)fe.ErrorCode + ": " + fe.Message);
                switch ((AuthError)fe.ErrorCode)
                {
                    case AuthError.EmailAlreadyInUse:
                    case AuthError.CredentialAlreadyInUse:
                        return "This email is already registered. LOG IN, or tap FORGOT PASSWORD.";
                    case AuthError.WeakPassword:
                        return "Password is too weak (at least 6 characters).";
                    case AuthError.WrongPassword:
                    case AuthError.UserNotFound:
                    case AuthError.InvalidCredential:
                        return "Wrong email or password.";
                    case AuthError.InvalidEmail:
                        return "That email address isn't valid.";
                    case AuthError.NetworkRequestFailed:
                        return "No internet connection.";
                    case AuthError.TooManyRequests:
                        return "Too many tries. Wait a minute and try again.";
                }
                // newer Firebase projects report every wrong login as INVALID_LOGIN_CREDENTIALS
                if (fe.Message != null && (fe.Message.Contains("INVALID_LOGIN_CREDENTIALS") || fe.Message.Contains("credential is incorrect")))
                    return "Wrong email or password.";
                return "Couldn't finish: " + fe.Message;
            }
            return "Couldn't finish: " + e.Flatten().InnerExceptions[0].Message;
        }

        public void LoadLeaderboard(int count, Action<List<Dictionary<string, object>>> done)
        {
            db.Collection(Board).OrderByDescending("xp").Limit(count).GetSnapshotAsync().ContinueWithOnMainThread(t =>
            {
                var list = new List<Dictionary<string, object>>();
                if (!(t.IsFaulted || t.IsCanceled))
                    foreach (var doc in t.Result.Documents)
                    {
                        var row = doc.ToDictionary();
                        row["uid"] = doc.Id;
                        list.Add(row);
                    }
                done(list);
            });
        }
    }
}
