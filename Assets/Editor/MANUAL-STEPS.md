# Manual steps: everything the setup scripts could not do in code

Work top to bottom. The setup also writes `Assets/Editor/SETUP-REPORT.md` after every run that does
work. If that report lists items under *Manual items detected during this run*, do those too.

---

## 1. Hand grab snap poses: 3 shapes × 2 hands = 6 poses

### What you are building, per shape
```
Shape_Cube                          (root: Rigidbody, Grabbable, HandGrabInteractable, ShapeObject, …)
├── Visual
├── HandGrabPoses
│   └── HandGrabPose_R              ← RIGHT pose (you create it)
└── Shape_Cube_mirror               ← LEFT-hand HandGrabInteractable (created by the mirror button)
    └── HandGrabPose_L              ← LEFT pose (created by the mirror button, you rename/tweak it)
```

**Why two interactables:** in SDK v210 a `HandGrabInteractable` serves only the handedness of its
*first* pose. That's `GrabPoseFinder.SupportsHandedness`, which checks `_handGrabPoses[0]`. Putting a
left and a right pose in the same list would stop the left hand grabbing it. Meta's tool for this is
**Create Mirrored HandGrabInteractable**. `ShapeObject` has a field (**Mirror Hand Grab Interactable**)
so `Lock()` disables the left-hand one too once the shape is placed.

This uses the Inspector's ghost hand. There's no Play mode and no headset.

### Steps for Shape_Cube (then repeat for Shape_Sphere and Shape_Cylinder)

**A. Open the prefab**
1. Project window: double-click `Assets/Prefabs/Shape_Cube.prefab`. This opens Prefab Mode.
2. In the Scene view toolbar, set the gizmo handle to **Pivot / Local**. Zoom in on the 7 cm cube with
   **F** (frame selected).

**B. Create the right-hand pose**
3. Hierarchy: right-click `HandGrabPoses` › **Create Empty**. Rename it `HandGrabPose_R`.
4. Inspector: **Add Component** › type `Hand Grab Pose` › add it.
5. In the **Hand Grab Pose** component:
   1. **Relative To**: drag the prefab root `Shape_Cube` in. This is required. Poses are stored relative to
      the grabbed object.
   2. **Uses Hand Pose**: ticked.
   3. **Hand Pose › Handedness**: **Right**.
   4. **Hand Ghost Provider**: fills in automatically when the pose is selected. If it stays empty, use
      the object picker and choose `GhostProvider`.
   - A translucent ghost hand now appears in the Scene view at `HandGrabPose_R`'s Transform. That Transform
     is the hand's wrist.

**C. Position the ghost hand, no headset needed**
6. With `HandGrabPose_R` selected, use the **Move (W)** and **Rotate (E)** gizmos so that:
   - the **palm faces the cube** and rests on one face (for the cube, approach from the +X side, so the
     palm faces −X);
   - the wrist is about **8–10 cm** from the cube centre;
   - the thumb sits on the face opposite the fingers.

   Check from at least three views by clicking the axis cone on the Scene gizmo (top, front, side). The
   ghost must not pass *into* the cube.
7. In the Hand Grab Pose inspector, switch the edit-mode toolbar to **Edit fingers**. Rotation handles
   appear on each finger joint in the Scene view. Curl each finger, base joint first, until the fingertips
   touch the cube's surface without sinking in.
   - Sphere: a rounder, wider curl.
   - Cylinder: wrap the fingers around the curved side with the cylinder upright.
8. (Optional) **Follow Surface** mode lets you attach a grab surface so the pose slides around the object.
   It isn't needed for this task.

**D. Register and save the right pose**
9. Select the root `Shape_Cube`. In **Hand Grab Interactable › Hand Grab Poses**, click **+** and drag
   `HandGrabPose_R` into the new slot. This must be the **first** element.
10. Save the prefab: **Ctrl+S**, or the **Save** button in the Prefab Mode header.

**E. Create the left-hand pose by mirroring**
11. With root `Shape_Cube` still selected, click the **Create Mirrored HandGrabInteractable** button at
    the bottom of the **Hand Grab Interactable** inspector. The SDK creates:
    - a child `Shape_Cube_mirror` with its own **HandGrabInteractable**. Its Rigidbody and Pointable
      Element (the Grabbable) are wired automatically by the SDK.
    - under it, a mirrored **HandGrabPose** (Left).
12. Rename that pose `HandGrabPose_L`. Select it and check its ghost. The mirror axis is a best guess when
    there's no grab surface, so fix it with Move/Rotate and **Edit fingers** exactly as in steps 6–7.
13. Select the root `Shape_Cube` › **ShapeObject** › **Mirror Hand Grab Interactable**: drag
    `Shape_Cube_mirror` in. Without this, a placed shape could still be grabbed by the left hand.
14. **Ctrl+S** to save the prefab. Exit Prefab Mode (the **<** arrow in the Hierarchy header).

**F. Repeat for the other two prefabs**

