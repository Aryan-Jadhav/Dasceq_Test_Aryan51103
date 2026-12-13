# VR Shape-Sorting Task (Meta Quest 3)

A short VR task for Meta Quest 3, built in Unity 6 with the Meta XR SDK. The user stands in a small room,
picks up three shapes (cube, sphere, cylinder) from a table and places each one in its matching socket on
a plinth. A wrong shape is rejected with a message and returns to the table. A correct one snaps in, locks
and turns green. When all three are placed, the door opens and "Task Completed" is shown. A wall dashboard
shows the objects remaining and a timer, with Reset and Restart buttons. A menu on the left wrist offers the
same commands plus a hand-visual toggle. The user can work with tracked hands or Touch Plus controllers.

## Versions

| | |
|---|---|
| Unity | 6000.7.0f1 |
| Meta XR SDK | `com.meta.xr.sdk.all` 210.0.0 (Interaction SDK, Haptics SDK) |
| URP | 17.7.0 |
| OpenXR plug-in | 1.19.0 (Meta XR feature group) |
| Target device | Meta Quest 3 (Android, ARM64, IL2CPP, Vulkan, API 32–34) |

## Opening the project

1. In Unity Hub, add this folder and open it with Unity 6000.7.0f1 (with **Android Build Support** installed).
2. Open `Assets/Scenes/Main.unity`.
3. Press **Play**. The Play Mode OpenXR runtime is the Meta XR Simulator. A Quest connected through
   Quest Link also works.

## Building and sideloading the APK

1. Turn on **Developer Mode** for the headset in the Meta Horizon phone app. Connect the headset by USB-C
   and accept **Allow USB debugging** inside the headset.
2. Check the connection with `adb devices`. The headset must be listed as `device`. `adb` ships with
   Unity's Android module under `Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/`.
3. In **File › Build Profiles**, select **Android** and **Switch Platform**. Make sure `Scenes/Main` is
   scene 0, then click **Build**.
4. Install the APK and find it in the headset under **Library › Unknown Sources**:
   ```
   adb install -r Dasceq_Aryan51103.apk
   ```
   To read the device log: `adb logcat -s Unity`

## Feature checklist

| # | Requirement | Status | Implemented by |
|---|---|---|---|
| 1 | Hand tracking & controllers: automatic switching, hand grab snap poses | Done | `OVRComprehensiveInteractionRig` (Meta) under `OVRCameraRig`. Each shape has one right-hand and one left-hand `HandGrabPose`, using a mirrored `HandGrabInteractable` per shape. |
| 2 | Object interaction: 3 grabbable/throwable shapes, snap poses, return home when dropped outside the target zone | Done | `Shape_Cube/Sphere/Cylinder` prefabs: Rigidbody, `Grabbable` (throw on release), hand/controller/distance grab interactables. `ShapeObject`, `ReturnToOrigin` (PlacementZone and FallZone triggers). |
| 3 | Placement puzzle: 3 sockets, validation, error on wrong shape; snap, lock, audio and green on correct; door and "Task Completed" on completion | Done | `Socket_*` prefabs, `ShapeSocket`, `PuzzleManager`, `MessageBanner` |
| 4 | World-space UI: objects remaining, timer, Reset, Restart | Done | `DashboardUI`, `TimerService`. Buttons work by poke and by ray. |
| 5 | Wrist-mounted menu: Reset Scene, Restart Task, Toggle Hand Visuals | Done | `WristMenuController` on the left-hand anchor. Poke and ray. |
| 6 | Feedback: hover highlight; audio and visual cues for hover, grab, place, wrong and complete; controller haptics | **Partly done** | `HighlightOnHover`, `ButtonColorFeedback`, `FeedbackService` with 6 audio clips in `Assets/Audio`. The haptics code (`HapticsPlayer`, Meta Haptics SDK) is in place, but **no `.haptic` clips are assigned, so controllers do not vibrate yet.** The audio clips are generated placeholders. |
| 7 | Environment: room, table, lighting, door, placement area, instruction board | Done | `Main.unity`: 6×6 m room, hinged door, table, plinth with PlacementZone, instruction board, one realtime directional light |
| 8 | Animations & polish: door animation, snap animation, UI fade transitions | Done | `Door.controller` (Animator trigger `Open`). Eased snap and return in `ShapeSocket` / `ReturnToOrigin`. `UIFader` (CanvasGroup) on the dashboard, wrist menu and message banner. |
| 9 | Performance & code quality: 72+ FPS target, clean structure, no unnecessary `Update` | Done in code; **FPS not measured on device** | No `Update`, `LateUpdate` or `FixedUpdate` anywhere in `Assets/Scripts`. URP set up for Quest: MSAA 4x, HDR and post-processing off, hard shadows (15 m, 1 cascade), realtime lights only, Vulkan, Single Pass Instanced. |

