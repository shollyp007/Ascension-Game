# Ascension: The Sonship — Project Handoff (for any Claude model, e.g. Fable 5.2)

Last updated: 17 Nov 2026. Owner: Olusola (Sola) Adeaga. Read this first, then work from the files it points to.

## 1. What the project is
- A Christian discipleship training game in the style of The Witcher (realistic look, conversations, challenges).
- Bible translation: **NKJV**. Thomas Nelson confirmed no written permission is needed for this use; stay within their quotation limits and always show the notice:
  "Scripture taken from the New King James Version. Copyright 1982 by Thomas Nelson. Used by permission. All rights reserved."
- Audience: general gamers (and church youth groups). Funding: not decided.
- Level 2 ("The Test of Faith") is also Sola's school final project for the course **Extended Reality (XR) Experience Design and Development**.

## 2. Where everything lives (Windows PC "hd-mobile")
| What | Path |
|---|---|
| Web prototypes, docs, voices (git repo shollyp007/Ascension-Game, public, NOT pushed — ask before pushing) | `C:\Users\oluso\Ascension-Game` |
| Original Chapter 1 voice recordings | `C:\Users\oluso\Documents\Ascension-Game\Chapter-1-Voices` |
| Unity VR project for Level 2 | `C:\Users\oluso\Ascension-Level2-VR` |
| Android test build | `C:\Users\oluso\Ascension-Level2-VR\Builds\Ascension-L2.apk` (+ `build_log.txt`) |
| Extra Unity project made by mistake (not used) | `C:\Users\oluso\My project` |

Key files in `Ascension-Game`:
- `Ascension-The-Sonship-Prototype-3.html` — Level 1 (Greyhaven), single offline file, Three.js, 66 voice clips embedded. This is the file sent to the professor.
- `Ascension-Prototype-3-3D.html` — Level 1 3D build.
- `Ascension-Level2-Test-of-Faith.html` — Level 2 web/WebXR prototype (desktop, WebXR headset, and phone "Cardboard" mode; phone mode needs an HTTPS host, which Sola deferred).

## 3. Level 1 — Greyhaven (web, done)
- Fully voiced 3D chapter: explore the village, use spiritual sight to discern a spirit's lie, answer with the right NKJV verse (golden arrow). Three encounters, Shield of Faith meter, journal.
- Ambience per location + synthesized sound effects. Sola asked: ambience at half volume, effects reduced by a quarter (done).
- Fixes done: Tobias's repeated last line trimmed; closing lines play automatically after the arrow (no Continue clicks); Elias line grammar fixed.

## 4. Level 2 — "The Test of Faith" (design)
Story: Mara (mentor) leads John (the player, a young preacher) out of the village into the desert, teaches **metanoia** (turning from fear to trust). A glowing plank appears; John steps on it; the desert becomes a raging sea; Mara walks on the water; John is afraid; the Light appears (the Light stands for Jesus; Mara is the guide, not the object of faith).
Core mechanic — **faith through gaze**:
- Eyes on the Light (within ~22° of view centre) → the water holds and you walk forward.
- Look away (lightning, side swells pull the eye) → you begin to sink (the sea rises; the camera never drops — comfort rule).
- Below the sinking point, looking back restores you. Past it (sink ≥ 0.55) only crying out "Lord, save me!" works (Matthew 14:30): look up and hold 1.5 s, or tap / trigger / Space.
- Rescue: Mara takes your hand, "O you of little faith, why did you doubt?" (Matt 14:31). End: "Peace, be still" (Mark 4:39), calm sea, journal with % eyes on the Light, number of cries, time. Verses: Matthew 14:29–31, Isaiah 26:3, Mark 4:39.
Comfort rules: no forced camera motion, sea rises instead of view dropping, waves damped near the player, big swells at the sides, slow player-started movement, fear vignette, playable seated.

