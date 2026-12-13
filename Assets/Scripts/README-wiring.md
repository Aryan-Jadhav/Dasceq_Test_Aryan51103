# Inspector wiring checklist

Every scene reference is a `[SerializeField] private` field. Nothing is looked up at run time.

**The setup scripts already wire everything marked AUTO** when they build the prefabs and
`Assets/Scenes/Main.unity`. Use this list to **verify** those, and to **do** the ones marked **YOU**.
If you rebuild anything by hand, this is the complete list.

Fields are listed in Inspector order. Paths are scene hierarchy paths in `Main.unity` unless they start
with `Assets/`.

Legend: **AUTO** = set by setup · **YOU** = you must drag/assign · *opt* = optional, may stay empty ·
*value* = plain setting (not a reference).

---

## Interaction/ShapeObject.cs
On the root of `Assets/Prefabs/Shape_Cube.prefab`, `Shape_Sphere.prefab` and `Shape_Cylinder.prefab`.

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Shape Type | Cube / Sphere / Cylinder (matches the prefab name) | AUTO *value* |
| 2 | Pointable Element | the **Grabbable** component on the same root | AUTO |
| 3 | Hand Grab Interactable | the **HandGrabInteractable** on the same root | AUTO |
| 4 | Grab Interactable | the **GrabInteractable** on the same root | AUTO |
| 5 | Mirror Hand Grab Interactable | child `<Shape>_mirror` › **HandGrabInteractable** (left hand, made by the mirror button) | **YOU** (MANUAL-STEPS §1 step 13) |
| 5b | Extra Hand Grab Interactable | child **HandGrabInteractable** (Lock() disables it too) | setup (`ExtraGrabWiring`) |
| 6 | Rigidbody | the **Rigidbody** on the same root | AUTO |
| 7 | Renderer | `Visual` child › **MeshRenderer** | AUTO |
| 8 | Return To Origin | the **ReturnToOrigin** on the same root | AUTO *opt* |

## Interaction/ReturnToOrigin.cs
Same prefab roots.

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Shape | the **ShapeObject** on the same root | AUTO |
| 2 | Placement Zone | scene: `Room/Plinth/PlacementZone` › **BoxCollider** (Is Trigger) | AUTO (scene instance override) |
| 3 | Return Duration | 0.6 | *value* |
| 4 | Return Curve | ease in/out | *value* |

## Feedback/HighlightOnHover.cs
Same prefab roots.

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Shape | the **ShapeObject** on the same root | AUTO |
| 2 | Highlight Material | `Assets/Materials/ShapeHighlight.mat` | AUTO |
| 3 | Feedback | scene: `Systems` › **FeedbackService** | AUTO (scene instance override) *opt* |

## Interaction/ShapeSocket.cs
On the root of `Assets/Prefabs/Socket_Cube.prefab`, `Socket_Sphere.prefab` and `Socket_Cylinder.prefab`.
The same root also needs a trigger collider (a **SphereCollider**, Is Trigger, added by setup).

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Accepted Shape | Cube / Sphere / Cylinder | AUTO *value* |
| 2 | Wrong Message Format | `That's a {0}. This socket needs a {1}.` | *value* |
| 3 | Snap Pose | the socket's own `SnapPose` child Transform | AUTO |
| 4 | Snap Duration | 0.25 | *value* |
| 5 | Snap Curve | ease in/out | *value* |
| 6 | Correct Material | `Assets/Materials/ShapeCorrect.mat` | AUTO |
| 7 | Feedback | scene: `Systems` › **FeedbackService** | AUTO (scene instance override) *opt* |
| 8 | Success Particles | a ParticleSystem of your choice | **YOU** *opt* |

## Gameplay/TimerService.cs
`Systems`

| # | Field | Value | |
|---|-------|-------|---|
| 1 | Start Automatically | off (PuzzleManager starts it) | *value* |

## Gameplay/SaveService.cs
`Systems`

| # | Field | Value | |
|---|-------|-------|---|
| 1 | Save Enabled | on. Untick to disable persistence | *value* |
| 2 | Player Prefs Key | `VRAssessment.PuzzleSave` | *value* |

