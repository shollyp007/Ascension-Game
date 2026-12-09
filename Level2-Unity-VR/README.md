# Ascension: The Sonship — Level 2 "The Test of Faith"

A phone-VR discipleship game. You step into Peter's walk on the water (Matthew 14:22–33).
**Your gaze is the controller:** keep the Light (Jesus) in the centre of your view and you walk on the sea.
Look away at the storm or the creatures and you begin to sink. Cry out "Lord, save me!" and Mara, the
Counsellor, who stands for the Holy Spirit (John 14:26), lifts you up.

Built in **Unity 6.3 LTS (6000.3.27f1)** with URP, Google Cardboard XR and the Input System.
Runs on **Android in a Cardboard-style viewer** and on **Windows PC** (mouse look).

> Final project for an XR design and development course, December 2026.
> Level 1, "Greyhaven", is built separately in Unreal Engine 5 with MetaHuman characters.

## Download and play

Builds are in the [`Release/`](Release/) folder (download each file with the "Download raw file" button):

| Platform | File | How to run |
| --- | --- | --- |
| Android (Cardboard VR) | `Ascension-L2.apk` | Install on an Android 8.0+ phone (allow "install unknown apps"), put the phone in a Cardboard-style viewer |
| Windows PC | `AscensionL2-Windows.zip` | Unzip and run `AscensionL2.exe` |

### Controls

| Action | Phone VR | PC |
| --- | --- | --- |
| Look | Turn your head | Mouse (or arrow keys) |
| Act / select | Look at a target and hold (dwell), or tap the screen | Space or left click |
| Step onto the plank | Look down at the glowing footprints and hold | W (or Space while looking down) |
| Walk on the water to Mara | Keep the Light in view (you walk by yourself) | Hold W, eyes on the Light (golden lights on the water show the way) |
| Cry out "Lord, save me!" | Say it out loud | Press Space |
| Pause / controls | — | Tab or Esc (Q quits from pause) |
| Feature labels for the demo | — | K |

Test keys (editor and PC build): **F** 4× speed · **C** send the next creature · hold **V** turn toward the creature · **B** creature showcase (hovers and breathes fire).

## Full-body interaction (PC + webcam)

On a computer with a webcam, the player's own body drives the game. Google's **BlazePose** model runs inside Unity
(Inference Engine, on the GPU) and tracks 33 points on the body every frame; a small mirror view in the corner
shows what the camera sees (O hides it, J switches camera; virtual cameras such as OBS, vMix and NDI are skipped).

| You do this | In the game | Keyboard stand-in |
| --- | --- | --- |
| Fold your hands in front of your chest | John prays before the first step; the plank appears | P |
| Nod your head | "Yes": John steps onto the plank; Mara answers | W / 4 |
| Walk in place (knees, or arms if your legs are out of view) | John walks on the water toward the Light | hold W |
| Raise both arms | The golden shield of faith blocks the dragon's fire | hold S |
| Lean your body left or right | John dodges the flames | none |
| Reach one arm up high | John takes His hand when sinking | Space |
| Shake your head in fear | John sinks fast, then falls | H |
| Say "Lord, save me!" | Windows speech recognition: John cries out and is lifted | Space |
| Breathe out slowly into the microphone | The storm calms ("Peace, be still") | hold E |

The journal at the end counts the steps you walked and the fire your shield blocked.

## Features

| Feature | Type | Where it happens |
| --- | --- | --- |
| Gaze-driven movement toward a target | Basic | Walking to the Light |
| Speed changes with focus | Basic | Faster when eyes stay on the Light |
| Hide/show and scale | Basic | The plank appears and grows |
| Spatial audio | Basic | Mara's voice, rain, thunder, heartbeat |
| Timed trigger (6 s) | Basic | Sinking: cry out or fall |
| Animation and chase | Basic | Rigged dragon and pterosaur fly at you, jaws open, breathe fire |
| UI button and web link | Basic | BEGIN button; read the passage on Bible Gateway |
| Real-time lighting change | Advanced | Sunset to storm, lightning, firelight |
| Speech recognition | Advanced | Mara answers what you say (Android and Windows) |
| Webcam body tracking (BlazePose AI) | Advanced | Pray, walk in place, shield, dodge, reach, nod/shake |
| Microphone breath sensing | Advanced | Breathe out slowly to calm the storm |
| Scene transition | Advanced | The desert floods into the sea |

## Project structure

```
Assets/Ascension/
  Scenes/      L2_TestOfFaith.unity (the level)
  Scripts/     Level2Sequence (story flow), GazeController, GameHUD, VoiceInput,
               WaterSurface + SeaDetail (Gerstner-wave ocean), StormController,
               FlyingCreature (rigged creatures, jaw, fire), DesertDressing, PlayerBody
  Shaders/     Ocean.shader (URP: Fresnel, sky reflection, crest foam)
  Editor/      One-click menus: Ascension > Build Level 2 Scene, Build Creature Prefabs,
               Build Android APK, Build Windows (PC) Version, Download Voices and Sounds
  Creatures/   Dragon and Pterosaur (rigged FBX + textures)
  Resources/   Voices, sound effects, materials, prefabs
ASCENSION_HANDOFF.md   Development log: decisions, file map, what was done and when
```

## Build from source

1. Install Unity **6000.3.27f1** with Android Build Support (OpenJDK, SDK/NDK) and Windows Build Support (IL2CPP optional).
2. In Unity Hub, add the `Level2-Unity-VR` folder as a project. First import takes several minutes.
3. Menu **Ascension > Open Level 2 Scene**, then press Play (PC controls above).
4. Menu **Ascension > Build Android APK** or **Ascension > Build Windows (PC) Version**. Output goes to `Builds/`.

Android settings: package `com.olusolaadeaga.ascensionvr`, IL2CPP ARM64, min API 26, landscape left.

## Credits and disclosures

- Design, direction and story: Olusola (Sola) Adeaga.
- Code written with AI assistance (Anthropic Claude). Character voices and key art generated with Higgsfield.
  Creature models generated with Meshy AI, then rigged and animated with OpenAI Codex in Blender.
- Google Cardboard XR Plugin for Unity (Apache 2.0).
- BlazePose models by Google (MediaPipe, Apache 2.0), run with Unity's Inference Engine sample code (Unity-Technologies/inference-engine-samples).
- Scripture taken from the New King James Version®. Copyright © 1982 by Thomas Nelson. Used by permission. All rights reserved.

## Licence

© 2026 Olusola Adeaga. All rights reserved. The source is public for review and assessment;
please ask before reusing code, art or audio.