## 5. Level 2 in Unity (current work)
- Engine: **Unity 6.3 LTS (6000.3.27f1)** — chosen over the 6.7 alpha Sola uses for coursework. Update 6000.3.28f1 is available (Hub security notice).
- Template URP 3D, build target **Android**, Google **Cardboard XR Plugin 1.36** (git `https://github.com/googlevr/cardboard-xr-plugin.git`), enabled for Android in XR Plug-in Management.
- Player settings: Company OlusolaAdeaga, Product "Ascension Test of Faith", package `com.olusolaadeaga.ascensionvr`, Landscape Left, IL2CPP ARM64, **min API 26** (Cardboard needs it), Activity entry point, Input System (new).
- Gradle templates for Cardboard in `Assets/Plugins/Android/` (AndroidX, appcompat, play-services-vision, material, protobuf-javalite).
- Code in `Assets/Ascension/`:
  - `Scripts/GazeController.cs` – centre-of-view raycast, dwell timer, reticle; editor testing with arrow keys / right-mouse drag; action = tap, left click, Space.
  - `Scripts/GazeTarget.cs` – tag objects ("mara", "plank").
  - `Scripts/Level2Sequence.cs` – the whole level script (Act I desert → plank → transform → storm → walk/sink/cry/rescue → calm → journal). Editor-only: **F** toggles 4× speed.
  - `Scripts/WaterSurface.cs` – procedural sea mesh, storm-scaled waves, calm near player, side swells, `levelOffset` for sinking.
  - `Scripts/StormController.cs` – one `storm` value (0–1) drives sky, fog, sun, ambient, rain, lightning bolts/flashes, thunder.
  - `Scripts/ProcAudio.cs` – all audio generated in code (rain, wind, thunder, heartbeat, rescue chime, peace chord).
  - `Scripts/CardboardStartup.cs` – Cardboard QR scan, gear/close buttons, recentre on long press.
  - `Scripts/DesertSequence.cs` – older Act-I-only test (unused by the main scene).
  - `Editor/BuildDesertScene.cs` – menu **Ascension → Build Level 2 Scene** rebuilds `Scenes/L2_TestOfFaith.unity` from code (materials in `Materials/`, volume profile, rain, the Light, sea, rig, Mara placeholder).
  - `Editor/BuildAndroid.cs` – menu **Ascension → Build Android APK** → `Builds/Ascension-L2.apk`, writes `Builds/build_log.txt`.
- Status: full level plays in the editor with 0 errors; Android APK built successfully (47.9 MB) but **not yet tested on a phone**. Journal backing card added but ending not re-watched since.
- Unity MCP: Unity's own MCP server (AI → Unity MCP, relay at `C:\Users\oluso\.unity\relay\relay_win.exe --mcp`) is running and Unity says Claude Desktop is "Configured", but the Claude desktop app has NOT loaded it (only Blender shows as a local MCP). Working method that works: edit C# files directly in the project folder, refresh Unity (Ctrl+R), run menu items. The "NoSubscription" console messages and the AI tab subscription prompt are Unity AI features and can be ignored.

## 6. Next steps (agreed / suggested) — see also section 9 (reactive VR vision)
1. Sola tests the APK in a Cardboard viewer; tune walk speed, storm brightness, cry-out comfort.
2. Replace placeholders (Mara capsule, the Light) with real models (Blender/Asset Store).
3. Record/voice Mara & John Level 2 lines (script lines exist in the web prototype as mara_l2_01..15, john_l2_01..03; Higgsfield was used for Level 1 voices).
4. HTTPS hosting for the web version (deferred), iOS build needs iOS Build Support + a Mac with Xcode.

## 7. Other deliverables already made (claude.ai artifacts, Sola's account)
- XR Final Project Playbook (10-slide storyboard deck): https://claude.ai/artifact/1CWjvxegN57HK7JBiPwuhY — PNGs: `XR-Final-Project-Playbook-10-slides-PNG.zip` (sent in chat).
- Level 2 web prototype artifact: https://claude.ai/artifact/4T7vNmuMMNntHUSDBLRD8W
- Unity + Cardboard plan: https://claude.ai/artifact/S1g92j1EBZMQz88n9KMhVH
- Progress report: https://claude.ai/code/artifact/a5d70ca6-5d91-4415-b1b8-cf035299b143
- Voice script: https://claude.ai/code/artifact/59efd75e-a8db-4dde-afa9-4474f8aa5e55