## Feedback/FeedbackService.cs
`Systems`

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Audio Source | `Systems/FeedbackAudio` › **AudioSource** | AUTO |
| 2 | Hover Clip | `Assets/Audio/UI_Hover.wav` (placeholder) | AUTO |
| 3 | Grab Clip | `Assets/Audio/Shape_Grab.wav` (placeholder) | AUTO |
| 4 | Place Clip | `Assets/Audio/Shape_Place.wav` (placeholder) | AUTO |
| 5 | Wrong Clip | `Assets/Audio/Shape_Wrong.wav` (placeholder) | AUTO |
| 6 | Complete Clip | `Assets/Audio/Task_Complete.wav` (placeholder) | AUTO |
| 7 | Press Clip | `Assets/Audio/UI_Press.wav` (placeholder) | AUTO |
| 8 | Volume | 1 | *value* |
| 9–14 | Hover / Grab / Place / Wrong / Complete / Press Haptic | `.haptic` assets (Meta Haptics Studio) | **YOU** *opt* |

## Gameplay/PuzzleManager.cs
`Systems`

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Sockets (size 3) | `Room/Plinth/Sockets/Socket_Sphere`, `…/Socket_Cylinder`, `…/Socket_Cube` › **ShapeSocket** | AUTO |
| 2 | Shapes (size 3) | `Shapes/Shape_Cube`, `Shapes/Shape_Sphere`, `Shapes/Shape_Cylinder` › **ShapeObject** | AUTO |
| 3 | Door Animator | `Room/Door/DoorPanel` › **Animator** (controller `Assets/Animations/Door.controller`) | AUTO |
| 4 | Open Trigger Name | `Open` | AUTO *value* |
| 5 | Timer | `Systems` › **TimerService** | AUTO |
| 6 | Feedback | `Systems` › **FeedbackService** | AUTO |
| 7 | Banner | `Dashboard/MessageBanner` › **MessageBanner** | AUTO |
| 8 | Save Service | `Systems` › **SaveService** | AUTO *opt* |
| 9 | Completed Message | `Task Completed` | *value* |
| 10 | Start Timer On Start | on | *value* |

## UI/UIFader.cs
Three instances.

**`Dashboard`**

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Canvas Group | `Dashboard` › **CanvasGroup** | AUTO |
| 2 | Duration / Curve | 0.25 / ease | *value* |
| 3 | Start Hidden | on (DashboardUI fades it in) | AUTO *value* |
| 4 | Content Root | empty | *opt* |

**`Dashboard/MessageBanner`**

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Canvas Group | `Dashboard/MessageBanner` › **CanvasGroup** | AUTO |
| 2 | Start Hidden | on | AUTO *value* |
| 3 | Content Root | empty | *opt* |

**`…/LeftHandAnchor/WristMenu`**

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Canvas Group | `WristMenu` › **CanvasGroup** | AUTO |
| 2 | Start Hidden | on | AUTO *value* |
| 3 | Content Root | `WristMenu/Content` (a child, so the fader itself stays active) | AUTO |

## UI/MessageBanner.cs
`Dashboard/MessageBanner`

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Text | `Dashboard/MessageBanner/Text` › **TextMeshProUGUI** | AUTO |
| 2 | Fader | `Dashboard/MessageBanner` › **UIFader** | AUTO |
| 3 | Display Duration | 2.5 | *value* |

## UI/DashboardUI.cs
`Dashboard`

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Puzzle | `Systems` › **PuzzleManager** | AUTO |
| 2 | Timer | `Systems` › **TimerService** | AUTO |
| 3 | Remaining Text | `Dashboard/ObjectsRemainingText` › **TextMeshProUGUI** | AUTO |
| 4 | Remaining Format | `Objects remaining: {0} / {1}` | *value* |
| 5 | Timer Text | `Dashboard/TimerText` › **TextMeshProUGUI** | AUTO |
| 6 | Timer Format | `Time {0:00}:{1:00}` | *value* |
| 7 | Reset Button | `Dashboard/ResetButton` › **InteractableUnityEventWrapper** | AUTO |
| 8 | Restart Button | `Dashboard/RestartButton` › **InteractableUnityEventWrapper** | AUTO |
| 9 | Reset Ray Button | `Dashboard/ResetButton` › **Button** (uGUI, clicked by rays) | AUTO *opt* |
| 10 | Restart Ray Button | `Dashboard/RestartButton` › **Button** | AUTO *opt* |
| 11 | Fader | `Dashboard` › **UIFader** | AUTO |

