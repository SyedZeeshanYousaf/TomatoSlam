# Tomato Slam

A team tomato fight inspired by La Tomatina (Buñol, Spain). Two teams throw tomatoes at each other.
Every hit turns a fighter's shirt redder. A fighter whose shirt is 100% red is out, and a team
loses the round when all its fighters are out. Best of 3 rounds.

Unity 6 (6000.3) · URP · new Input System · 3D · landscape · over-the-shoulder camera.

## First run

1. Open the project in Unity. When the scripts finish compiling, a dialog asks to build Tomato Slam. Click **Build now**.
   (Or use the menu **Tomato Slam > Build Everything** at any time. It is safe to run again.)
2. The builder creates the materials, prefabs, the `MainMenu` and `Arena` scenes, and the build settings, then opens `MainMenu`.
3. Press **Play**. To skip the menu, open `Scenes/Arena` and press Play.

## Controls

| Action | Keyboard + mouse | Gamepad |
|---|---|---|
| Move | WASD | Left stick |
| Look / aim | Mouse | Right stick |
| Charge and throw | Hold and release Left Click | Hold and release Right Trigger |
| Cancel throw | Right Click | B |
| Sprint | Shift | Left stick click |
| Jump | Space | A |
| Pause / free cursor | Esc | — |

Stand next to a tomato crate to refill. A longer charge gives a faster, flatter throw and more redness per hit.

## Folder structure

```
_TomatoSlam/
  Art/          Materials (generated), Models, Textures, Animations
  Audio/        Music, SFX
  Prefabs/      Fighter, Tomato, TomatoCrate (generated)
  Scenes/       MainMenu, Arena (generated)
  Settings/
  Scripts/
    Core/       Team, TeamMember, MatchManager (rules, rounds), PhysicsUtil
    Player/     CharacterMotor, PlayerController (input), TrajectoryPreview
    Cameras/    OverShoulderCamera
    Combat/     TomatoThrower, Tomato, RednessHealth (shirt redness), TomatoCrate, Ballistics, SplatFX
    AI/         BotBrain
    UI/         HUD, MainMenu, UIFactory, RuntimeSprites
    Editor/     TomatoSlamBuilder (generates everything)
```

## How it fits together

- **Fighter prefab**: one prefab for humans and bots. `PlayerController` or `BotBrain` drives the same
  `CharacterMotor` and `TomatoThrower`, so adding online players later means adding a third "driver".
- **RednessHealth**: the redness value (0–1). The shirt and sleeves blend from white to red through a
  MaterialPropertyBlock, and splat blobs stick to the shirt. At 1 the fighter falls over and is out.
- **Team colours** are on the headband and wristbands. Shirts stay white so the red is easy to read.
- **MatchManager**: spawns 4 v 4 (you plus 3 bots against 4 bots), then runs countdown, round, round over and match over.
  If the timer ends, the team with more fighters left wins, then the team with cleaner shirts.
- **BlockyAnimator**: Roblox-style animation done in code. The dummy is built on pivots (torso at the hips, head,
  shoulders, hips) and the limbs swing stiffly from them: idle sway, run swing, arms up when jumping, an overhand
  throw that winds up and holds while charging, a jolt when hit, and arms flung up when out. All angles and speeds
  are on the Fighter prefab's BlockyAnimator component.
- Tweak the rules (round time, players per team, rounds to win) on `GameSystems > MatchManager` in the Arena scene.
  Throw speed, ammo and redness per hit are on the Fighter prefab's `TomatoThrower`.

## Changing the dummy

The dummy is built by `TomatoSlamBuilder.BuildFighterPrefab`. Keep body parts under the right pivot
(`Torso`, `Head`, `ArmL`, `ArmR`, `LegL`, `LegR`) so they animate. Shirt and sleeves are the **Cloth Renderers**
on `RednessHealth`; headband and wristbands are the team-colour renderers on `TeamMember`.

## Next steps

1. Play-test and tune: throw speeds, redness per hit (default about 7 hits to go out), bot accuracy.
2. More blocky moves (dodge roll, victory dance, emotes).
3. Tomato truck event, slippery mush, sounds and music.
4. **Multiplayer with Photon Fusion 2**: import Fusion from the Asset Store, then sync only the inputs
   (move, look, throw) and hit events (who, where, seed), never textures. Redness stays host-owned.

## Online multiplayer (Photon Fusion 2)

The Photon SDK and your App ID are **not** in this repo (`.gitignore`). After cloning:

1. Download Photon Fusion **2.1.4** (`photon-fusion-2.1.4-stable-2500.unitypackage`) from Photon and import it
   (Assets > Import Package > Custom Package).
2. Create a **Fusion 2** app at https://dashboard.photonengine.com and paste its App ID in
   **Tools > Fusion > Fusion Hub** (choose **Advanced** mode, this game uses Host mode).
3. **Tomato Slam > Check Photon Fusion Setup** (turns on the `TOMATOSLAM_FUSION` define), then
   **Tomato Slam > Build Everything** (also builds the NetFighter / NetMatch prefabs).

Without Fusion the project still compiles and plays offline.