## 8. Working preferences
- Sola likes polished, production-ready results and short, plain updates.
- Don't push to GitHub or publish/host anything without asking.
- Sound: keep ambience and effects modest (he asked for lower levels before).

## 9. Sola's "reactive VR" vision for Level 2 (added 17 Nov 2026) — NEXT WORK
Sola wants Level 2 to feel reactive and embodied. Feasibility was reviewed; summary and agreed direction:

| Feature | Phone + Cardboard viewer | Standalone headset (Meta Quest 3/3S) |
|---|---|---|
| Look down and see the plank AND your own virtual legs/body | Yes (full-body avatar on the rig, legs placed procedurally) | Yes, legs follow real leaning/stepping |
| Physically step onto the plank | Only roughly (accelerometer "step bounce"), no foot position | Yes, 6DoF tracking moves you onto the plank |
| Mara says "look at your hands"; virtual hands match real hand movement | No reliable option (viewer covers camera) | Yes, built-in hand tracking (Unity OpenXR + XR Hands) |
| Realistic MetaHuman Mara | Possible but must be a low-LOD version | Better; still needs optimisation |
| John talks to Mara by voice | Yes | Yes |
| Reactive spatial sound (storm, heartbeat, voice) | Yes | Yes |
| Head shake from fear -> John falls -> game over -> Mara's "lesson of the day" speech | Yes (detect fast repeated yaw oscillation) | Yes |

Notes and decisions to carry forward:
- **Recommended target: Meta Quest 3/3S** if hands, legs and real stepping are central. Keep the phone/Cardboard build as a lighter version. Most code carries over (swap Cardboard for OpenXR + Meta/XR Hands; GazeController still works with the HMD camera). Headset NOT yet confirmed by Sola.
- **MetaHuman:** since June 2025 Epic allows MetaHumans in Unity. Create Mara in Unreal Engine (MetaHuman Creator now lives in the Unreal Editor), export to Unity, use lower LODs for mobile/standalone.
- **Voice conversation, two tiers:** (1) Guided: speech recognition of key phrases ("I'm afraid", "Lord, save me", etc.) -> scripted, recorded Mara replies. Works offline, theologically controlled. Preferred first. (2) Free conversation: speech-to-text -> AI (e.g. Claude API) in Mara's voice -> TTS. Needs internet, an API key/cost, and strict guardrails on what Mara says.
- **Head-shake fall:** require a clear, fast shake (e.g. 2+ quick left-right swings) to avoid false triggers from looking around. Use a fade (to dark/white), never a sudden camera drop (VR comfort). Story suggestion offered to Sola: the shake causes a fast sink; crying out "Lord, save me!" still saves you (as with Peter); only if he does not cry out does it end in a fall -> game over -> Mara's lesson speech. Sola's original ask: shake -> fall -> game over -> lesson speech. Confirm with him.
- **Suggested build order (offered, awaiting go-ahead):** start with what works on both devices: (a) virtual body + legs visible when looking down, (b) head-shake detection -> fall/game over -> Mara's lesson-of-the-day speech, (c) guided voice talk with Mara. Then hands and MetaHuman Mara once the headset is chosen.
- Sources: cgchannel.com/2025/06/you-can-now-sell-metahumans-or-use-them-in-unity-or-godot/ ; unrealengine.com State of Unreal 2025 news.