Ray clicking (all AUTO): `Dashboard` › **GraphicRaycaster** + **PointableCanvas** (Canvas = Dashboard);
child `Dashboard/RaySurface` › **PlaneSurface**, **BoundsClipper** (800×500), **ClippedPlaneSurface**,
**RayInteractable** (Surface = ClippedPlaneSurface, Pointable Element = PointableCanvas);
scene `EventSystem` › **EventSystem** + **PointableCanvasModule** (Exclusive Mode on).
Every button also has a uGUI **Button** (Transition None, Image Raycast Target on).

Each button GameObject carries, all wired by setup: **PlaneSurface** → **BoundsClipper** →
**ClippedPlaneSurface** (Plane Surface + Clippers) → **PokeInteractable** (Surface Patch =
ClippedPlaneSurface) → **InteractableUnityEventWrapper** (Interactable View = PokeInteractable).

## UI/ButtonColorFeedback.cs
On **every** poke button: `Dashboard/ResetButton`, `Dashboard/RestartButton`,
`WristMenu/Content/ResetSceneButton`, `…/RestartTaskButton`, `…/ToggleHandsButton`.

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Button | the **InteractableUnityEventWrapper** on the same button | AUTO |
| 2 | Poke Interactable | the **PokeInteractable** on the same button (used to find which hand pressed) | AUTO *opt* |
| 2b | Ray Interactable | the canvas's `RaySurface` › **RayInteractable** (used to find which hand's ray pressed) | AUTO *opt* |
| 3 | Background | the **Image** on the same button | AUTO |
| 4 | Label | `<button>/Label` › **TextMeshProUGUI** | AUTO *opt* |
| 5–7 | Normal / Hover / Pressed Color | `_BaseColor` of ShapeBase / ShapeHighlight / ShapeCorrect materials | AUTO *value* |
| 8–10 | Label Normal / Hover / Pressed Color | white / dark / white | *value* |
| 11 | Feedback | `Systems` › **FeedbackService** | AUTO *opt* |
| 12–13 | Play Hover Feedback / Play Press Feedback | on / on | *value* |

## UI/WristMenuController.cs
`OVRCameraRig/TrackingSpace/LeftHandAnchor/WristMenu`

| # | Field | Drag in | |
|---|-------|---------|---|
| 1 | Puzzle | `Systems` › **PuzzleManager** | AUTO |
| 2 | Fader | `WristMenu` › **UIFader** | AUTO |
| 3 | Reset Scene Button | `WristMenu/Content/ResetSceneButton` › **InteractableUnityEventWrapper** | AUTO |
| 4 | Restart Task Button | `WristMenu/Content/RestartTaskButton` › **InteractableUnityEventWrapper** | AUTO |
| 5 | Toggle Hands Button | `WristMenu/Content/ToggleHandsButton` › **InteractableUnityEventWrapper** | AUTO |
| 5b | Reset Scene / Restart Task / Toggle Hands **Ray** Button | the uGUI **Button** on each of those three objects | AUTO *opt* |

Ray clicking (AUTO): `WristMenu` › **GraphicRaycaster** + **PointableCanvas**; `WristMenu/Content/RaySurface`
holds the RayInteractable, so it switches off with the hidden menu.
| 6 | Hand Visuals | every GameObject with a **HandVisual** under `OVRCameraRig/OVRComprehensiveInteractionRig` | AUTO (verify it is not empty) |
| 7 | Toggle Menu Action | Input System action, bindings `<XRController>{LeftHand}/{MenuButton}` and `<Keyboard>/m` | *value* |
| 8 | Hide After Command | on | *value* |

## Not a component
- `Core/ShapeType.cs`: enum.
- `Feedback/FeedbackEvent.cs`: enum.
- `Feedback/HapticsPlayer.cs`: plain C# class owned by FeedbackService. Nothing to wire.
- `Interaction/InteractorHandedness.cs`: static helper (which hand/controller an interactor belongs to).
- `Gameplay/SaveService.cs` also defines `PuzzleSaveData` (the JSON shape).

## Interaction SDK components on the shape prefabs (for reference, all AUTO)
| Component | Field | Value |
|-----------|-------|-------|
| Grabbable | Rigidbody | root Rigidbody |
| HandGrabInteractable | Rigidbody | root Rigidbody |
| HandGrabInteractable | Pointable Element | root Grabbable |
| HandGrabInteractable | Hand Grab Poses | **YOU** (see MANUAL-STEPS.md §1) |
| GrabInteractable | Rigidbody | root Rigidbody |
| GrabInteractable | Pointable Element | root Grabbable |
| ColliderSurface | Collider | `Visual` child collider |
