# CollapseBlast (Unity)

This repository contains the Unity project source for **CollapseBlast**.

## Included
- `Assets/` (scripts, configs, prefabs, etc.)
- `Packages/`
- `ProjectSettings/`

## Not included (Art removed)
- Sprite / image files (PNG, etc.) were removed intentionally.

Because of this, after opening the project you may see missing sprites or blank visuals in the scene.
Gameplay / logic code is still included.

## Unity Version
- Unity 6 (6000.2.x)

## How to Open
1. Install Unity Hub and Unity Editor **6000.2.x**
2. Unity Hub → **Add** → select the project folder
3. Open the project (first import may take some time)

## Restore Visuals (Optional)
If you want visuals back, add your own sprites and assign them in:
- `Assets/Configs/SpriteSet_Default.asset`

## Build
- File → Build Settings
- Select platform (Android)
- Add the main scene to "Scenes In Build"
- Build / Run
