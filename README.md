# Dasceq_Aryan51103: Quest 3 shape-sorting task (Unity + Meta XR)

A small VR task for Meta Quest 3. The player picks three shapes up off a table and places each one in its
matching socket on a plinth. A correct placement snaps in and turns green. A wrong one is rejected with a
message and flies home. When all three are placed, the door opens. A wall dashboard shows the objects
remaining and a timer, and a wrist menu offers reset, restart and a hand-visual toggle.

## Versions

| | |
|---|---|
| Unity | **6000.7.0f1** |
| Meta XR SDK | **com.meta.xr.sdk.all 210.0.0** (core / interaction / interaction.ovr / haptics / platform 210.0.0) |
| URP | 17.7.0 |
| OpenXR plug-in | 1.19.0 · XR Plug-in Management 6.0.0 |
| Input System | 6.7.0 (active input handling: Input System only) |
| Meta XR Simulator | standalone app; v207.1 installed (v210 recommended) |
| Target device | Meta Quest 3 |

## Opening the project

1. Unity Hub › **Add** › select this folder › open with **6000.7.0f1**, with **Android Build Support**
   (OpenJDK + SDK/NDK) installed.
2. On the first open, the editor scripts in `Assets/Editor/VRSetup/` configure the project and build
   `Assets/Scenes/Main.unity` **automatically**. You don't need a menu item. Watch the Console for `[VRSetup]`
   lines. The setup pauses once while TMP Essentials import, then continues on its own.
3. Read `Assets/Editor/SETUP-REPORT.md` (generated), then work through `Assets/Editor/MANUAL-STEPS.md`.
4. Press **Play**. The Play Mode OpenXR runtime is set to the **Meta XR Simulator** each time the
   editor starts.

Each setup step runs exactly once per project path (EditorPrefs flags). To rebuild everything, call
`VRAssessment.EditorSetup.VRProjectSetup.ResetSetupFlags()`. To rebuild one step, call
`VRProjectSetup.ResetStep("MainScene")` (any step id from `VRProjectSetup.cs`).

### Folder map

| Path | What |
|---|---|
| `Assets/Editor/VRSetup/` | Run-once editor setup (settings, URP, XR, prefabs, scene) |
| `Assets/Editor/MANUAL-STEPS.md` | What could not be done in code |
| `Assets/Scripts/` | Gameplay (`VRAssessment.Core/Interaction/Gameplay/UI/Feedback`), see `README-wiring.md` |
| `Assets/Scenes/Main.unity` | The scene (Build Settings index 0) |
| `Assets/Prefabs/` | `Shape_*`, `Socket_*` |
| `Assets/Materials/` | Floor, Wall, Table, Door, Plinth, ShapeBase, ShapeHighlight, ShapeCorrect, SocketGhost |
| `Assets/Animations/` | `Door_Closed.anim`, `Door_Open.anim`, `Door.controller` (trigger `Open`) |

## Android build settings (applied by the setup)

