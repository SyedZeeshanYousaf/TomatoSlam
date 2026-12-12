# Tomato Slam (BackUpTomatoSmash, home laptop) - Communication Log

## 2026-12-12

- **Pull latest code** - Local branch zeeshan now matches origin/zeeshan (d479314). Old local edits (materials, editor version) are in `git stash`.
- **Tomato counter** - HUD.cs now shows remaining tomatoes as `87/100` (white, yellow at 25 or fewer, red at 0).
- **Strategy question** - Flying tomatoes were Instantiate/Destroy per throw (not pooled). Ground juice pools were already pooled (GroundPaint, max 150).
- **Flying tomato pooling** - Tomato.cs: `Tomato.Spawn(prefab, pos, rot)` reuses switched-off tomatoes; `Tomato.Prewarm` makes 40 at start (TomatoThrower.Awake); up to 120 spares kept. Lifetime timeout now handled in Update (counts as a miss), thrower collision-ignore pairs are undone when a tomato returns to the pool. NetMatch.RPC_Tomato also uses Spawn. Not yet compiled or tested in Unity. Not committed.

## Cash system (prize money)
- **Request:** pay cash by leaderboard position: winning team's 1st gets $100, other winners $25 each; opponents $10 as a team and $2 per member; show on the UI.
- **Done:** new `Scripts/Core/CashSystem.cs` (self-creating, no scene setup). At match over it ranks players by leaderboard score, pays the local player's share into a wallet saved in PlayerPrefs (`TomatoSlam.Cash`), and shows a "PRIZE MONEY" panel on the right of the results screen. A "CASH $x" badge sits at the top-left in the menu and in matches.
- **Assumptions:** the best-scoring player on the winning team is the "1st" ($100). The losing team's $10 bonus counts in the team total only, and each losing player's wallet gets $2. Amounts are constants at the top of `CashSystem.cs`.
- **Not tested in Unity yet. Not committed.**

- **Cash badge fix:** moved the CASH badge below the team panels (it covered Team Blue). Pushed with the latest code.

- **Removed the "Tomato Slam" Unity menu** by commenting out every MenuItem attribute in the Editor scripts (the code stays; only the menu is gone). Local only, not pushed.

## Tomato shop (Uncle Fumy)
- **Request:** separate Unity scene where Uncle Fumy sells tomatoes (1 kg = 10 tomatoes = $1). Player types kg, cash is checked, then tomatoes are given. Use Cinemachine + Timeline, uncle character, dialog text and an input field.
- **Answers:** 1 kg = 10 tomatoes = $1; Shop button in the main menu; uncle built from the blocky dummy; add the Cinemachine package.
- **Done (not tested in Unity, not committed):**
  - `Scripts/Shop/ShopSystem.cs` (prices, stock in PlayerPrefs `TomatoSlam.TomatoStock`), `BlockyDummy.cs`, `ShopScene.cs` (builds the stall, Uncle Fumy, player, dialog with typewriter text, "HOW MANY KG?" popup with number input).
  - `Scripts/Shop/Cinemachine/` (own asmdef, only compiled when Cinemachine is installed): 3 Cinemachine cameras on a Timeline track, blended. Without Cinemachine the scene falls back to a code camera move.
  - `Scenes/Shop.unity` (one object with ShopScene), added to Build Settings. `Packages/manifest.json`: `com.unity.cinemachine 3.1.3`.
  - `CashSystem.TrySpend/Add`; `TomatoThrower`: bought stock is added to the local player's tomatoes at the first round of the next match; `MainMenu`: TOMATO SHOP button (top right under Touch Controls).
  - Testing aid: F1 in the shop (Editor/Development build) gives $10.

- **Shop now uses the Arena environment:** the Shop scene links the same merged street mesh (`Art/Meshes/Arena_Environment.asset`) and palette material (`Environment_Palette.mat`) that Arena uses, plus the Arena sun, ambient light, fog and sky colour. The stall, Uncle Fumy, the player and the 3 camera shots sit at an anchor `(0,0,7)` on the main street just north of the fountain (all positions are relative to it, so it can be moved in one place: `Anchor` in `ShopScene.cs`). If the mesh or material link is missing, the old small sand street is used as a fallback. Not tested in Unity, not committed.

- **Shop scene editable without Play mode:** `ShopScene` now has a right-click command "Build Shop Scene (Edit Mode)". It builds the real objects into Shop.unity (Arena Street, Shop World with stall, Uncle Fumy and Player, Sun, Main Camera, and "Shop Shots" with 3 camera-angle markers) and saves the colours as materials in `Art/Materials/Shop/`. When those objects exist, Play uses them as you left them (positions, rotations, camera angles). Scene view draws the 3 camera frustums. Not run in Unity yet, not committed.
- **Shop scene built in edit mode (done by Claude in Unity):** ran "Build Shop Scene (Edit Mode)" and saved `Shop.unity`. It now holds real objects: Arena Street, Shop World (stall, Uncle Fumy, Player), Sun, Main Camera, Shop Shots (3 camera markers). Fixed the awning/character positions to use local coordinates. Materials saved in `Art/Materials/Shop/`. Not committed.

