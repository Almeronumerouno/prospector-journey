# Project: VR Controller Teleportation & Locomotion Switching

## Architecture
- Target Project: Prospector Journey (Unity 6 / 2022.3+ VR with XR Interaction Toolkit 3.5.1, New Input System, URP)
- Target Scenes:
  1. `Assets/Prospector-journey/MainMenu/Mainmenu scene.unity`
  2. `Assets/Prospector-journey/Tutorial/Tutorial scene.unity`
  3. `Assets/Prospector-journey/Room/Room scene.unity`
- Core Modules:
  1. `ProspectorJourney.Room.VRSettingsApplier`: Central manager for reading `PlayerPrefs` (`VR_LocomotionType`, `VR_TurnType`), applying enabled/disabled state to locomotion providers (`ContinuousMoveProvider`, `TeleportationProvider`, `SnapTurnProvider`, `ContinuousTurnProvider`), synchronizing `ControllerInputActionManager` (`smoothMotionEnabled`, `smoothTurnEnabled`), and updating `TunnelingVignetteController`.
  2. `ProspectorJourney.MainMenu.MainMenuVRController`: UI controller for Main Menu Game Options. Updates `PlayerPrefs` and immediately calls `VRSettingsApplier.ApplySettingsToRig()` for real-time live rig synchronization.
  3. `ProspectorJourney.Room.PauseMenuController`: In-game pause menu options. Harmonizes default values (`VR_LocomotionType = 1`, `VR_TurnType = 0`) with Main Menu and calls `VRSettingsApplier.ApplySettingsToRig()`.
  4. `ControllerInputActionManager` & Input Bindings: Ensure `ContinuousTurnProvider` right-hand turn action is bound (`{fileID: -6493913391331992944}`), and `smoothMotionEnabled` correctly toggles Left Stick `m_Move` vs `m_TeleportMode`.
  5. Teleportation Surfaces & Anchors: Ensure walkable floors (`Camp_Ground`, `Environment2`, `Floor_Walkable`) have active `TeleportationArea`, and anchors (`Anchor_Entrance`, `Anchor_Pier`, `Anchor_Pond`) have colliders and matching `Teleport` interaction layer mask (bit 31).
  6. Automated Play Mode Test Suite: Dedicated Play Mode test runner validating Teleportation, Continuous Locomotion, Snap/Continuous Turn, and multi-scene persistence with 0 errors.

## Code Layout
- `Assets/Prospector-journey/Room/Scripts/VRSettingsApplier.cs` — Central settings applier component and static helper
- `Assets/Prospector-journey/Mainmenu/Scripts/MainMenuVRController.cs` — Main menu options logic & live rig update
- `Assets/Prospector-journey/Room/Scripts/PauseMenuController.cs` — Pause menu options logic & default synchronization
- `Assets/Prospector-journey/Room/Scripts/DoorSceneTransition.cs` — Transition input re-application
- `Assets/Prospector-journey/Tutorial/XR Origin (XR Rig).prefab` — Project XR Rig prefab (continuous turn input reference & vignette)
- `Assets/Prospector-journey/Mainmenu/XR Origin (XR Rig).prefab` — Mainmenu XR Rig prefab (continuous turn input reference & vignette)
- `Assets/Prospector-journey/MainMenu/Mainmenu scene.unity` — Mainmenu scene (`Camp_Ground` TeleportationArea, VRSettingsApplier)
- `Assets/Prospector-journey/Tutorial/Tutorial scene.unity` — Tutorial scene (anchor colliders & layer masks, VRSettingsApplier)
- `Assets/Prospector-journey/Room/Room scene.unity` — Room scene (VRSettingsApplier)
- `Assets/Prospector-journey/Tests/VRLocomotionPlayModeAuditRunner.cs` — Play Mode test suite for locomotion & teleportation