## 10. Reactive VR — first build done (17 Nov 2026, by Fable 5.2)
Built and tested in the Unity editor (Play mode, no errors). All added at runtime by `Level2Sequence.Start()`, so the scene file did not need rebuilding.
- `Scripts/PlayerBody.cs` — John's body from simple shapes (torso, legs, feet, arms, hands). Look down to see it. Legs step when the rig moves. `handsRaise` (0–1) lifts the hands into view. Colliders removed so gaze is never blocked. For a hand-tracking headset, drive `leftHand`/`rightHand` from tracked hands instead.
- New story beat after stepping on the plank: Mara: "Look down, John. Look at your hands." → hands rise when the player looks down → "These hands cannot hold you up. But they can reach for Him."
- `Scripts/HeadShakeDetector.cs` — on the camera; 4 fast left-right swings (≥8°, ≥70°/s, each ≤0.5 s) = fearful head shake. Armed from the start of the storm until the walk ends. Editor test key: **H**.
- Fall: `Level2Sequence.shakeMode` — **FallAtOnce** (default, Sola's original ask: shake → fall → GAME OVER → Mara's lesson) or **SinkFastThenFall** (fast sink, `mercySeconds` = 6 to cry out, else fall). Sola has not yet chosen between them. Fall uses fade-to-black + rising sea (no camera drop), splash sound, then calm sea, Mara's 8-line "lesson of the day" (Isaiah 26:3 quoted, NKJV notice on the end card), then "look at Mara / tap to try again" reloads the scene.
- `Scripts/VoiceInput.cs` — guided voice talk using Android's built-in SpeechRecognizer (no service, no cost). Phrases: "Lord, save me" / "help me" / "Jesus" = cry out; "yes/okay/ready" = step onto plank; during the walk "afraid/scared/can't/drown" → Mara: "Do not look at the waves. Look at Him."; "trust/believe/faith" → "Then walk, John. He is holding you."; "who/where" → "The Light is Jesus…". Editor test keys: **1** afraid, **2** trust, **3** Lord save me, **4** yes. Mara's replies are subtitles only (not voiced yet).
- `Editor/AndroidVoiceManifest.cs` — adds RECORD_AUDIO permission + speech-service `<queries>` to the Android manifest at build time. The app asks for the microphone at launch.
- `Editor/OpenLevel.cs` — menu **Ascension → Open Level 2 Scene**.
- NOT yet tested on a real phone: head-shake thresholds, speech recognition (may beep on each listen on Android 11 and older, may duck game audio), body look in stereo.
- Still to do from section 9: real hand tracking + real stepping (needs Quest decision), MetaHuman Mara (Unreal Engine 5.8 is installed on this PC), voiced Mara lines, optional free AI conversation.

## 11. Level 2 voices recorded (17 Nov 2026)
- All spoken lines are now voiced: 26 Mara clips (`mara_l2_01..26`) and 4 John clips (`john_l2_01..04`) in `Assets/Ascension/Resources/Voices/` (mp3).
- Made on Higgsfield with the SAME voices as Level 1 (found in his Higgsfield history): **Mara = preset "Celine"** (`57ccb351-84d7-54ba-afd4-26b566ca6023`), **John/player = preset "Desmond"** (`563f728c-e249-5a85-97ab-8461e8c09da6`), model `text2speech_v2`, variant `elevenlabs`, emotion tags in [brackets] at the start of each prompt. About 0.3 credits per clip.
- `Level2Sequence.VoiceClips` maps each subtitle line to its clip; `Say()` plays it (Mara's voice is positioned at Mara, John's is non-spatial) and `Line()` waits for the clip to finish. To change a line: regenerate the clip, replace the mp3 with the same name, and update the text in both places in `Level2Sequence.cs`.
- `Editor/VoiceDownloader.cs` (menu **Ascension → Download Level 2 Voices**) holds the clip URLs and re-downloads any missing clip. Claude's own sandboxes cannot reach Higgsfield's file servers (upload or download), so files move through Unity on the PC.
- Clips have not been listened to by Claude (it cannot hear audio); Sola should check them by ear.
- MetaHuman Mara: NOT started. No Unreal Engine MCP tools were visible to the Claude session on 17 Nov (only Blender showed as a local MCP server), although Unreal Editor 5.8 was running on the PC.

