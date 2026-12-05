# BECOME AN IDOL — Kinect K-pop Dance Game

A Unity game in which the player becomes a K-pop idol trainee. A short visual-novel story leads into an audition, where the player dances to **RESCENE – "Pretty Girl"** in front of a **Kinect** sensor. Each pose is judged from the player's skeleton (PERFECT / GOOD / MISS). The score decides between a good and a bad ending.

Team project — 26sw Team 1.

## Features

- **Story mode**: visual-novel dialogue with characters, backgrounds, cutscenes, choices, SKIP, and good/bad endings. Story text lives in `Assets/DanceGame/Story/*.txt`.
- **Dance gameplay**:
  - A 19-step choreography built from 12 poses, synchronised to the song.
  - A Sara reference image shows each pose; the player's skeleton is drawn beside her as a mirror view.
  - Hold-based pose judging, plus score, PERFECT/GOOD/MISS counters and a results screen.
- **Kinect input**: a separate `KinectBridge` program reads the Kinect v1 skeleton and sends 20 joints to Unity over UDP (`127.0.0.1:39501`).
- **UI**:
  - Main menu and a settings modal (volume, Korean/English).
  - Full Korean/English localization (`Assets/DanceGame/Resources/Localization/UIStrings.txt`).
  - Background music outside the dance.

## Technologies

| Item | Version / details |
|---|---|
| Unity | **6000.6.8f1** (Unity 6.6) — see `ProjectSettings/ProjectVersion.txt` |
| Render pipeline | Universal Render Pipeline 17.6 |
| UI | uGUI 2.6 + TextMeshPro (Gothic A1 font for Hangul) |
| Input | Input System 1.20.1 (mouse/keyboard for menus) |
| Motion sensor | **Kinect for Windows v1 / Kinect for Xbox 360** |
| Kinect SDK | **Kinect for Windows SDK v1.8** |
| KinectBridge | C# console app, .NET Framework 4.8, x64, built with Visual Studio |

## Requirements

- Windows 10/11 (64-bit).
- Unity Hub with Unity **6000.6.8f1**.
- **Kinect for Windows SDK v1.8** installed (driver plus `C:\Program Files\Microsoft SDKs\Kinect\v1.8\Assemblies\Microsoft.Kinect.dll`).
- A Kinect v1 sensor with its power adapter, connected over USB 2.0.
- Visual Studio 2019 or newer with the ".NET desktop development" workload, to build KinectBridge.

The game can be started and the story played without a Kinect. Poses are only scored when KinectBridge is sending skeleton data.

## Setup

1. Clone the repository.
   ```
   git clone https://github.com/userlsh111-sys/26swTeam1.git
   ```
2. In Unity Hub, choose **Add → Add project from disk**, select the cloned folder, and open it with Unity **6000.6.8f1**. The first import rebuilds the `Library` folder and takes a few minutes.
3. Open the scene `Assets/Scenes/SampleScene.unity`.
4. Build KinectBridge (one time):
   - Open `KinectBridge/KinectBridge.csproj` in Visual Studio.
   - Build with configuration **Debug | x64**. The output is `KinectBridge/bin/Debug/KinectBridge.exe`.
   - `bin/` and `obj/` are ignored by git, so every developer builds it locally.

## Running

1. Plug in the Kinect and wait until Windows recognises it.
2. Start `KinectBridge.exe`. It should print `Kinect connected. Sending 20 joints to Unity.` and, while you stand in view, `tracked joints: 20/20`.
3. In Unity, press **Play**, then **START** → story (click to advance, or **SKIP**) → dance.
4. Stand about 2–2.5 m from the sensor with your whole body visible. Copy Sara like a mirror: her arm on the left of the picture is your **left** arm.
   - The HOLD bar fills while your pose matches.
   - Each pose has to be held for 0.2–0.6 s.

Run only one program that sends to port 39501 at a time.

## Project structure

```
Assets/
  DanceGame/
    Art/            backgrounds, characters, cutscenes, dance poses, UI elements, logo
    Fonts/          Gothic A1 (TMP SDF assets)
    Resources/Localization/UIStrings.txt   Korean/English UI strings
    Scripts/
      Kinect/       KinectInput (UDP receiver), skeletonTest (skeleton overlay)
      Gameplay/     GameFlow, PoseDefinition, PoseEvaluator, PoseJudge, AuditionFlow, HandTouchGate
      UI/           HUD, results, settings, menus (+ Editor/ builder tools)
      Story/        visual-novel engine (StoryDirector, StoryScript, StoryFlow, EndingUI)
      Localization/ Localization, LocalizedText, GameSettings
      Audio/        BackgroundMusic
    Songs/          songSrc.mp3 (Pretty Girl), BGM_ColorfulFlowers.mp3
    Story/          Intro / GoodEnding / BadEnding scripts
  Plugins/          Microsoft.Kinect.dll (Kinect SDK v1.8 assembly)
  Scenes/SampleScene.unity
KinectBridge/       Kinect -> Unity UDP bridge (C#, .NET Framework 4.8)
```

### Editor tools

Menu **BECOME AN IDOL** in the Unity editor:

- **Build Dance Choreography**: rebuilds the 19-step, music-synced choreography and the Sara pose image.
- **Build Gameplay HUD**, **Build Story UI**, **Build Settings + Localization**, **Build Background Music**: (re)build the matching UI parts in the scene.
- **Apply Art Pack**, **Apply UI Pack**: apply the art and UI resources.

The tools only change their own UI objects. Save the scene afterwards.

### Useful Inspector settings

On the scene object **GameObject**:

- `Kinect Input → Mirror`:
  - Off = mirror view, as confirmed with the real sensor.
  - This one setting flips the skeleton drawing and the pose judging together.
- `Skeleton Test → Dance View Scale / Offset X`: size and position of the player skeleton during the dance. This only changes the drawing.
- `Game Flow → Sync To Music`: when on, the song timeline drives the pose timing.

## Credits

- Concept by Dana, backend plots by Lee, frontend plots by Dana. Coding was supported by GPT6 Astra and Claude.
- Background music: "Colorful Flowers" by Tokyo Music Walker (via chosic.com), Creative Commons Attribution (CC BY). Check the track page for the exact attribution terms.
- Dance song: RESCENE – "Pretty Girl". Used for this non-commercial team project only.

### Original notes (원본 메모)

1. Kinect-Unity 간 연동을 위해 프로젝트 내 KinectBridge 실행 요망
2. Concept by Dana, Backend plots by Lee, Frontend plots by Dana, codings were supported by GPT6 Astra and Claude.
