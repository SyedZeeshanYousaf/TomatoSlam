# Tomato Slam

A 3D team tomato fight inspired by La Tomatina (Buñol, Spain), built in Unity 6 (URP).
Throw tomatoes at the other team: every hit turns a fighter's white shirt redder, a fully red
fighter is out, and a team loses the round when all its fighters are out. Best of 3 rounds.

- Over-the-shoulder camera, charge-and-throw with a trajectory arc
- 4 v 4 against bots, tomato crates to refill, splats on the ground and on clothes
- Mixamo animations (idle, run, strafe, backward run, throw, hit reaction, fall) retargeted onto a blocky dummy rig

## Open the project

1. Unity **6000.3.21f1** (Unity 6.3) with URP.
2. Open the project, then use **Tomato Slam > Build Everything** to regenerate scenes, prefabs and materials if needed.
3. Open `Assets/_TomatoSlam/Scenes/MainMenu.unity` and press Play.

More detail (controls, folder layout, how it fits together): [`Assets/_TomatoSlam/README.md`](Assets/_TomatoSlam/README.md).

## Roadmap

- Online multiplayer with Photon Fusion 2
- Tomato truck event, sound and music
