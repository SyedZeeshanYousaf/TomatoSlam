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
