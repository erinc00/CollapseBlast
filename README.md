{\rtf1\ansi\ansicpg1254\cocoartf2822
\cocoatextscaling0\cocoaplatform0{\fonttbl\f0\fswiss\fcharset0 Helvetica;}
{\colortbl;\red255\green255\blue255;}
{\*\expandedcolortbl;;}
\paperw11900\paperh16840\margl1440\margr1440\vieww11520\viewh8400\viewkind0
\pard\tx720\tx1440\tx2160\tx2880\tx3600\tx4320\tx5040\tx5760\tx6480\tx7200\tx7920\tx8640\pardirnatural\partightenfactor0

\f0\fs24 \cf0 # CollapseBlast (Unity)\
\
This repository contains the Unity project source for **CollapseBlast**.\
\
\uc0\u9989  Included:\
- `Assets/` (scripts, configs, prefabs, etc.)\
- `Packages/`\
- `ProjectSettings/`\
\
\uc0\u55357 \u57003  Not included:\
- **Art / sprite image files (PNG, etc.)** were removed intentionally.\
\
---\
\
## Unity Version\
\
- Expected Unity version: **Unity 6 (6000.2.x)**  \
  (Project was tested with a Unity 6 build close to this version.)\
\
---\
\
## How to Open\
\
1. Install Unity Hub + Unity Editor **6000.2.x**\
2. In Unity Hub: **Add** \uc0\u8594  select the project folder\
3. Open the project\
\
> Note: The first open can take time due to asset/package import.\
\
---\
\
## Missing Art Assets (Important)\
\
This repo **does not include the sprite PNG files** (tiles, boxes, background art).  \
So after opening the project you may see:\
- Missing sprites in `SpriteSet_Default` (or related ScriptableObjects)\
- Blank/placeholder visuals in the scene\
\
\uc0\u9989  Gameplay / logic code is still included.\
\
### If you want to restore visuals\
Create or add your own sprites and then assign them here:\
- `Assets/Configs/SpriteSet_Default.asset` (SpriteSet ScriptableObject)\
\
You can also place your sprites under something like:\
- `Assets/Art/Sprites/`\
\
Then re-assign the Sprite fields in the inspector.\
\
---\
\
## Build (Android / Other)\
\
- File \uc0\u8594  Build Settings\
- Select platform (Android)\
- Add the main scene to \'93Scenes In Build\'94\
- Build / Run\
\
---\
\
## Notes\
\
- This project is shared as source code (Library folder excluded).\
- If you run into missing references, check Console and reassign missing assets in the inspector.\
}