## 12. MetaHuman Mara in Level 2 — robes and idle (17 Nov 2026)
- MetaHumans MH_Mara / MH_John (made in Unreal Engine 5.8, project `Documents/Unreal Projects/Ascension`) live in `Assets/Ascension/Characters/{Mara,John}/MH_{Name}.prefab`.
- **Mara is now in the level**: the capsule/sphere placeholder is replaced by the MH_Mara prefab under the `Mara` object (invisible CapsuleCollider kept on `Mara` for gaze). `BuildDesertScene.AddMaraModel()` does the same on a scene rebuild (falls back to the old shapes if the prefab is missing).
- `Editor/RobeBuilder.cs` — menu **Ascension → Build Character Robes**: generates a floor-length robe with sleeves, sash and hem trim for both characters (and a headscarf/veil for Mara), fitted around the real body mesh and skinned to the bones. Meshes: `Characters/{Name}/Meshes/SM_{Name}_Robe.asset` (+ `SM_Mara_Headscarf.asset`); materials `M_{Name}_Robe/RobeTrim/Headscarf` (URP Lit, double-sided, procedural linen texture `Characters/T_Linen_Weave.png`). Colours are in the `Styles` table at the top. Re-run after re-exporting a character.
- `Scripts/HumanoidIdle.cs` (on each prefab root): procedural idle with no animation clips — lowers the arms out of the A-pose, breathing, weight-shift sway, head turns to the camera, nods and a right-hand gesture while the AudioSource on Mara speaks. `PreviewPose()` poses it in edit mode.
- Triangles at LOD0: Mara 25.5k (robe 2.5k, headscarf 0.9k), John 24.8k — under the 30k budget. Quality level "Mobile" uses 2-bone skinning; robes still deform acceptably.
- Not done: John's first-person body still uses `PlayerBody.cs` shapes; faces are still the default MetaHuman face; no Mecanim animation clips (walk etc.). Unreal side got wardrobe tools (`MetaHumanTools.set_wardrobe_item` …) for Epic's T-shirt/shorts base layer and hair, but they need an Unreal editor restart to load and are untested.