## Shop cinematic v2 (Uncle Fumy)
- **Request:** shot 1 wide (only Uncle + cart), shot 2 boy walks to the shop with the camera in front of him, dialog as face close-ups switching between the two, over-the-shoulder while typing kilos, last shot from behind as the boy walks away with a bag of tomatoes, then the game scene.
- **Defaults chosen (user said "implement it"):** boy walks ~7 m from down the street, tracking camera backs up in front of him; boy gets two lines (greeting, thanks); after buying load **Arena**; after LEAVE he walks off empty-handed to **MainMenu**.
- **Code:** `ShopSystem.cs` now has `ShopShot`, `IShopCamera`, `ShopCameraFactory`, `CodeShopCamera` (fallback). `CinemachineShopIntro.cs` = one CinemachineCamera per shot, priority switch with brain Cut / EaseInOut 0.45 s. `ShopScene.cs`: director coroutines (Intro, Greeting, AfterPurchase, Exit), walk animation (legs/arms swing), shopping bag, fade, skip (click/Space/tap), dialog guard, Uncle turns to face the boy. Removed the Timeline intro.
- **Scene tools (right-click Shop component):** Set Wide Shot From Main Camera, Remove Fountain From Street (saves `Art/Meshes/Shop_Environment.asset`, Arena untouched), Add Missing Shot Markers (BoyStart, BoyExit).
- **Tested in Unity 6.2:** compiled, wide shot, walk-in, boy greeting, Uncle welcome, OTS + kilo box, purchase ($10 to $9) and Arena loaded with 130/130 tomatoes. After that: wider face shots, Uncle face lower in frame, kilo box moved right, buttons hidden while the box is open (not re-tested). Not committed.
- **Shop UI editable by hand:** new right-click command "Build Shop UI (Edit Mode)" puts the whole shop UI ("Shop Canvas": stock panel, skip hint, dialog panel + buttons, kilo popup, fade) into Shop.unity; its generated sprites are saved to `Art/Textures/ShopUI/`. At Play the game finds the UI objects by name and hooks up the buttons, so the user's layout is used. Also fixed the buttons overlapping the dialog text. Built and saved by Claude in Unity. Not committed.
- **No runtime generation + play Shop directly:** user (game developer) wants everything editable in the scene. Added "Build Shop Cameras + Bag (Edit Mode)": creates "Shop Cameras" (CM Wide, CM WalkIn, CM BoyFace, CM UncleFace, CM OverShoulder, CM Exit; WalkIn/Exit = CinemachineFollow + RotationComposer on the boy) with a CinemachineBrain on Main Camera, and a hidden "Shopping Bag" under Player/ArmR. At Play the code only switches camera priority (cut / EaseInOut 0.45 s); hand-placed cameras are not moved (only CM Wide gets the small drift). Boy turns around before the exit camera. Runtime builders remain only as a fallback. `PlayFromSplash.cs`: Shop.unity plays directly (StandaloneScenes list); other scenes still start from Loading. Compiled in Unity 6.2 (fixed `TargetTracking.BindingMode` namespace). The camera/bag build step still needs to be run in Unity (Claude's clicks did not register in the user's layout). Not committed.
- **Purchase reaction:** after buying, the boy cheers (arms up, small hops) through Uncle's line and his thanks; Uncle stays idle (was: Uncle happy). Not tested in Unity yet.
- **Purchase reaction:** both cheer now: Uncle happy (arms up, hop, 2.6 s) and the boy cheering until his thank-you line ends. Not tested in Unity yet.
- **Purchase reaction shot:** after BUY the camera first shows the boy's close-up cheering (1.6 s), then Uncle's close-up cheering on his 'Perfetto!' line, then the boy's thank-you (still cheering). Not tested in Unity yet.
- **Undone:** removed the extra 1.6 s boy cheering close-up; back to both cheering from the moment of purchase (Uncle on his line, boy through his thanks).
- **Purchase reaction:** only Uncle cheers now (boy stays calm). boyHappy code kept but unused.
- **Purchase reaction:** Uncle cheers on his 'Perfetto!' line and the boy cheers during that same line (visible in the reaction cut to his face); the boy is calm again for his thank-you. Not tested in Unity yet.
- **Game character in the shop:** new right-click command 'Use Game Character As Player (Edit Mode)' replaces Shop World/Player with a Fighter prefab instance (same pose), gameplay scripts/CharacterController/trajectory line off as prefab overrides, LandingMarker hidden, tomato bag at its hand (ThrowPoint), CM WalkIn/CM Exit retargeted. At Play: player's look applied (TeamMember.SetLook(PlayerProfile.Look)), walk/cheer animate the bones (arms X: 0 down, -165 up; legs X swing). BlockyDummy.Bind now finds parts at any depth and detects the rig. Not run in Unity yet (user is using Unity).
- **Set up in Unity by Claude:** ran 'Use Game Character As Player' (Player = Fighter prefab instance, gameplay off) then 'Build Shop Cameras + Bag' (Shop Cameras with 6 CM cameras, brain on Main Camera, bag under the fighter's ArmR). Scene saved. Not play-tested.
- **Cheer sync:** the boy now starts cheering exactly when the camera cuts to his face during Uncle's 'Perfetto!' line (not at the purchase). Not tested in Unity yet.
- **Shop player colours:** confirmed in code that the shop applies the menu look at Play (TeamMember.SetLook(PlayerProfile.Look), same as MatchManager for the human) and Team Blue shirt/headband (team default, applied in Awake). Edit mode shows the prefab defaults. Offered an edit-mode preview.

## Firebase cloud save (settings, look, stats, ranks)
- **Request:** save all game settings, stats, character colours and ranks so they come back when the player reopens the game.
- **Answers:** anonymous sign-in now (Google link later); ranks = personal tiers from XP + global leaderboard; stats = wins/losses/matches, hits/outs/accuracy, best score, cash + tomato stock; Cloud Firestore.
- **Database note given:** Firestore fits (per-player doc + leaderboard query), free tier 50k reads / 20k writes / 1 GiB per day, typical read 50-200 ms; alternatives Realtime DB and self-hosted PostgreSQL+API.
- **Done (compiles in Unity 6.2 without the SDK; not tested with Firebase):**
  - `Core/CareerStats.cs`: matches, wins, losses, roundsWon, thrown, hits, misses, outs, bestScore, xp; XP win 100 / loss 30 / +20 per round / +5 per hit / +25 per out; tiers Bronze 0, Silver 500, Gold 1500, Platinum 3500, Diamond 7000, Tomato Legend 12000; saved as JSON in PlayerPrefs `TomatoSlam.Career`.
  - `CashSystem`: records the match into CareerStats at the payout moment and asks CloudSave to upload.
  - `Core/CloudSave.cs`: invisible service; checks every 2 s for changes and uploads (also on app pause/quit); on a fresh install restores the cloud save then reloads MainMenu/Shop; `CloudSave.LoadLeaderboard(n, cb)` for a leaderboard UI.
  - `Firebase/FirebaseCloudBackend.cs` + `TomatoSlam.Firebase.asmdef` (compiles only when com.google.firebase.firestore is installed): anonymous auth, `players/{uid}` + `leaderboard/{uid}` written in one batch, top-N by xp.
  - `.gitignore`: google-services.json / GoogleService-Info.plist / desktop json kept out of the public repo.
- **Next:** user installs Firebase 14.2.0 tarballs (EDM, app, auth, firestore), adds google-services.json, sets a real Android package name; then a leaderboard + rank UI as scene objects.
- **Firebase set up (console by Claude in the user's Chrome):** project "Tomato Slam" (id `tomato-slam`, Spark), Gemini + Analytics off, Anonymous sign-in on (auto clean-up off), Firestore Standard in asia-south1 (Mumbai), rules published (players private, leaderboard public read with xp/name checks), Android app `com.gamebuzzz.tomatoslam` registered. Unity company name set to GameBuzzz (package name must be set on the home PC: this laptop has no Android module).
- **SDK installed:** google-services.json copied to Assets/ (git-ignored). Firebase 14.2.0 tarballs (EDM 1.2.190, app, auth, firestore) copied to `FirebaseSDK/` (git-ignored, ~81 MB) and referenced in Packages/manifest.json as `file:../FirebaseSDK/...`. Declined Firebase usage-data sharing. `TomatoSlam.Firebase.dll` compiled (Library/ScriptAssemblies). Not yet play-tested against Firestore.
- **CloudSave Console logs:** every step now logs '[CloudSave] ...' (Firebase ready + project id, signing in, signed in + player id, loading, no cloud save / restored / found, change detected, saving with values, synced in N ms / failed + retry, app paused, leaderboard loads, match recorded with XP and rank-up). CloudSave.Verbose = false silences them. Not compiled yet (Unity was in Play mode).
- **Name + password sign-up:** `UI/AccountPanel.cs` (Sign up / Log in / Log out panel + a top-right menu button), placed on a new "Account" object in MainMenu.unity; right-click "Build Account Panel (Edit Mode)" bakes it as editable objects under "Account Canvas" (sprites to Art/Textures/AccountUI). `CloudSave.SignUp/LogIn/LogOut/Validate`, `AccountName`, `AccountChanged`; Firebase backend: name -> private email `<name>@players.tomatoslam.game`, guest upgraded with LinkWithCredential (progress kept), log-in loads that account's save, log-out continues as a new guest; errors mapped to short messages. Rules: name 3-12 letters/numbers/_, password 6+. Needs Email/Password enabled in Firebase. No password reset by email (no real inbox).
- **Email/Password enabled** in Firebase Authentication (Anonymous still on). Unity was closed when Claude came back (laptop had locked), so the account panel is not compiled/baked yet; user to reopen the project, open MainMenu, right-click Account > Build Account Panel (Edit Mode), save.
- **Google login (OR option):** Android Credential Manager bridge `Plugins/Android/GoogleSignInBridge.java` (sends the Google ID token to the hidden CloudSave object via UnitySendMessage), `Scripts/Editor/GoogleSignInDependencies.xml` (androidx.credentials 1.3.0, credentials-play-services-auth 1.3.0, googleid 1.1.1 via EDM). CloudSave.SignInWithGoogle -> Firebase GoogleAuthProvider: guest is linked (progress kept), an existing Google account is signed in and its save loaded. AccountPanel: OR line + SIGN IN WITH GOOGLE button + Inspector field for the Web client ID. Android only (Editor shows a message). Still needed: enable Google provider in Firebase, Web client ID into the Account object, SHA-1 of the build keystore in the Firebase Android app, re-download google-services.json. Firebase console was not loading at the time.
- **Google provider saved** in Firebase (support email set by the user). Web client ID 578423982837-g53op69a01998ebsoi21uuudh0rekuhe.apps.googleusercontent.com set as the default of AccountPanel.googleWebClientId (public id, safe in repo). Remaining: SHA-1 of the build keystore on the home PC, then re-download google-services.json; Force Resolve; test on a phone.

## 2026-12-12 — Google sign-in setup finished on the laptop
- **User:** "perform these task you have access my laptop"
- **Done:**
  - Firebase → Project settings → Android app `com.gamebuzzz.tomatoslam`: added the laptop debug keystore SHA-1 `06:9C:F2:55:…:D0:36` and SHA-256 `53:C9:DC:8A:…:EA:24`.
  - Downloaded the new google-services.json (it now has the Android OAuth client bound to that SHA-1 and the Web client) and replaced `Assets/google-services.json` (still git-ignored). Firebase regenerated `Plugins/Android/FirebaseApp.androidlib`.
  - Ran External Dependency Manager → Android Resolver → Force Resolve. `mainTemplate.gradle` now lists androidx.credentials 1.3.0, credentials-play-services-auth 1.3.0, googleid 1.1.1 and the Firebase 14.2.0 libraries.
  - Baked the account panel into `MainMenu.unity` (Account Canvas: AccountButton, AccountPanel, Name/Password fields, Sign up / Log in / Log out, OR line, Google button, Close) and saved the scene. Sprites are in `Art/Textures/AccountUI`.
  - The one-shot bake helper script was moved to `/_to_delete/` (git-ignored); you can delete that folder.
- **Still to do:** build to an Android phone and test Google sign-in. Each other PC that builds needs its own debug SHA-1 added. The Play Store signing key SHA-1 is needed before release.

## 2026-12-12 — Main menu split into GameLobby + CharacterCustomization, new menu art, loading tips
- **User:** split the main menu into a Game Lobby and Character Customization (mockups attached), improve the splash too. Answers: generate the sprites, Arena street in 3D behind, splash = loading bar + tips, account button in the lobby (top right).
- **New scenes** (built once in edit mode, all normal editable objects):
  - `Scenes/GameLobby.unity`:
    - Arena plaza in 3D with a drifting camera and your fighter standing in the plaza.
    - TOMATO SLAM sign and a wooden board with PLAY OFFLINE 4v4, HOST, ROOM CODE + JOIN, DIFFICULTY < >, QUIT and status text.
    - Cash badge (top right), the Account panel, and a player card (name, rank, XP, CUSTOMIZE).
  - `Scenes/CharacterCustomization.unity`:
    - Your fighter in the street; drag to turn it.
    - BACK, cash, TOUCH CONTROLS, TOMATO SHOP.
    - YOUR PLAYER board: name field, skin/hair/trousers/shoes with < > and colour chips, RANDOM LOOK.
  - Build Settings: Loading → GameLobby → CharacterCustomization → Arena → Shop. `MainMenu.unity` is no longer in the build; the file is kept.
- **Menu art:** 22 PNGs in `Art/Textures/MenuUI`: wood board, plank, glossy button, wood pill/square, field, shadow, swatch, and 14 icons. They are drawn in code once and then the PNG is used, so you can repaint them.
- **New scripts** in `Scripts/UI/Menus`:
  - MenuArt, MenuKit (builders, cash badge, UIIntro slide-in)
  - MenuStage (MenuFighter, MenuCameraDrift, SceneFader)
  - LobbyMenu, CustomizeMenu
  - Each menu component has a right-click "Build … UI (Edit Mode)" option. Buttons are wired by name at runtime.
- **Editor:** `Scripts/Editor/MenuScenesBuilder.cs` creates both scenes. The one-shot runner was moved to `/_to_delete/`.
- **Flow changes:**
  - Loading → GameLobby; match end → GameLobby.
  - Shop LEAVE → CharacterCustomization; after buying → Arena.
  - CloudSave restore reloads the new scenes.
  - CharacterCustomization plays standalone in the editor.
  - The corner cash badge (CashSystem) is hidden in both menus, which show their own.
- **Loading screen:** tips now sit on a wooden TIP board with a tomato, there are 10 tips (new ones about customize, shop, ranks and accounts), and each new tip pops in.
- **Tested in Play:**
  - Loading → GameLobby works.
  - The fighter wears the saved colours in both scenes; name, rank and cash show.
  - Couldn't click buttons in the Game view remotely, so the scene-to-scene button flow still needs a manual click test.

## 2026-12-12 — Lobby fighter must show the customization choices
- **User:** "what ever i select in customization also show in lobby scene" (screenshot: lobby fighter's hair not visible, looks like a blue cap).
- **Cause:** the lobby camera sat below head height (y 1.05) looking up, so the hair on top of the head (the colour picked in customization) was hidden behind the headband. The look itself was applied.
- **Fix:**
  - GameLobby camera moved to (0, 2.2, -10.5) looking slightly down.
  - Fighter moved closer, to (0.55, 0, -6), so it's bigger.
  - The player card moved to the right edge (x -300) so it no longer covers the fighter's legs.
  - CharacterCustomization camera raised to 1.6 m, looking slightly down.
  - `MenuFighter` now re-applies the saved look for the first frames, and whenever the fighter's look differs from the saved one.
  - Builder defaults were updated to match.

## 2026-12-12 — HOME button on the leaderboard
- **User:** "please add a home button along side top of leaderboard"
- **Done:**
  - `Leaderboard.cs` now has a wooden HOME pill with a house icon at the top-left of the board, beside the "TABLA DE CAMPEONES" ribbon. It fades in and out with the board.
  - It's clickable whenever the board is shown and the pointer is free: between rounds, at match end, and on touch.
  - It calls `MatchManager.QuitToMenu()`, which goes to GameLobby offline and leaves the Photon session online.
  - Added a new `Icon_Home` to MenuArt.
- **Note:** while you hold TAB during play the mouse is locked, so you can't click it then. Esc → MAIN MENU still works there.

## 2026-12-12 — First Android APK
- **User:** "okay now i want to build apk so i install and play with my family member"
- **Result:** `Builds/TomatoSlam.apk` (47 MB, IL2CPP ARM64, package com.gamebuzzz.tomatoslam, signed with the laptop debug key). The build took 25 minutes the first time.
- **Problem found:** the URP settings (Mobile/PC RP assets v13, Global Settings v10) were saved by Unity 6.3 on the home PC. The laptop's Unity 6.2 (URP 17.2, which expects v12/v8) refused to build with them.
  - The build script lowered the version numbers only during the build, then restored the original files (checked: back at 13/10).
  - **Long-term fix:** use the same Unity version on both PCs, ideally 6000.3.21f1 on the laptop too.
- **Housekeeping:** the build helper script was moved to `/_to_delete/`, and `/Builds/` was added to `.gitignore`.

## 2026-12-12 — Testing on a phone over USB
- **User:** "i have to test this game by connecting my phone to laptop using android cable"
- **Done:**
  - Gave the phone steps: Developer options, USB debugging, data cable, allow the laptop.
  - Added `Scripts/Editor/PhoneBridge.cs`, an editor helper that runs Unity's own adb.
  - How it works: requests go in `Builds/adb_request.txt` and answers come back in `Builds/adb_result.txt`. It supports install, `launch` (start the game), and `logcat-start` / `logcat-stop`, which record Unity, crash and runtime errors to `Builds/phone_log.txt`.
- **Checked:** adb 34.0.5 works from the Unity 6.2 SDK. No phone was attached yet.
- **Next:** when the phone is connected, install `Builds/TomatoSlam.apk`, launch it, record the log while playing, and fix any errors.

## 2026-12-12 — Unity Remote 5
- **User:** "i want debuging using unity remote 5"
- **Done:**
  - Editor Settings → Unity Remote set to: Device "Any Android Device", Compression JPEG, Resolution Downsize, Joystick Source Remote (via PhoneBridge `unity-remote`).
- **Still blocked:** Windows doesn't detect the phone on USB at all (no MTP/ADB device in the Windows device list). Unity Remote also needs adb to see the phone, so it won't connect until the cable/port/USB mode is fixed.

## 2026-12-12 — Android Logcat package
- **User:** "i want to run my apk using android logcat"
- **Done:**
  - Added `com.unity.mobile.android-logcat` 1.4.7 to `Packages/manifest.json`. It installed, and the window opens with Alt+6 (Window → Analysis → Android Logcat).
- **Still blocked:** the window shows "No device" because Windows still doesn't detect the phone on USB.

## 2026-12-13 — Laptop restart, commit/push to all branches, logcat corruption still reproduces
- **User:** restarted laptop after an earlier Unity freeze; asked to reconnect phone, reopen Unity and resume Logcat testing; then asked to commit and push code to zeeshan, Development and main branches, then test.
- **Done:**
  - Reconnected phone and Unity Editor after restart (Editor had itself crashed/closed once more; reopened via Unity Hub).
  - `disk-check` PhoneBridge command confirmed OneDrive is running on the laptop, but the project folder (`D:\UnityProjects\BackUpTomatoSmash`) showed no OneDrive sync markers — ruled out as the cause.
  - Committed all new work to `zeeshan` (GameLobby/CharacterCustomization/Shop scenes, account & career systems, Google Sign-In + Firebase cloud backend, diagnostic editor tools), excluding `ProjectSettings/ProjectSettings.asset` and `Assets/_Recovery/` as always.
  - **Could not push or merge into Development/main from here**: this cloud session's network policy blocks `git push` outright (clone/fetch only), and a local branch checkout partway failed (needed file-delete permission, which was then granted) — left the repo correctly back on `zeeshan` with the commit intact. **You still need to push `zeeshan` and merge into Development/main yourself via GitHub Desktop.**
  - Did a genuinely clean rebuild (cleared `Library/Bee` etc., forced script recompile via manual Ctrl+R in the Editor since file-watching doesn't pick up edits made through this remote bridge) — build succeeded, no errors.
  - Reinstalled and tested on the phone via Logcat: **the `level1 (GameLobby.unity) is corrupted` / `Position out of bounds!` native crash still reproduces**, immediately after `CloudSave.Start()` begins its Firebase anonymous sign-in. This rules out build/Gradle cache staleness and OneDrive interference as causes.
- **Current theory:** the corruption is in serialized data referenced by `GameLobby.unity` itself (the newly added Shop/account-related meshes, materials, or procedurally-generated sprite atlases under `Art/Textures/MenuUI`, `ShopUI`, `AccountUI`), not a cache or sync issue.
- **Next:** bisect by temporarily removing the newest heavy assets from `GameLobby.unity`'s scene/build (Shop_Environment mesh, the generated UI sprite atlases) one at a time, rebuild, and retest to isolate which asset's data is corrupting.

## 2026-12-13 — AccountUI sprite regeneration did not fix the crash
- **Done:** You rebuilt the Account Panel in GameLobby.unity (regenerating `AccountUI_Sprite0_0/1_1.asset` fresh) and saved the scene; rebuilt and retested on the phone.
- **Result:** Identical `level1 is corrupted` / `Position out of bounds!` crash on the `Loading.Preload` thread, same as before. Ruled out: the AccountUI sprite assets specifically being stale/corrupted leftovers — the bug reproduces even with freshly regenerated versions, meaning either the corruption is elsewhere in GameLobby's referenced assets, or it's something structural about how GameLobby.unity's content gets serialized for Android (not a one-off bad file).
- **Stopping for the night** given the hour; next session should bisect further — e.g. temporarily stub the GameLobby scene down to just a camera + empty canvas (remove the 3D environment mesh, Account/Lobby UI, fighter prefab one at a time) and rebuild between each removal to isolate exactly which object's data triggers the "Position out of bounds" read.

## 2026-12-13 — Check that UI assets are real files in Assets (MenuUI / GameLobby)
- **User:** "check all of my ui assets are in assets folder, if not save them there"
- **Checked:** GameLobby.unity: all 51 Image sprite references point to real assets (none empty). MenuUI folder: 22 of the 23 PNGs that `MenuArt.All` expects are there.
- **Missing:** `Art/Textures/MenuUI/Icon_Home.png` (the HOME button icon on the Leaderboard, `Leaderboard.cs:102`) was never saved, so that icon is drawn in code at runtime.
- **Tried:** a `menuart-ensure` PhoneBridge command to write it; it caused a compile error, so it was removed again (project compiles cleanly after the revert). **Still to do:** create Icon_Home.png.

## 2026-12-13 — Loading / Splash screen as real scene objects
- **User:** "i want my loading scene assets in the assets folder... i want splash UI also without play mode so i can see there"
- **Checked:** every art/sound file the loading screen uses is a real file in Assets: `Resources/Splash/` (background, bar frame, fill, tomato, sparks + Sfx) and MenuUI (WoodPill, Icon_Tomato, Plank). There's no font file in the project, so text uses Unity's built-in `LegacyRuntime.ttf` (drop a .ttf into `Resources/Fonts/` named `Body`/`Heading` to use your own; the code already looks there).
- **Problem:** Loading.unity and Splash.unity (~7 KB each) held only a camera + the SplashScreen script; the whole Canvas/artwork/bar/tips was built in `Start()` at runtime, so nothing was visible outside Play mode.
- **Done:** `SplashScreen.cs` now keeps its UI as serialized scene objects. New right-click option on the component: **Build Loading Screen UI (Edit Mode)**, which builds "Loading Canvas" as real objects using the PNGs (shown at 45% as a preview). In Play mode it uses that saved UI and only builds in code if the scene has none (e.g. Play pressed directly in GameLobby).
- **To use:** open Loading.unity → select "Loading" → right-click the Splash Screen component header → Build Loading Screen UI (Edit Mode) → Ctrl+S. (Splash.unity is an older copy, not in Build Settings; same option works there.)

## 2026-12-13 — Account panel opens from SIGN UP / LOG IN
- **User:** "i want this account canvas panel active when i press sign up or login" (screenshot: panel showing over the lobby with LOG OUT on top of SIGN UP / LOG IN)
- **Cause:** after tonight's "Build Account Panel" rebuild, `AccountPanel` and every button were saved switched on in GameLobby.unity, so in the editor it covered the lobby with both signed-in and signed-out buttons at once. In Play mode `AccountPanel.cs` already hides it and opens it from the top-right "SIGN UP / LOG IN" button (AccountButton).
- **Done:** `AccountPanel.cs` builder now saves the panel closed with LogOutButton hidden (the signed-out look). In GameLobby you unticked `AccountPanel` and `LogOutButton` and saved.
- **Checked:** you pressed Play — panel is hidden at start and opens on SIGN UP / LOG IN showing only SIGN UP + LOG IN.
- **To edit the panel later:** tick `AccountPanel` in the Hierarchy, make changes, untick it again, save.

## 2026-12-13 — Audit: what is still made at runtime
- **User:** "please confirm me all of the not made at runtime"
- **Also fixed:**
  - You renamed the canvas to "Account Canvas panal", so `AccountPanel.cs` couldn't find it and built a second copy at runtime. It now finds the canvas by name or by its AccountButton + AccountPanel children.
  - Login works (Editor.log: logged in as 'Zeeshan', save restored and synced).
  - The red "Unity Remote requirements check failed (adb forward tcp:7201)" error: Unity Remote Device set back to None.
  - The red "TimelineWindow:OnOpenAsset ... expected signatures" errors are from the Timeline package (version mismatch), are harmless, and are NOT compile errors. The Editor log shows 0 compile errors. My earlier `menuart-ensure` command was wrongly reverted because of them; it's back and `Icon_Home.png` now exists.
  - New PhoneBridge `missing-scripts` command: 0 missing scripts across all build scenes and prefabs.
- **Saved in scenes (editable):** Loading Canvas; GameLobby (Lobby Canvas, account canvas, camera, sun, environment, fighter); CharacterCustomization (Customize Canvas, camera, sun, environment, fighter); Shop (Shop World, Shop Shots, Shop Cameras, camera, sun, environment); Arena (camera, sun, environment, HUD object, ground paint + tomato flood objects).
- **Still built in code at runtime:** HUD.cs (whole in-match HUD + MobileControls + Leaderboard incl. HOME button), CashSystem (Cash Canvas), MenuStage "[Scene Fader]", EnemyHighlight markers, old MainMenu scene (not in build). These draw their sprites in code too.
- **Runtime by design (gameplay/systems):** fighters spawned from Fighter.prefab, tomato pool, splats/juice FX, ground paint/flood textures, audio pools, render helpers, Photon NetworkRunner, CloudSave service.
- **Open:** 45 "missing script (Unknown)" warnings in the log came from earlier Play runs; the saved scenes/prefabs are clean, so watch whether they come back.

## 2026-12-13 — In-match UI, cash popup and scene fade saved (nothing UI built at runtime)
- **User:** "yes please saved scene" (convert HUD, phone controls, Leaderboard, cash popup, scene fade)
- **Done:**
  - **UI shapes are real PNGs:** `RuntimeSprites.cs` now loads `Assets/_TomatoSlam/Resources/UISprites/*.png` (Rounded, Circle, Ring, FrameBorder, Azulejo, PapelPicado, Ribbon, Crown, Medal, Gradient, SoftGlow, Splat). If one is missing, the editor draws and saves it once; the game never draws them anymore.
  - **Arena.unity → "HUD Canvas":** the whole in-match HUD, Leaderboard (with HOME) and phone controls (TouchControls) are saved objects. Right-click the HUD component → **Build HUD (Edit Mode)** to rebuild. Button actions are hooked up in code at Start (not saved). Per-player name tags / leaderboard rows are copies of the saved **TagTemplate** / **RowTemplate**. Arena got its own EventSystem.
  - **Prefabs:** `Resources/Prefabs/Cash System.prefab` (wallet badge + prize panel) and `Resources/Prefabs/Scene Fader.prefab` (fade colour). The game creates them from these prefabs.
  - New PhoneBridge command `bake-ui` does all of the above in one go.
- **Big pre-existing bug found and fixed:** 10 MonoBehaviours shared a file with another class (UISway, ButtonBounce, UIIntro, MenuCashBadge, MenuCameraDrift, MenuFighter, SceneFader, TouchButton, VirtualJoystick, TouchLookArea). Unity can't link those to a script when saved, so 103 components across Arena, GameLobby, CharacterCustomization, Shop and MainMenu were saved without a script → "missing script" warnings, and lobby intro animations, button bounce, camera drift, flag sway and the cash badge didn't work in the saved menus. Each class now has its own file (`<ClassName>.cs`), and 112 scene/prefab references were repointed in place (no scenes rebuilt, your edits kept). `MenuStage.cs` is now an empty stub (safe to delete).
- **Checked:** 0 compile errors; Unity scan: 0 missing scripts; every sprite in Arena (147) and both prefabs points to a real file in Assets; your Play test: HUD, Leaderboard, Pause/Resume/Menu, menu animations and fades all work; log after the test: 0 missing-script warnings, 0 exceptions, HUD used the saved version.
- **Not yet tested:** the cash prize panel (only appears at the end of a full match) and phone controls on the actual phone.
- **Still built at runtime by design:** fighters, tomatoes, splats, ground paint/flood textures, sound pools, EnemyHighlight markers, network runner, cloud save service.

## 2026-12-13 — Two Console warnings checked
- **User:** "i have two warning please check it"
- **URP "Missing types ... URPReflectionProbeSettings":** the project's packages come from Unity 6000.3 (home PC, URP 17.3); the laptop runs 6000.2.2 (URP 17.2), which doesn't have that settings type. Harmless (one switched-off URP option is ignored on the laptop). Not deleted, because the home PC would add it back. The red "TimelineWindow:OnOpenAsset" error has the same cause. Real fix: same Unity version (6000.3.x) on both machines; that would also remove BuildApkOnce's URP version patching.
- **"Database URL not set in the Firebase config":** printed by the Firebase SDK because google-services.json has no Realtime Database URL. The game uses Firestore + Auth only, so it's harmless; left as is.

## 2026-12-13 — Phone test with Android Logcat: level1 crash is gone
- **User:** "please testing using android logcat i connected my phone with it"
- **Done:** PhoneBridge `build` command added (starts BuildApkOnce without a Ctrl+R). Fresh APK built (0 errors), installed on the Vivo V2111, recorded with logcat.
- **Result:** no more `level1 is corrupted` crash. The game loads the lobby, Firebase signs in and syncs, the match loads and the HUD shows. Most likely cause of the old crash: GameLobby (level1) held 22 components saved with no script link (the shared-file bug fixed earlier tonight); their leftover data was written into the build and the phone couldn't read it.
- **Found in the match:** "Can't add component because class 'CapsuleCollider' doesn't exist!" (SplatFX makes a temporary cylinder for its mesh; phone builds had stripped CapsuleCollider). Fixed with `Assets/_TomatoSlam/link.xml` keeping the primitive colliders. Rebuilding to verify.
- **Note:** the logcat recording sometimes stops updating after ~20 s; restart it with logcat-stop / logcat-start.
- **Retest after link.xml (04:45):** rebuilt (3.5 min, 0 errors), installed, played a match on the phone. Splats show; the phone's log buffer has no CapsuleCollider error, no other errors, no crash; Unity only logged at startup + cloud save. Fixed.
- **Tip:** if an install hangs, the phone screen is probably locked. Unlock it.
- **Still not tested on the phone:** touch controls in detail (joystick/jump/pause/crown) and the end-of-match cash prize panel.