| Setting | Value |
|---|---|
| Architecture | ARM64 only |
| Scripting backend | IL2CPP |
| Minimum API | 32 |
| Target API | **34** (Meta's project-setup rule for Meta Quest Store uploads) |
| Graphics APIs | Vulkan only |
| Colour space | Linear |
| Static batching | Off · Multithreaded rendering: On |
| XR | OpenXR, Initialize on Startup, Meta XR feature group, Meta Quest Support, Single Pass Instanced |
| Interaction profiles | Meta Quest Touch Plus Controller Profile, Hand Interaction Profile (only) |
| Quality level used | `Mobile` → `Mobile_RPAsset` |

## Building and sideloading the APK

### One-time headset setup
1. In the Meta Horizon phone app, turn on **Developer Mode** for the headset. This needs a developer
   account and organisation.
2. Connect the Quest 3 over USB-C. In the headset, accept **Allow USB debugging** (tick *Always allow*).
3. Check the connection:
   ```
   "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe" devices
   ```
   The headset should be listed as `device`, not `unauthorized`.

### Build
1. `File › Build Profiles` › **Android** › **Switch Platform** (first time only; reimports assets).
2. Make sure `Scenes/Main` is ticked at index 0.
3. Either:
   - **Build And Run** with the headset selected under *Run Device*, which builds, installs and launches. Or:
   - **Build**, which produces e.g. `Builds/Dasceq_Aryan51103.apk`.

### Sideload a built APK
```
adb install -r Builds\Dasceq_Aryan51103.apk
```
In the headset, the app is under **Library › Unknown Sources**. Meta Quest Developer Hub
(drag the APK onto the device) works too.

### Logs from the device
```
adb logcat -s Unity
```

## Feature checklist

I didn't have the assessment's own numbering, so requirements are numbered here (R1…) in the order of
the task brief. Map them to the assessment's numbers as needed.

| # | Requirement | Where it lives | Status |
|---|---|---|---|
| R1 | Quest 3 project on Unity 6, Meta XR SDK, OpenXR | `Packages/manifest.json`, `ProjectConfigSteps.cs` | Done |
| R2 | Windows: Vulkan first, Auto off; OpenXR + Meta XR group; 2 interaction profiles; SPI; simulator runtime | `ProjectConfigSteps.cs`, `SimulatorActivation.cs` | Done |
| R3 | Android: ARM64, IL2CPP, API 32/34, Vulkan only, same XR config | `ProjectConfigSteps.cs` | Done |
| R4 | Linear, static batching off, MT rendering on | `ProjectConfigSteps.ApplyPlayerSettings` | Done |
| R5 | URP: HDR off, MSAA 4x, scale 1, no upscaler, shadows 15 m/1 cascade/hard, no bloom/vignette/motion blur, no PP, tile-only off | `RenderingSteps.cs` | Done |
| R6 | RP asset in Graphics + every quality level; Android level = mobile asset | `RenderingSteps.ApplyGraphicsAndQuality` | Done |
| R7 | Realtime lighting only, one directional light, hard shadows | `SceneBuilder.BuildLighting` | Done |
| R8 | Room (6×6, 3 walls, ceiling, hinged door, table 0.75 m, plinth + PlacementZone trigger, instruction board) | `SceneBuilder` | Done |
| R9 | Meta camera rig from prefab (by name), Floor Level, no dynamic resolution, Quest 3, CenterEye camera settings, exactly one rig / OVRManager | `SceneBuilder.BuildRig` | Done |
| R10 | Hands + controllers can grab (Interaction SDK rig) | `OVRComprehensiveInteractionRig` under the camera rig | Done |
| R11 | Grabbable shapes (cube, sphere, cylinder) with physics | `Shape_*` prefabs, `ShapeObject` | Done |
| R12 | Hand grab poses (×6) | `Shape_*` › `HandGrabPoses` | **Manual**, see MANUAL-STEPS §1 |
| R13 | Sockets: snap correct shape, green, lock; reject wrong shape with message | `ShapeSocket` | Done |
| R14 | Return to origin when dropped outside the placement zone | `ReturnToOrigin` | Done |
| R15 | Hover highlight + audio/haptic feedback | `HighlightOnHover`, `FeedbackService`, `HapticsPlayer` | Done (clips: **manual**, §2–3) |
| R16 | Task completion: door opens (Animator trigger `Open`), "Task Completed", completion cue | `PuzzleManager`, `Door.controller` | Done |
| R17 | Dashboard: objects remaining, timer, Reset + Restart poke buttons | `DashboardUI`, `TimerService` | Done |
| R18 | Wrist menu: Reset Scene, Restart Task, Toggle Hand Visualisation; hidden by default | `WristMenuController`, `UIFader` | Done |
| R19 | Reset (timer kept) vs Restart (timer reset) | `PuzzleManager.ResetScene/RestartTask` | Done |
| R20 | Save/restore progress (toggleable) | `SaveService` | Done |
| R21 | Performance rules: no `Update()`, no Find, no per-frame allocation | all of `Assets/Scripts` (zero `Update` methods) | Done |
| R22 | Documentation | `README.md`, `Assets/Scripts/README-wiring.md`, `Assets/Editor/MANUAL-STEPS.md`, study notes | Done |

## Controls (Meta XR Simulator / device)

- Grab: grip (controller) or pinch/palm grab (hands).
- Poke the dashboard and wrist-menu buttons with a fingertip or the controller tip.
- Wrist menu: left controller **menu** button, or **M** on the keyboard in the editor.
