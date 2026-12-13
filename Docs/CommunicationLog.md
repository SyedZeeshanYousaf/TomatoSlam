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

## 2026-12-13 — Committed tonight's work to zeeshan
- **User:** "commit everything (new scripts, link.xml, UISprites, prefabs) to zeeshan"
- **Done:** commit `dd9d390` on `zeeshan` (74 files: scenes, scripts, 10 new class files, UISprites, prefabs, Icon_Home.png, link.xml, this log). `zeeshan` is now 2 commits ahead of GitHub (this one + `f15ca4d` from earlier tonight). **Push from GitHub Desktop** (this session can't push to GitHub).
- **Left out on purpose:** `ProjectSettings/ProjectSettings.asset` and `Assets/_Recovery/` (standing rule); `Packages/manifest.json` + `packages-lock.json` (the laptop's Unity 6000.2 removed the built-in `adaptiveperformance` and `vectorgraphics` modules that 6000.3 uses; committing would turn them off on the home PC); `EnemyHighlight.cs` (only line endings changed, no real edits).

## 2026-12-13 — zeeshan merged into Development
- **User:** "i pushed code in zeeshan branch now i want to merge my code to devlopment"
- **Done:** on GitHub, Development had nothing zeeshan lacked (zeeshan 6 commits ahead, no conflicts). Opened PR #1 (zeeshan → Development) listing the 6 commits, and merged it: Development is now at merge commit `3595158` and contains everything on zeeshan.
- **Next:** Development → main (same way) when you're ready.

## 2026-12-13 — UI overlap on the phone fixed (responsiveness)
- **User:** "please fix these responsiveness and overlapped issue with my UI" (phone screenshots: TOMATO SLAM sign covering PLAY OFFLINE; YOUR PLAYER board covering TOMATO SHOP)
- **Cause:** every canvas scaled with "match width/height 0.5". On the phone's 20:9 screen that leaves only ~966 of the 1080 units of height the layout was designed for, so elements squeezed together and overlapped.
- **Done:** all 9 saved canvases (Arena, GameLobby x2, CharacterCustomization, Loading, MainMenu, Shop, Cash System + Scene Fader prefabs) and `UIFactory.CreateCanvas` now **match height** (1). New `Scripts/UI/CanvasFit.cs` switches screens narrower than 16:9 (tablets, 4:3) to match width so nothing is cut off sideways. It only changes the CanvasScaler setting.
- **Checked:** rebuilt (0 errors), installed; on the phone the lobby, Customize screen and in-match HUD no longer overlap.
- **Note:** the status bar / navigation buttons in the screenshots: fullscreen is already on in Player Settings, so those are Android's temporary bars (shown when swiping from the edge or taking a screenshot).
- **Tip:** if adb shows no device after reconnecting, PhoneBridge `kill-server` then `devices -l` brings it back.

## 2026-12-13 — TOMATO SHOP button in the Lobby
- **User:** "i want tomato shop in Lobby scene"
- **Done:**
  - `LobbyMenu.cs`: TOMATO SHOP button (same look as on Customize: wood pill, tomato icon, slide-in) at the top right under CASH, above SIGN UP / LOG IN; it opens the Shop. Part of "Build Lobby UI" from now on.
  - Added just that button to the saved GameLobby scene (PhoneBridge `lobby-add-shop`); the rest of the Lobby Canvas and your edits were not touched.
  - `ShopScene.ReturnTo`: the shop now remembers which scene opened it, so LEAVE SHOP goes back to the Lobby or Customize (it always went to Customize before). Buying a bag still goes straight to the Arena.
- **Checked:** 0 compile errors; button saved with proper script links + WoodPill.png; rebuilt and installed. On the phone: button shows and fits, opens the shop, LEAVE returns to the lobby.

## 2026-12-13 — Lobby layout from the reference picture
- **User:** sent a reference: LOG IN / SIGN UP under CASH, TOMATO SHOP inside the PLAYER card.
- **Done:** LOG IN / SIGN UP is now a blue glossy button with a person icon, top right under CASH (376x80). TOMATO SHOP is an orange glossy button with a tomato icon and a tilted price tag, inside the PLAYER card above CUSTOMIZE; the card grew from 236 to 330. Only those pieces were replaced in the saved GameLobby (PhoneBridge `lobby-layout`); rebuilds use the same layout. Saved scene checked. Not yet seen on the phone (the laptop disconnected during that build).

## 2026-12-13 — Email accounts, "email already registered", FORGOT PASSWORD
- **User:** "add forget password option in sign in and also check if email exist already then tell email already exist"
- **Why the change:** accounts used a name turned into a fake address (name@players.tomatoslam.game), so no reset email could ever arrive.
- **Done:**
  - Account panel: the first field is now **Email** (email keyboard, 64 chars; object still named NameField). Sign-up needs a real email + 6+ character password.
  - Sign-up with an email that's already registered (by email or Google) → "This email is already registered. LOG IN, or tap FORGOT PASSWORD." (Firebase's EmailAlreadyInUse.)
  - **FORGOT PASSWORD?** link under the password field: sends Firebase's reset email to the typed address. Message stays neutral ("If an account uses ..., a reset link is on its way. Check your inbox (and spam).") because Firebase's email enumeration protection doesn't say whether an email is registered.
  - Old name-only accounts still log in by typing the name; they can't reset by email (the message says so).
  - The panel remembers the last email used; sign-up no longer overwrites the player name from CUSTOMIZE.
  - Files: CloudSave.cs, FirebaseCloudBackend.cs, AccountPanel.cs, PhoneBridge `account-email` (updated the saved GameLobby: Email placeholder + ForgotButton).
- **Checked:** 0 compile errors; saved scene has the Email field and one ForgotButton; APK built (0 errors).
- **Not yet tested on the phone** (phone not connected). Test: sign up with a new email → works; sign up again with it → "already registered"; FORGOT PASSWORD → reset email arrives.

## 2026-12-13 — Lobby tomato crate raised, made lobby-only
- **User:** lift the tomato crate behind the PLAYER card a little, as its own lobby object to adjust; chose "y 0 to 0.4 at the same spot".
- **Found:** that crate wasn't part of the merged street mesh: it was the 2nd TomatoCrate prefab instance in GameLobby, at (3.9, 0, -3.6). Same prefab as the Arena's restock cart.
- **Done:** unpacked it into a plain lobby-only object **LobbyTomatoCrate** (15 parts, same mesh/material assets) and raised it to y 0.4 → (3.9, 0.4, -3.6). Changing it no longer touches TomatoCrate.prefab or the Arena. The left crate is still a normal prefab instance. (PhoneBridge `lobby-crate` / `lobby-crate force`; the first attempt ran while Unity was in Play mode and wasn't saved, the forced run saved the scene with your own unsaved edits as you asked.)

## 2026-12-13 — Account message fits the panel and is readable
- **User:** the "If an account uses ..., a reset link is on its way..." message ran outside the panel and was hard to read (gold on brown).
- **Note:** forgot password works: the reset message appeared for zeeyousaf100@gmail.com.
- **Done:** MessageText now wraps inside the panel (640x92, between FORGOT PASSWORD? and SIGN UP / LOG IN), shrinks long messages (26 → 18 pt) and has a dark outline. Success messages are bright green, errors light red. Applied to the saved GameLobby (PhoneBridge `account-message`) and to `AccountPanel.cs` for rebuilds. 0 compile errors; saved values checked.
- **Text change (user's wording):** the forgot-password success message is now "Reset link sent to your email! Check your inbox." (CloudSave.ResetPassword). Compiled, 0 errors.

## 2026-12-13 — Fresnel rim glow on enemies
- **User:** "please add Fresnel effect when other teams see the other player enemy" (reference: low-poly fighter with a yellow rim glow and a ground ring)
- **Done:**
  - New shader `Assets/_TomatoSlam/Shaders/EnemyFresnel.shader` ("TomatoSlam/Enemy Fresnel", URP): draws the fighter again as a slightly bigger additive shell, see-through in the middle and glowing yellow at the edges, pulsing.
  - Material `Assets/_TomatoSlam/Resources/Materials/EnemyFresnel.mat`: tune Rim Colour, Rim Width, Brightness, Glow Outset, Pulse Speed/Amount in the Inspector.
  - `EnemyHighlight.cs`: each player's enemies (other team, alive) get the glow as an extra material on their body renderers, next to the existing ring and arrow; removed on death / same team / highlight setting off; re-added if the look changes materials. Teammates and you never glow. (File back to LF line endings.)
- **Checked:** 0 compile errors, no shader errors; your Editor test: enemies glow, looks good.

## 2026-12-13 — Splash / loading screen fits every phone
- **User:** "check my splash UI is not responsive" (phone screenshot: LOADING % cut at the bottom, tips missing, flags clipped)
- **Cause:** the whole splash (background + bar + text + tips) was one picture scaled to FILL the screen. On a 20:9 phone that's ~1.44x, pushing ~270 units off the top and bottom, which cut the text and tips at the bottom.
- **Done:** two layers. "Art" (background) still FILLS the screen; a new "UI" layer (Bar, LOADING text, TipBoard) is scaled to FIT, so it's never cut on wide phones or tablets. `SplashScreen.cs` (new serialized `ui` field, Build + Update) and the saved Loading.unity (PhoneBridge `splash-split`, kept your positions). 0 compile errors; saved hierarchy checked.

## 2026-12-13 — Uncle Fumy talks (dialogue letter sound)
- **User:** asked what the letter sound is and for options; previews sent (1 current tick, 2 voice babble, 3 guitar pluck, 4 wooden tock, 5/6 keyboard). Chose **2, funny voice with low pitch**.
- **Before:** `UISfx.Tick` (1650 Hz sine tick, every 3rd letter, pitch 1.1-1.5).
- **Done:** `UISfx.Voice(letter, pitch)`: Animal-Crossing-style babble generated in code (5 vowel syllables a/e/i/o/u at a 105 Hz voice, `UISfx.VoiceBasePitch`; made once and reused). `ShopScene.Typewriter` now plays it on every 2nd letter, pitch 0.92-1.12; spaces/punctuation silent. 0 compile errors. Preview: 2b_Fumy_Voice_Low.wav.
- **Tweak:** deeper/higher → change `VoiceBasePitch` in UISfx.cs; louder/quieter → the 0.5 volume in `UISfx.Voice`.

## 2026-12-13 — Background music suggestions
**User:** please suggest me low pitch background music
**Claude:** The game had no music yet (only an empty Audio/Music folder). Made 3 low-pitch, loopable previews: 1 Siesta Plaza (80 bpm guitar), 2 Tomato Tango (96 bpm habanera), 3 Flamenco Night (100 bpm strums + cajón).

## 2026-12-13 — Add Tomato Tango to the game
**User:** please add 2 tomato tango in my game
**Claude:** Added `Audio/Music/TomatoTango.wav` (mono, imported as Vorbis, compressed in memory) and new script `Scripts/Core/MusicPlayer.cs`. A "Music Player" object (AudioSource + MusicPlayer, volume 0.35, 1.5 s fade-in) is saved in Loading, GameLobby, CharacterCustomization, Arena and Shop. The first one keeps playing across scenes (DontDestroyOnLoad) and the extra copies remove themselves, so the song never restarts. `MusicPlayer.Master` (0–1) is ready for a future settings slider. PhoneBridge got a `music-player` command.

## 2026-12-13 — Change the loading tomato SFX
**User:** please change the loading tomato sfx
**Claude:** The loading screen plays a 3 s stretchy squelch loop (`Resources/Splash/Sfx/loading_stretch.wav`, pitch 0.8→1.3 as the bar fills) and a splat at 100%. Sent the current loop plus 3 low-pitched options to choose from: 1 Bubbling Sauce, 2 Rubber Squeeze, 3 Juicy Plops. Nothing changed in Unity yet.

## 2026-12-13 — Two more bubbling-sauce loading sounds
**User:** give me two more similar to 2nd bubbling sauce — like tomato sauce
**Claude:** Made 2 more tomato-sauce bubbling loops: 4 Thick Sauce (fewer, bigger, deeper "blorp" bubbles, slow boil) and 5 Rolling Boil (many small bubbles in swelling waves with an occasional juicy pop). Waiting for the user to pick; nothing changed in Unity yet.

## 2026-12-13 — Loading sound: Thick Sauce
**User:** slow and thick suace
**Claude:** Replaced `Resources/Splash/Sfx/loading_stretch.wav` with the Thick Sauce bubbling loop (same file name and GUID, so SplashScreen needs no relinking; only its comment was updated). Pitch still rises 0.8→1.3 as the bar fills; the 100% splat is unchanged.

## 2026-12-13 — Thick Sauce not heard
**User:** no i want thick sauce sfx play
**Claude:** The swap had worked, but Thick Sauce was ~97% below 300 Hz (laptop/phone speakers can't play that) and the new Tango music covered it. Remade it louder in the mids (bubble harmonics + wet pop on each burst; 46% above 300 Hz), set it to preload and 2D, raised the loading sound to 0.9, kept the pitch slow (0.85→1.1), and the music now drops to 35% while the bar fills and comes back after (MusicPlayer.Master, reset in SplashScreen.OnDestroy).

## 2026-12-13 — Thick Sauce as a scene object
**User:** okay use it in loading scene
**Claude:** The loading sound was made by code at runtime; now it's a real "Loading Sound" child object (AudioSource with the Thick Sauce loop) under the SplashScreen in Loading.unity, linked in SplashScreen's new Sound fields (stretch + splatClip). Code only falls back to Resources if the object is missing. PhoneBridge got `loading-sound`.

## 2026-12-13 — Throw tomato SFX
**User:** i want to change sfx for throw tomato in gameplay
**Claude:** Found there is no throw sound today (TomatoThrower.Launch plays nothing; only the hit splats squish_01–05 via Tomato/SplashAudio). Sent 3 low-pitched throw options: 1 Soft Whoosh, 2 Slingshot Thwup, 3 Juicy Swish. Nothing changed in Unity yet.

## 2026-12-13 — Throw sound: Juicy Swish
**User:** i want to use third one juicy swish
**Claude:** Added `Audio/SFX/Throw/JuicySwish.wav`. TomatoThrower got a Sound section (throwAudio, throwSound, volume 0.8, pitch variation 0.08) and `PlayThrowSound(charge)` — called in Launch; charged throws are slightly louder/deeper. Fighter.prefab and NetFighter.prefab now have a "Throw Sound" child (3D AudioSource, 3–30 m). NetMatch.RPC_Tomato plays it on other players' screens online. PhoneBridge got `throw-sound`.

## 2026-12-13 — All SFX in Assets
**User:** please ensure all sfx that is used are in my assert folder?
**Claude:** Audit: all 29 audio files are inside Assets/_TomatoSlam and every sound linked in scenes/prefabs points to an existing file (0 broken). The only sounds not in Assets were UISfx's 12 code-made sounds (Strum, Fanfare, Tick, CountTick, Pop, Ding, Whoosh, Voice_a/e/i/o/u) — saved them as .wav in `Resources/Audio/UI/` (PhoneBridge `uisfx-export`), and UISfx now plays those files (code synthesis kept only as a backup if a file is missing). Noted: Resources/Splash/Sfx/squish_01–04 and squishpop are unused but still go into the build.

## 2026-12-13 — Tomatoes increasing by themselves?
**User:** please test my gameplay i think my tomatos are automatically increase
**Claude:** Read all ammo code: tomatoes only go up from (1) standing within 2.3 m of one of the 6 Arena carts (+25 every 2 s, up to 100, repeats while you stay), (2) the 100 refill at every round start (+ shop stock in round 1), (3) online copy from the host. Spawns are ~3.8 m from the nearest cart, so no refill at spawn. Added an `[AmmoTest]` Console log (Editor/development builds only) that prints the reason every time the local player's tomatoes go up. Waiting for a test round.

## 2026-12-13 — Ammo test result
**User:** yes i played tell me
**Claude:** Log showed only 2 increases in the round: 35→60 from the cart at (5.2, 0, -14) (player stood 1.5 m from it for 2 s, at t=39 s), and 44→100 from the round-2 refill. No unexplained increase, so no bug; the cart near the blue side's path refills you just by standing beside it. Offered options (smaller radius / tap to restock / clearer feedback).

## 2026-12-13 — Commit and push to zeeshan
**User:** now commit the code to zeeshan also push it to zeeshan repo
**Claude:** Committed 68 files to `zeeshan` (music, loading/throw/UI sounds, splash fit, email accounts, lobby shop, Fresnel glow, AmmoTest log, the user's Shop_EDBD94FF.mat colour tweak). Left out as always: Packages/manifest.json, packages-lock.json, ProjectSettings.asset, Assets/_Recovery, and the line-ending-only EnemyHighlight.cs.meta. Push is blocked from this session (403), so the user pushes with GitHub Desktop.

## 2026-12-13 — Android logcat test (today's build)
**User:** please run a android logvat test i connected my phone
**Claude:** Vivo V2111 connected. Built a new APK with all of today's work (Succeeded, 0 errors, 2 warnings, ~16 min), installed (Success) and launched; the game is running (pid 4417). Logcat after ~40 s: no crash (crash buffer empty), no Unity errors/exceptions; only harmless Vivo/Android system lines (libprocessgroup timerslack, ion ioctl, AudioTrack client name). Asked the user to play through for a second log dump.

## 2026-12-13 — Tap the left side to throw
**User:** i want tomato throw on left half screen tap tap not on tomato button ... aim on right half screen / (stop) / everything is fine, camera drag is very good so don't change it, only tomato throw on tap of the left side
**Claude:** First attempt was stopped; reverted its MobileControls/PhoneBridge changes (it would have resized the camera-drag area). Final: new `TapThrowArea.cs` — a transparent left-half area (behind the joystick and buttons) where a quick tap (≤0.25 s, little sliding) throws; the joystick zone also throws on a quick tap (VirtualJoystick). THROW button hidden (MobileControls `throwButton` checkbox, off). Camera drag (LookArea), joystick dragging, JUMP etc. unchanged. Saved in Arena via PhoneBridge `tap-throw`.

## 2026-12-13 — Testing build (tap to throw)
**User:** okay now give me testing build
**Claude:** Build waited until the user stopped Play Mode, then succeeded (0 errors, 2 warnings, 8.5 min). Installed on the Vivo V2111 (Success) and launched. Ready for the user to test tap-to-throw on the left side.

## 2026-12-13 — Throw on the RIGHT side + testing build
**User:** sorry throw tomato from right side of screen its my mistake please set it and generate build
**Claude:** Tap to throw moved to the right side: TouchLookArea now throws on a quick tap (drag still rotates the camera, unchanged); TapThrowArea now covers the right half (catches taps in any gap on wide phones); joystick tap-to-throw switched off (left side no longer throws). Arena saved. Build succeeded (0 errors, 4:15). Install got stuck: Unity froze on adb; user ended adb.exe but Unity still didn't respond, so the user is restarting Unity. The install request (kill-server, devices, install, launch) is queued in Builds/adb_request.txt and runs automatically when Unity is back.

## 2026-12-13 — Unity freeze fix, stop, and commit
**User:** test by yourself / check my unity and test latest apk / stop everything / commit with message "throw tomatoes with right scrren tap tap"
**Claude:** Found Unity froze because PhoneBridge.Run read adb's output to the end before its timeout (adb's background server keeps the pipe open). Fixed: output is read in the background with a time limit (45 s, install 240 s). BlueStacks' adb may also block the phone port. User said stop: removed the queued install request. Then committed the right-side tap-to-throw work and the PhoneBridge fix to `zeeshan`.

## 2026-12-13 — Slower gameplay + 100% hits on the crosshair
**User:** players say gameplay is very fast; make fire on enemy 100% accurate if they're on the crosshair, and slow player speed to 50% so they can stop and focus on each other
**Claude:** Speed: CharacterMotor walk 4.6→2.3, sprint 7→3.5 on Fighter + NetFighter (BlockyAnimator walk/run matched so feet don't slide; code defaults too). Accuracy: TomatoThrower "Crosshair lock" (human players only): if the crosshair point is on/within 0.7 m of a living enemy, the throw aims at their chest (1.1 m) and the tomato homes on them (Tomato.HomeOn: steers 90 m/s², straight in for the last 2.5 m) so it always hits; stops if the target is already out. Online: NetBridge.TomatoLaunched/RPC_Tomato now carry the locked target so other screens fly the same path. Compiled with no errors.

## 2026-12-13 — Speed up 0.25
**User:** can you increase the speed to 0.25 more
**Claude:** Raised movement from 50% to 75% of the original: walk 3.45 m/s, sprint 5.25 m/s (Fighter + NetFighter, BlockyAnimator matched, code defaults).

## 2026-12-13 — Crosshair accuracy 75%
**User:** now i want reduce accuracy of hit to 75 %
**Claude:** TomatoThrower got `lockHitChance` (0.75) and `lockMissDistance` (1.3 m): with an enemy on the crosshair, 3 of 4 throws lock on and hit; the other 1 of 4 flies 1.3 m past their left/right side with no lock. Decided on the host, so online screens match.

## 2026-12-13 — Speed + accuracy per difficulty
**User:** current setup = Easy; Normal: less accuracy, walk 3.55 / run 5.35; Hard: even less, 3.65 / 5.45; Extreme: least, 3.75 / 5.55
**Claude:** Added walkSpeed, runSpeed and crosshairHitChance to each difficulty Level on the Arena's TomatoFlood (same table as the flood depth, editable in the Inspector). Values: Easy 3.45/5.25/75%, Normal 3.55/5.35/60%, Hard 3.65/5.45/45%, Extreme 3.75/5.55/30%. CharacterMotor, BlockyAnimator and TomatoThrower read the active difficulty (`TomatoFlood.Tuning`; online = host's difficulty); prefab values are the fallback. Lobby difficulty text now shows the aim %. PhoneBridge `difficulty-tuning` filled the saved scene.

## 2026-12-13 — Hit jerk
**User:** a little jerk back, pivot rotating back at the character's centre point, when a tomato hits a character
**Claude:** BlockyAnimator "Hit jerk": on every hit the whole body root (Visual) rocks back 14° around a pivot 1 m up (the centre), away from where the tomato landed: 0.07 s snap, then springs upright with a small wobble (~1 s). Not applied once the fighter is out (the fall animation takes over). RednessHealth got a `HitAt(worldPoint)` event (host + online clients) and exposes VisualRoot. All values editable in the Inspector (Hit Jerk section). The existing torso hit tilt is kept.

## 2026-12-13 — Revert hit jerk
**User:** no revert this jerk i want only hit effect
**Claude:** Removed the whole-body hit jerk (BlockyAnimator jerk code, RednessHealth HitAt/VisualRoot) — both files are back to before it (BlockyAnimator keeps only the difficulty speed changes). The normal hit effect stays: splat, body splat, red tint and the small torso tilt.

## 2026-12-13 — Red cap for the top scorer
**User:** a red cap worn by the leaderboard's top scorer; a tomato on the cap reduces more health (only the cap, body hits stay the same); calculate points each match to decide the cap wearer for the next match
**Claude:** Points = the leaderboard score (splats x 10 + outs x 50; ties: more outs, then more splats). At match over `CapKeeper.SaveTopScorer` saves the top scorer's name (PlayerPrefs, host/offline); every round start `CapKeeper.Apply` puts the cap on the fighter with that name. New `RedCap.cs`: blocky red cap (crown + button + brim, `Art/Materials/RedCap.mat`) on the Head bone of Fighter + NetFighter (sized from the head mesh; off unless worn), plus `Prefabs/Red Cap.prefab`. A tomato hitting the cap's collider reddens the wearer x2 (Damage Multiplier); body hits unchanged. Crosshair lock aims at the cap when the crosshair is on it. Online: NetFighter `HasCap` networked so everyone sees it. PhoneBridge `red-cap` built it.

## 2026-12-13 — Red P-cap + cap from the next round
**User:** update the red cap prefab with a red P cap; I played one match and in the next round my top scorer didn't wear the cap
**Claude:** The cap was only awarded at match over, and the match hadn't finished (no "[Red Cap]" log line). Now `CapKeeper.SaveTopScorer` runs at the end of EVERY round, so the top scorer so far wears the cap from the next round (and carries into the next match). Rebuilt the cap as a P-cap (baseball cap): rounded crown, top button and curved front peak — generated meshes saved in `Art/Meshes/RedPCap_Crown/Button/Brim.asset`, same RedCap.mat; on Fighter + NetFighter Head and `Prefabs/Red Cap.prefab`.

## 2026-12-13 — Use the user's cap.fbx
**User:** I added a cap at Art/Models — please use it
**Claude:** cap.fbx (mesh "LOW", built in cm with x100 scale, peak toward -Z, plus a Camera node; its textures diffuse/spec/normal .png weren't included). Importer set to no cameras/lights/materials. RedCap builder now fits cap.fbx when present: crown width = head width x 1.12 (scale 0.0288), turned 180° so the peak faces forward, sat on the head top, red RedCap.mat, hit box sized to it (0.41 x 0.37 x 0.72 m). Applied to Fighter + NetFighter Head and Prefabs/Red Cap.prefab. The generated P-cap is only a fallback if cap.fbx is missing.

## 2026-12-13 — Save the cap position/scale
**User:** (screenshots of Cap Model and LOW tuned in Play mode) please set its position and also scale
**Claude:** Saved the user's LOW values — position (-0.14966, -4.208, -0.14138), rotation X -77.633, scale 87.7642 — into Fighter, NetFighter and Prefabs/Red Cap.prefab (PhoneBridge `cap-low`), and re-sized the cap hit box to it (0.40 x 0.36 x 0.67 m).

## 2026-12-13 — Starting tomatoes per difficulty
**User:** change the first tomatoes given to 25 in easy, 50 in normal, 75 in hard and 100 in extreme
**Claude:** Added `startTomatoes` to each difficulty Level on the Arena's TomatoFlood (Easy 25, Normal 50, Hard 75, Extreme 100). TomatoThrower.Refill (every round start) uses it; shop-bought tomatoes still add on top in round 1; carts still refill up to 100. Saved in Arena.

## 2026-12-13 — Settings panel (music / sound / vibration)
**User:** a settings panel where the player can turn music, sound, and vibration (when tomatoes hit their character) on/off
**Claude:** New `SettingsPanel.cs` (Lobby): gear button (top right, under LOG IN / SIGN UP) opens a SETTINGS board with MUSIC / SOUND / VIBRATION ON/OFF toggles (green = on, grey = off) and DONE; saved in GameLobby as real objects (PhoneBridge `settings-panel`). GameSettings got MusicOn / SoundOn / VibrateOn (saved, all on by default). Music: MusicPlayer volume 0 when off. Sound: UISfx, splats (SplashAudio), throw swish and loading bubbling silent when off. Vibration: new `Haptics.Buzz` (Android 70 ms, iOS Handheld.Vibrate) when a tomato hits the local player (MatchManager listens to RednessHealth.AnyHit; online too).

## 2026-12-13 — RED CAP WINNER popup
**User:** a cap-winner popup after the leaderboard shows the top player: character name, the red cap image flying onto the character's head (cap sized to the head), then an X button back to the leaderboard — all PNG, not mesh
**Claude:** Drew 4 PNGs (Art/UI/CapPopup: blocky character bust, red P-cap front view, gold sunburst, X button), imported as sprites. New `CapWinnerPopup.cs` saved in Arena's HUD Canvas (PhoneBridge `cap-popup`): 3 s after FINAL RESULTS it opens over the leaderboard — "RED CAP WINNER!", rotating rays, character, the cap flies in on an arc (spin + shrink, 0.9 s), lands on the head (cap = 1.15x head width) with a squash, name + "N PTS · WEARS THE RED CAP!", then the X pops in; X closes it (leaderboard stays). Winner = `CapKeeper.FindTop` (leaderboard score; works online too).

## 2026-12-13 — Tomato counter 25/25 etc.
**User:** (screenshot 25/100) it should be 25/25 at the start of Easy, 50/50 Normal, 75/75 Hard, 100/100 Extreme
**Claude:** TomatoThrower `Capacity` = the difficulty's Start Tomatoes (else Ammo Capacity). It's now the start amount, the HUD maximum (MaxAmmo) and the cart refill limit, so the counter shows 25/25, 50/50, 75/75, 100/100 (shop-bought tomatoes still raise round 1's total above it). Online clients use the host's difficulty.

## 2026-12-13 — Cart refill per difficulty
**User:** refill in easy 5, normal 10, hard 15, extreme 25
**Claude:** Added `refillTomatoes` to each difficulty Level (TomatoFlood): Easy 5, Normal 10, Hard 15, Extreme 25. TomatoThrower.RestockAmount uses it; carts still only fill up to the mode's maximum. Saved in Arena.

## 2026-12-14 — Reset email in spam / Firebase template
**User:** why does forgot-password go to Gmail spam, fix it so it lands in the inbox; give the path and save it (then: "ok" to editing the Firebase console)
**Claude:** Spam cause: Firebase sends from the shared noreply@tomato-slam.firebaseapp.com with the default text. Opened Firebase console > Authentication > Templates > Password reset and filled sender "Tomato Slam", from "support", subject "Reset your Tomato Slam password" and a friendly message — Save failed: Firebase shows "Email template updates are currently unavailable for this project" (Firebase blocks template edits on this project). Nothing was changed. Working option: Templates > SMTP settings (still available) — send through Gmail SMTP with the user's own Gmail + an App Password (user types the password themselves).

## 2026-12-14 — Gmail SMTP for Firebase emails (in progress)
**User:** use my browser and then I'll fill it
**Claude:** In the built-in browser, Firebase > Authentication > Templates > SMTP settings: turned Enable on, filled sender zeeyousaf100@gmail.com, host smtp.gmail.com, port 587, username zeeyousaf100@gmail.com, security STARTTLS (not saved yet). Opened myaccount.google.com/apppasswords in a second tab; Google asks the user to re-enter their password there. The user creates the App Password, pastes it into the SMTP password box and clicks Save.

## 2026-12-14 — Gmail SMTP saved
**User:** put app name / switch to console / setting updated
**Claude:** Typed "Tomato Slam" as the App Password name (user created it and pasted it into Firebase themselves). After reloading the Firebase console, SMTP settings show as saved: Enable on, sender zeeyousaf100@gmail.com, smtp.gmail.com:587, STARTTLS. Firebase auth emails (password reset etc.) now go out through the user's Gmail.

## 2026-12-14 — Commit
**User:** commit these changes to zeeshan with message "improved progesstion and spam email issuse resolved for forget passowrd"
**Claude:** Committed the slower movement + crosshair lock, difficulty table (speed / accuracy / start + max tomatoes / refill), red cap (cap.fbx, RedCap, CapKeeper), RED CAP WINNER popup, settings panel (music / sound / vibration), hit-jerk revert, PhoneBridge commands and this log. Same exclusions as always (manifest, packages-lock, ProjectSettings.asset, _Recovery, EnemyHighlight.cs.meta line endings).