## 13. Fear creatures — Dragon and Pterosaur (18 Nov 2026)
- Source: two Meshy AI models Sola made. Originals (Dragon 940k tris + 8K texture; Pterosaur 20k tris + 4K texture) moved OUT of Assets to `SourceArt/Creatures/{Dragon,Dinosaur}` so Unity doesn't import them.
- Optimised in Blender (bpy in Claude's cloud workspace): Dragon decimated to 18k tris, Pterosaur kept at 20k; textures 1024. Saved to `Assets/Ascension/Creatures/{Dragon,Pterosaur}/` (`{Name}.fbx`, `T_{Name}_BaseColor/Normal/Roughness/Metallic.png`). Each FBX has empties `Mouth`, `Back`, `Head` used to orient the model (no skeleton in either model).
- `Editor/CreatureSetup.cs` — menu **Ascension → Build Creature Prefabs** (also runs automatically once): mesh readable, URP materials (double-sided), additive fire material `M_FireBreath`, prefabs in `Resources/Creatures/{Dragon,Pterosaur}.prefab`. Dragon wingspan 8 m, Pterosaur 6.5 m.
- `Scripts/FlyingCreature.cs` — orients/scales the model, flaps wings by bending the mesh in code, flight: swoop in from the side (roar) → hover ~12 m to the side of John facing him → breathes fire (particles + flickering orange light + sound) aimed to rush past ~2.4 m to John's side and below eye level (never through the view) → banks away and despawns.
- `Level2Sequence.Walk()`: Dragon from the right at 22% of the walk; Pterosaur from the left ≥15 s later (at 48% or after 26 s). ~5.5 s after each arrives Mara calls (voiced, mara_l2_27): "Do not look at them, John! Keep your eyes on the Light!" Looking at a creature takes the eyes off the Light, so it drives sinking via the existing focus rule. Creatures leave at the end of the walk or if John falls. Editor test key: **C** = send next creature now.
- Sounds made on Higgsfield (Mirelo SFX): `Resources/SFX/dragon_roar`, `pterosaur_screech`, `fire_breath`, `wing_flaps`, plus the new Mara line. Downloaded by **Ascension → Download Level 2 Voices and Sounds** (runs automatically for missing files).
- Status (17 Nov, evening): compiled and tested in Play mode with no errors — both creatures fly in, flap, breathe fire past John with an orange glow, Mara warns, then they leave. APK rebuilt (58 MB) with MetaHuman Mara, voices and creatures. Not yet tested on a phone.

- 17 Nov (late): Sola chose **SinkFastThenFall** — a fearful head shake makes John sink fast and he has 6 s (`mercySeconds`) to cry out "Lord, save me!"; Mara rescues him if he does, otherwise he falls (game over + lesson). The shake detector is now armed only during the walk on water, and is ignored while Mara is rescuing him. Tested in Play mode; APK rebuilt.

- 17 Nov (late): **Windows PC version** — menu **Ascension → Build Windows (PC) Version** builds `Builds/Windows/AscensionL2.exe` (no VR: arrow keys / right-mouse to look; test keys F, H, C, 1-4 and Space also work in the PC build), then switches the project back to Android. CardboardStartup now only calls Cardboard on Android/iOS. Copy the whole `Builds/Windows` folder to share it, not just the .exe.

- 17 Nov (late): **PC build black screen fixed** — Player.log showed URP Render Graph errors from the Screen Space Ambient Occlusion feature (its shaders were stripped). SSAO is now turned off in `Assets/Settings/PC_Renderer.asset`. **Creatures made easier to see:** they now come out of the storm AHEAD of John (inside his view while he watches the Light), hover closer (6.5 m to the side, 12 m ahead, 2.6 m up) for 7 s with two fire bursts, have a warm key light, and a faint self-glow (emission from their own texture). PC build and APK rebuilt.

## 14. Level 1 full version (decided 23 Nov 2026)
- Sola chose: **Unreal Engine 5.8**, **PC third person** (Witcher-style), plus a **cinematic story** (opening cinematic + chapter title, closing scene leading into Level 2). Level 2 stays the Unity VR chapter.
- Full build brief for the Claude inside Unreal: `C:\Users\oluso\Ascension-Game\Documentation\LEVEL1_UNREAL_BRIEF.md` (copy in the Unreal project root). Six milestones (grey-box → Elias encounter → Lydia & Tobias → art and life → cinematics → menus and Windows build). Progress notes go to `Documentation\LEVEL1_PROGRESS.md`.
- Content source of truth: the `PEOPLE` array in `Ascension-The-Sonship-Prototype-3.html` + the 66 clips in `voices\`. Voice cast: Narrator Arthur, Mara Celine, John Desmond, Elias Holden, Lydia Ginger, Tobias Fraser, spirits Giselle/Annie/Kaia.
- 9 new cinematic voice clips were generated on Higgsfield (URLs in the brief, section 5).

## 15. Level 2 Unity: PC playability and detail pass (29 Nov 2026)
- Sola said the Unity level was "not detailed" and he did not know how to move. Added:
  - `Scripts/GameHUD.cs`: on-screen UI for computer play only (hidden in a VR viewer): title screen with how-to-play (plays `Voices/narr_ch2_title`, "Chapter Two. The Test of Faith."), objective line, subtitles with speaker name, key prompts (Level2Sequence.PcHint maps phone prompts to PC keys), hold bar, crosshair, Faith meter + walk progress, big cards for Game Over / Lesson / Journal, Tab/Esc pause with all controls, Q quits. Mouse look is always on after the title (cursor locked); in the editor press Esc to free the mouse before clicking Stop.
  - `Scripts/DesertDressing.cs`: runtime-built rippled sand, dunes (valley kept open toward the town), rocks, dry scrub, two mountain rings, distant Greyhaven with chapel, cross, palms and lit windows behind the player, footprints of John and Mara, blowing sand, wooden-plank texture. It flattens with the flood (Flood(k)).
  - `Scripts/SeaDetail.cs`: dark sea, ripple normal map, spray and foam; sky reflection off in the storm, on when calm.
  - StormController: thin soft rain streaks. PlayerBody: jointed fingers, tunic skirt, rope belt, sandals.
  - Level2Sequence: objectives, plank step accepts Space when looking down, play-again prompt after the journal.
- Midterm slides (9 slides, Slides artifact "Ascension Midterm Presentation"): https://claude.ai/artifact/YXQ1dykyqZgV5JYVQDLt5w

## 16. Creatures and ocean pass (29 Nov 2026)
- Dragon.fbx re-exported with a painted lower-jaw (vertex colour R) and empties JawHinge/JawAxis/JawOpen/Snout/SnoutFwd; Pterosaur.fbx got Snout/SnoutFwd (its beak is modelled open). Originals backed up in SourceArt/Creatures/backup_2026-11-29. Blender scripts: cloud scratchpad jaw/add_jaw.py, add_snout.py.
- FlyingCreature: jaw opens to roar and wider to breathe; mouth glows first; fire starts at the Snout in layers (core jet, rolling flames with torn-edge texture, smoke, sparks); the head rears toward the target.
- Ocean: `Shaders/Ocean.shader` (URP: Fresnel sky reflection, crest light, sun glint, two ripple layers, crest foam, lightning) via `Resources/Materials/M_Ocean.mat`; WaterSurface now uses Gerstner waves and writes foam/height into vertex colours.
- Test key V (hold): turn the view to watch the current creature.
- Known limit: the Meshy dragon is a single static pose with uneven wings; a rigged, animated dragon asset would look far more real.

## 17. Final project (1 Dec 2026)
- Final pitch deck (13 slides, Slides artifact "Ascension Final Pitch"): https://claude.ai/artifact/6SY838Ew9R6C7RZzAwYkTF. Recording guide (Docs): https://claude.ai/artifact/HgRyfxioSAupmVM9P8gmPT.
- Part B additions in Unity: K toggles on-screen feature labels for the demo video; title has a clickable BEGIN button; journal has a "Read Matthew 14:22-33 (NKJV)" link button (Bible Gateway). These were syntax-checked but NOT yet compiled in Unity (PC was locked) — open Unity and check the Console first.

## 18. Who the characters stand for (stated by Sola, 1 Dec 2026)
- The Light stands for Jesus. **Mara is the Counsellor and stands for the Holy Spirit** (the Helper, John 14:26); she teaches John and points him to the Light. The primary user persona is **John** (the player becomes John).


## 19. Rigged creatures from Codex (2 Dec 2026)
- Source: `~/Documents/Unreal Projects/Ascension/DragonShot/Dragon Flight.blend` and `DinosaurShot/Pterosaur Flight.blend` (Codex rig + flight/fire animation).
- Converted for Unity (cloud Blender): scene extras and root motion removed; dragon skin decimated 470k -> 23.5k verts (pterosaur kept at 10k);
  textures 2K; one take per FBX: frames 1-30/31 = seamless wingbeat loop "Fly", 40-41 = "JawOpen" pose (dragon: upper jaw lifts 30 deg; pterosaur: lower jaw drops 28 deg).
  Empties Snout/SnoutFwd ride the head bone; Mouth/Back give body orientation.
- Copies: `SourceArt/Creatures/rigged_2026-12-01/`. Old static versions + old scripts/prefabs: `SourceArt/Creatures/backup_2026-12-01_prerig/`.
- `CreatureSetup` imports them as Legacy animation and splits the clips. `FlyingCreature` detects a SkinnedMeshRenderer: plays "Fly" (speed from flapSpeed/flapAmount),
  layers "JawOpen" on the jaw bone (weight = jaw open amount), and emits fire from an unscaled "Fire Origin" that follows the snout (bone scale broke particles).
  The old vertex-bending path is still there for static meshes.
- New editor/PC test key **B**: a creature (dragon, then pterosaur) hovers in front of John and breathes fire twice; good for the demo video.


## 20. Full-body interaction on PC (8 Dec 2026)
- Lecturer asked for more human-to-game interaction. Demo hardware: PC + webcam.
- Scripts/BodyTracker.cs: WebCamTexture + BlazePose (Resources/BodyTracking/*.onnx + anchors csv; BlazeUtils.cs and Resources/ComputeShaders/ImageTransform.compute from Unity's Inference Engine sample; com.unity.ai.inference 2.6.1, GPUCompute). Gestures: Stepping/Steps, ShieldUp, Lean, Reaching, Praying, nod/shake. Mirror view bottom-right; W hide, J next camera; skips virtual cameras (this PC: NDI x4, vMix x8, OBS; the real one is "FHD Webcam"). Writes webcams.txt to persistentDataPath. Testing aid: persistentDataPath/pose_test.jpg replaces the webcam (now renamed .off).
- BreathSensor.cs (microphone, steady breath out) and PcSpeech.cs (Windows KeywordRecognizer -> VoiceInput.Push).
- Level2Sequence: Pray() before the plank (P), nod = step (4), walk only while walking in place (when a body is tracked), fire -> shield (S) / lean dodge / burn (orange vignette + sinking), reach = cry out, webcam head shake when afraid = fall path, BreatheCalm() before "Peace, be still" (E); journal shows steps and fire blocked.
- New Mara lines voiced on Higgsfield (Celine, ElevenLabs): mara_l2_28 pray, 29 Amen, 30 breathe after rescue, 31 breathe at the end.


## 21. Polish pass: deep sea, guidance, creatures, Meshy John (9 Dec 2026)
Asked by Sola: creatures looked stiff, the ocean "lost the deep" (it read as pale sand), creatures came too late,
stepping onto the plank and walking on the water were not clear, and his new Meshy characters should replace the old ones.
- **Deep sea:** `Ocean.shader` darker deep/crest colours and a gentler Fresnel (0.02 + 0.5·(1−N·V)^5, was a near-mirror that
  reflected the bright sky as a pale plain); `SeaDetail` darker storm sky colour and a wide dark "Deep Sea Horizon" plane under
  the moving wave patch (no environment reflections) so past the waves you always see deep water.
- **Creatures come early:** the Dragon ~6 s into the walk (or 8% progress), the Pterosaur 13 s after it, whatever the progress
  (also fixes QA B2: the Pterosaur was skipped on a perfect run).
- **Creature animation re-done in Blender** (`/SourceArt` backups in `SourceArt/Creatures/backup_2026-12-09_preanim`): a procedural,
  phase-lagged wingbeat (shoulder → forewing → hand → tip, fast downstroke, the hand folds on the upstroke), body bob and pitch,
  neck counter-motion, travelling tail wave, trailing legs. The Dragon's left wing (modelled swept back) is brought to mirror the
  right one. Fly loops are frames 1–31 (Dragon) and 1–32 (Pterosaur), JawOpen 40–41 as before (`CreatureSetup`).
- **Plank guidance:** a bobbing golden arrow points down at the plank with glowing footprints and a pulsing ring; objective
  "Step onto the plank: walk forward onto the glowing footprints"; **W** (or Enter) steps on, as do nod / look-and-hold / SPACE.
- **Walking on the water:** on a computer you now **hold W** to walk (or walk in place with the webcam); the phone still walks
  while you look at the Light. A trail of soft golden lights floats on the waves from John's feet to Mara and on to the Light.
  Objective "Walk on the water to Mara and the Light". The webcam-view toggle moved from W to **O**.
- **Meshy John** (Sola's rigged African American John from Meshy AI, in Downloads/John_Meshy): Blender added a `MouthOpen`
  shape key (lower jaw rotates ~10° about the jaw hinge), textures reduced to 2K, exported with the 32-frame in-place walk →
  `Characters/John/John.fbx`; **Ascension → Set Up Meshy John** makes `Resources/Characters/John.prefab` (Legacy "Walk").
  `PlayerBody` uses it when present (primitives otherwise): head and neck hidden for first person, walk clip while moving,
  arms hang naturally at rest, two-bone IK raises the real hands for "look at your hands" (palms turning), jaw follows John's voice.
- **Mara (MetaHuman):** `HumanoidIdle` now opens `FACIAL_C_Jaw` with her voice (lip-sync) and walks with procedural steps
  (leg swing, knee lift, arm swing, hip turn) whenever she moves instead of gliding. A Meshy Mara was NOT found in Downloads
  (only John and an October horse .glb); when Sola provides it, repeat the John steps for her.