| # | Prefab | Pose GameObject | Parent | Listed in |
|---|--------|-----------------|--------|-----------|
| 1 | `Shape_Cube.prefab` | `HandGrabPose_R` (Right) | `Shape_Cube/HandGrabPoses` | root `HandGrabInteractable › Hand Grab Poses` [0] |
| 2 | `Shape_Cube.prefab` | `HandGrabPose_L` (Left) | `Shape_Cube/Shape_Cube_mirror` | `Shape_Cube_mirror › HandGrabInteractable › Hand Grab Poses` (auto) |
| 3 | `Shape_Sphere.prefab` | `HandGrabPose_R` (Right) | `Shape_Sphere/HandGrabPoses` | root `HandGrabInteractable › Hand Grab Poses` [0] |
| 4 | `Shape_Sphere.prefab` | `HandGrabPose_L` (Left) | `Shape_Sphere/Shape_Sphere_mirror` | mirror's list (auto) |
| 5 | `Shape_Cylinder.prefab` | `HandGrabPose_R` (Right) | `Shape_Cylinder/HandGrabPoses` | root `HandGrabInteractable › Hand Grab Poses` [0] |
| 6 | `Shape_Cylinder.prefab` | `HandGrabPose_L` (Left) | `Shape_Cylinder/Shape_Cylinder_mirror` | mirror's list (auto) |

For each prefab, also drag `<Shape>_mirror` into **ShapeObject › Mirror Hand Grab Interactable**.

**G. Test without a headset**
15. Open `Main.unity` and press Play (Meta XR Simulator). Switch the simulator to **hand tracking** input
    and grab each shape with each hand. The visual hand should snap to your pose.
16. Place a shape correctly, then try grabbing it with the *other* hand. It must not come out.

*Alternative to C:* `Window › Meta › Interaction SDK › Hand Grab Pose Recorder` records poses from a
simulated hand in Play mode (**Record HandGrabPose** › **Save To Collection** › exit Play ›
**Load From Collection**). The simulator's hand gestures are limited, so the ghost-hand route above is
usually more precise.

---

## 2. After the first editor start

1. Let Unity finish compiling and importing. The Console shows `[VRSetup] Ran: [...]`. TMP Essentials
   import automatically, and the setup resumes on its own afterwards.
2. Search the Console for `RESTART UNITY`. **Expected: not present**, because the Windows graphics APIs
   were already correct. If it is present, restart Unity before pressing Play.
3. Open `Assets/Editor/SETUP-REPORT.md` and do any items it lists.

## 3. Audio: placeholders are in, replace when you have final sounds

`Assets/Audio/` holds six generated placeholders: 48 kHz, 16-bit, mono, Force To Mono, Decompress On
Load (Compressed In Memory for the jingle). They are assigned to `Systems › FeedbackService`:

| Slot | File |
|------|------|
| Hover Clip | `UI_Hover.wav` |
| Grab Clip | `Shape_Grab.wav` |
| Place Clip | `Shape_Place.wav` |
| Wrong Clip | `Shape_Wrong.wav` |
| Complete Clip | `Task_Complete.wav` |
| Press Clip | `UI_Press.wav` |

To replace one, overwrite the file with the same name, or drag a new clip into the slot. The setup never
overwrites a slot you've set yourself.

## 4. Optional: haptic clips

`Systems › FeedbackService`: **Hover / Grab / Place / Wrong / Complete / Press Haptic** take `.haptic`
assets from Meta Haptics Studio. Empty means no vibration. Haptics never play under hand tracking.

## 5. Optional: success particles

`Room/Plinth/Sockets/Socket_Sphere`, `Socket_Cylinder`, `Socket_Cube` › **ShapeSocket** › **Success
Particles**: a child `ParticleSystem` of your choice.

## 6. Check the wrist menu pose on your hand

`OVRCameraRig/TrackingSpace/LeftHandAnchor/WristMenu` is at local position `(0, 0.08, 0.02)`, rotation
`(30, 0, 0)`. In Play, press **M** or the left controller's menu button. Adjust if it isn't readable.

## 7. Recommended: update the Meta XR Simulator

Installed v207.1, SDK v210. Install the v210 simulator from Meta's developer downloads.

## 8. Before an Android build

`File › Build Profiles › Android › Switch Platform`, then follow *README.md › Building the APK*.

---

### Components skipped, or fields left unwired, by the setup

**None by design.** Every Interaction SDK component the setup adds has all its required fields wired from
code:
- shapes: Grabbable, HandGrabInteractable, GrabInteractable, ColliderSurface;
- buttons: PlaneSurface, BoundsClipper, ClippedPlaneSurface, PokeInteractable, InteractableUnityEventWrapper;
- canvases: PointableCanvas, RayInteractable;
- EventSystem: PointableCanvasModule;
- rig: OVRCameraRigRef.

Each is re-checked with reflection, and any component that can't be fully wired is removed and listed in
`SETUP-REPORT.md`. The only things left for you are the poses (§1) and the optional assets (§4–5).