## Bonus features

- **Local save/restore:** done. `SaveService` stores the placed shapes and elapsed time in `PlayerPrefs`
  (JSON). They are restored on the next launch. It can be switched off with **Save Enabled** in the Inspector.
- Two-handed grab, pinch-gesture reset, voice instructions and particle burst: **not implemented.**
  `ShapeSocket` has an optional particle slot, but no particle system is assigned to it.

## Architecture

- **Code layout:** `Assets/Scripts`, split into the namespaces `VRAssessment.Core` (shared types),
  `.Interaction` (shapes, sockets, return-home), `.Gameplay` (puzzle state, timer, save), `.UI` and `.Feedback`.
  Wiring is documented in `Assets/Scripts/README-wiring.md`.
- **Reproducible setup:** `Assets/Editor/VRSetup/` holds run-once editor scripts that apply the project
  settings and build `Main.unity` and its prefabs. This means the project can be reproduced from a fresh clone.
- **Interactor/interactable pairing:** this follows the Meta Interaction SDK model. The rig supplies the
  *interactors* for each hand and controller: hand grab, grab, poke, ray and distance grab. The scene
  supplies the matching *interactables*:
  - Each shape has `HandGrabInteractable` (with poses), `GrabInteractable` and `DistanceGrabInteractable`,
    all pointing at one `Grabbable`.
  - Each button has a `PokeInteractable`, and each canvas has a `RayInteractable` + `PointableCanvas`.
  - The SDK picks one interactor per hand at a time, so hands and controllers switch automatically.
- **No `Update()` calls:** everything is event-driven.
  - Interaction comes from the SDK's pointer events.
  - Zone and socket checks use trigger enter/exit.
  - Animations (snap, return, fade) are coroutines that end when finished.
  - The timer ticks once per second with a cached `WaitForSecondsRealtime`.
  - References are serialized fields. There are no `Find` calls, no LINQ and no per-frame allocations.
- **Event flow:**
  1. `ShapeObject` turns the `Grabbable`'s pointer events into `Hovered`, `Selected` and `Released` C# events.
  2. `ShapeSocket` listens to `Released` on the shape currently inside its trigger.
     - **Match:** it snaps the shape in, calls `ShapeObject.Lock()` (interactables off, Rigidbody kinematic),
       applies the green material and raises `OnCorrect`.
     - **Mismatch:** it raises `OnWrong(message)` and calls `ReturnToOrigin.ReturnHome()`.
  3. `PuzzleManager` counts `OnCorrect` events. At zero remaining it opens the door, pauses the timer, shows
     "Task Completed" and raises `OnPuzzleComplete`.
  4. `DashboardUI` updates from `PuzzleManager.OnRemainingChanged` and `TimerService`.
  5. All sound goes through one `FeedbackService` (a single AudioSource using `PlayOneShot`).

## Known limitations

- **No Meta Quest hardware was available during development. The APK builds, but it has not been
  tested on a physical device.**
- All testing was done in the **Meta XR Simulator** (the OpenXR runtime on PC), in Play Mode.
- **Frame rate has not been measured on a device.** The 72 FPS target is supported by the rendering
  settings and the event-driven code, but it has not been confirmed on a headset.
- **Audio:** the six clips in `Assets/Audio` are generated placeholder tones.
- **Haptics:** the playback code is in place, but no `.haptic` clips are assigned on `FeedbackService`,
  so the controllers do not vibrate.
- **Distance grab with hands:** distance grab works with controllers only. The shapes have no
  `DistanceHandGrabInteractable`, so tracked hands cannot grab at range.

## Controls

| Action | Quest 3 (device) | Meta XR Simulator (PC) |
|---|---|---|
| Grab / throw a shape | Grip button, or pinch / palm-grab with hands; release to drop or throw | Simulated controller grip, using the simulator's own key bindings |
| Grab at range | Point a controller and press grip | Same, with a simulated controller |
| Press a UI button | Poke with a fingertip or the controller tip, or point the ray and press trigger / pinch | Simulated ray + trigger, or poke |
| Open / close the wrist menu | Left controller Menu button | Left Menu button, or **M** on the keyboard |
| Reset scene | Dashboard **Reset**, or wrist menu **Reset Scene**: shapes go home, timer keeps running | Same |
| Restart task | Dashboard **Restart**, or wrist menu **Restart Task**: shapes go home, timer back to 0, save cleared | Same |