## Feature Inventory
| # | Feature | Description | Milestone | Source |
|---|---------|-------------|-----------|--------|
| 1 | ContinuousTurnProvider Input Binding | Bind Right Hand Turn input action (`fileID: -6493913391331992944`) on ContinuousTurnProvider in XR Rig prefabs | M1 | Survey (Explorer 1, 2) |
| 2 | TunnelingVignette Provider Registration | Register ContinuousTurnProvider in TunnelingVignetteController providers list | M1 | Survey (Explorer 1, 2) |
| 3 | VRSettingsApplier Enhancement | Support both unified `Turn` GameObject and split GameObjects, enable/disable provider components cleanly, and attach to rigs | M1 | Survey (Explorer 1, 2, 3) |
| 4 | Settings UI Parity & Live Application | Synchronize default `VR_LocomotionType = 1` in PauseMenuController, and trigger `VRSettingsApplier.ApplySettingsToRig()` in MainMenuVRController | M1 | Survey (Explorer 2) |
| 5 | Scene Transition Locomotion Re-apply | Re-apply locomotion settings after scene transition input re-enabling | M1 | Survey (Explorer 2) |
| 6 | Mainmenu Teleport Surfaces | Add TeleportationArea with Teleport layer mask and reticle to `Camp_Ground` in Mainmenu scene | M2 | Survey (Explorer 1, 3) |
| 7 | Tutorial Anchors & Terrain Teleportation | Add Collider to `Anchor_Entrance`, fix interaction layers on `Anchor_Pier`/`Anchor_Pond`, ensure walkable terrain teleportation | M2 | Survey (Explorer 1, 3) |
| 8 | Room Scene Teleport & Locomotion Sync | Ensure VRSettingsApplier is attached and verified in Room scene | M2 | Survey (Explorer 3) |
| 9 | Automated Play Mode Verification Suite | Implement test runner testing Teleportation, Continuous Walk, Snap/Continuous Turn, and scene persistence | M3 | User Directive (R4) |
| 10| Forensic Audit & Parity Verification | Comprehensive independent verification of code and scene integrity | M4 | System Requirement |

## Milestones
| # | Name | Scope | Dependencies | Status |
|---|------|-------|-------------|--------|
| M1 | C# Script Enhancements & Input Bindings | Enhance `VRSettingsApplier.cs`, update `MainMenuVRController.cs`, `PauseMenuController.cs`, and fix input action bindings on `ContinuousTurnProvider` & `TunnelingVignetteController` in XR Rig prefabs | none | DONE |
| M2 | Scene Teleport Surfaces & Rig Synchronization | Add `VRSettingsApplier` to rigs across all 3 scenes, configure `Camp_Ground` `TeleportationArea` in Mainmenu, and fix anchor colliders/interaction layers in Tutorial scene | M1 | DONE |
| M3 | Automated Play Mode Test Suite & Execution | Implement `VRLocomotionPlayModeAuditRunner.cs`, run in Play Mode, verify 100% test assertions pass with zero console errors | M2 | DONE |
| M4 | Final Victory Audit & Verification | Run independent review, challenger tests, and forensic audit to confirm clean integrity | M3 | DONE |

## Interface Contracts
### VRSettingsApplier ↔ ControllerInputActionManager & Providers
- `VRSettingsApplier.ApplySettingsToRig(GameObject rig)`:
  - Reads `VR_LocomotionType` (default 1 = Continuous, 0 = Teleport).
  - Reads `VR_TurnType` (default 0 = Snap, 1 = Continuous).
  - Toggles `ContinuousMoveProvider.enabled` and `TeleportationProvider.enabled`.
  - For `Turn`: toggles `SnapTurnProvider.enabled` and `ContinuousTurnProvider.enabled`.
  - On Left `ControllerInputActionManager`: sets `smoothMotionEnabled = (locoType == 1)`.
  - On Right `ControllerInputActionManager`: sets `smoothTurnEnabled = (turnType == 1)`.
  - Updates `TunnelingVignetteController` locomotion providers list.
