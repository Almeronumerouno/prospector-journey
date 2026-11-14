using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using ProspectorJourney.UI;

namespace ProspectorJourney.Tests
{
    [InitializeOnLoad]
    public static class VRLocomotionStressVerifier
    {
        private const string LogFilePath = @"c:\CodeKuliah\prospector-journey\.agents\teamwork\challenger_loco_2\empirical_test_log.txt";
        private static bool s_HasRun = false;

        [InitializeOnLoadMethod]
        private static void Init()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!s_HasRun)
                {
                    s_HasRun = true;
                    RunFullStressAudit();
                }
            };
        }

        [MenuItem("ProspectorJourney/Challenger2/Run Locomotion Stress Audit")]
        public static void RunFullStressAudit()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var sb = new StringBuilder();
            sb.AppendLine("================================================================================");
            sb.AppendLine("   EMPIRICAL CHALLENGER 2: VR LOCOMOTION & MULTI-SCENE STRESS AUDIT REPORT");
            sb.AppendLine($"   Executed: {DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}");
            sb.AppendLine("================================================================================");
            sb.AppendLine();

            int totalTests = 0;
            int passedTests = 0;
            int failedTests = 0;

            void AssertTest(string testName, bool condition, string detail)
            {
                totalTests++;
                if (condition)
                {
                    passedTests++;
                    sb.AppendLine($"[PASS] {testName}");
                    if (!string.IsNullOrEmpty(detail)) sb.AppendLine($"       Detail: {detail}");
                }
                else
                {
                    failedTests++;
                    sb.AppendLine($"[FAIL] {testName}");
                    sb.AppendLine($"       Detail: {detail}");
                }
            }

            // Save original PlayerPrefs
            int origLoco = PlayerPrefs.GetInt("VR_LocomotionType", 1);
            int origTurn = PlayerPrefs.GetInt("VR_TurnType", 0);
            int origSnap = PlayerPrefs.GetInt("VR_SnapTurn", 1);

            try
            {
                string[] scenes = new string[]
                {
                    "Assets/Prospector-journey/Mainmenu/Mainmenu scene.unity",
                    "Assets/Prospector-journey/Tutorial/Tutorial scene.unity",
                    "Assets/Prospector-journey/Room/Room scene.unity"
                };

                // SECTION 1: Multi-Scene Persistence Tests across Both Locomotion Modes
                sb.AppendLine("--- SECTION 1: MULTI-SCENE PERSISTENCE ACROSS ALL 3 SCENES ---");

                int[] testLocoModes = new int[] { 0, 1 }; // 0 = Teleport, 1 = Continuous
                int[] testTurnModes = new int[] { 0, 1 }; // 0 = Snap, 1 = Continuous

                foreach (int locoMode in testLocoModes)
                {
                    foreach (int turnMode in testTurnModes)
                    {
                        string modeDesc = $"Loco={(locoMode == 0 ? "TELEPORT" : "CONTINUOUS")}, Turn={(turnMode == 0 ? "SNAP" : "CONTINUOUS")}";
                        sb.AppendLine($"\n>> Testing Mode: {modeDesc}");

                        // Set PlayerPrefs as if saved in Main Menu
                        PlayerPrefs.SetInt("VR_LocomotionType", locoMode);
                        PlayerPrefs.SetInt("VR_TurnType", turnMode);
                        PlayerPrefs.SetInt("VR_SnapTurn", turnMode == 0 ? 1 : 0);
                        PlayerPrefs.Save();

                        foreach (string scenePath in scenes)
                        {
                            string sceneName = Path.GetFileNameWithoutExtension(scenePath);
                            if (!File.Exists(scenePath))
                            {
                                AssertTest($"Scene exists: {sceneName}", false, $"File missing: {scenePath}");
                                continue;
                            }

                            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                            AssertTest($"Open Scene: {sceneName}", scene.IsValid(), $"Loaded {scenePath}");

                            // Find XR Origin Rig
                            var rig = GameObject.Find("XR Origin (XR Rig)");
                            AssertTest($"[{sceneName}] XR Origin Rig exists", rig != null, rig != null ? rig.name : "Rig not found");

                            if (rig == null) continue;

                            // Check VRSettingsApplier component presence
                            var applier = rig.GetComponent<VRSettingsApplier>();
                            AssertTest($"[{sceneName}] VRSettingsApplier component attached", applier != null, $"Applier: {applier}");

                            // Execute ApplySettingsToRig
                            try
                            {
                                VRSettingsApplier.ApplySettingsToRig(rig);
                                AssertTest($"[{sceneName}] VRSettingsApplier.ApplySettingsToRig executes without exception", true, "");
                            }
                            catch (Exception ex)
                            {
                                AssertTest($"[{sceneName}] VRSettingsApplier.ApplySettingsToRig executes without exception", false, ex.ToString());
                            }

                            // Verify Locomotion Providers
                            var continuousMove = rig.GetComponentInChildren<ContinuousMoveProvider>(true);
                            var teleportation = rig.GetComponentInChildren<TeleportationProvider>(true);
                            var snapTurn = rig.GetComponentInChildren<SnapTurnProvider>(true);
                            var continuousTurn = rig.GetComponentInChildren<ContinuousTurnProvider>(true);

                            bool expectedMoveEnabled = (locoMode == 1);
                            bool actualMoveEnabled = (continuousMove != null && continuousMove.enabled && continuousMove.gameObject.activeInHierarchy);
                            AssertTest($"[{sceneName}] ContinuousMoveProvider state matches {modeDesc}",
                                actualMoveEnabled == expectedMoveEnabled,
                                $"Expected enabled={expectedMoveEnabled}, got enabled={(continuousMove != null ? continuousMove.enabled.ToString() : "null")}, activeInHierarchy={(continuousMove != null ? continuousMove.gameObject.activeInHierarchy.ToString() : "null")}");

                            bool actualTeleportEnabled = (teleportation != null && teleportation.enabled && teleportation.gameObject.activeInHierarchy);
                            AssertTest($"[{sceneName}] TeleportationProvider active in {modeDesc}",
                                actualTeleportEnabled,
                                $"TeleportationProvider enabled={(teleportation != null ? teleportation.enabled.ToString() : "null")}, activeInHierarchy={(teleportation != null ? teleportation.gameObject.activeInHierarchy.ToString() : "null")}");

                            bool expectedSnapEnabled = (turnMode == 0);
                            bool actualSnapEnabled = (snapTurn != null && snapTurn.enabled && snapTurn.gameObject.activeInHierarchy);
                            AssertTest($"[{sceneName}] SnapTurnProvider state matches {modeDesc}",
                                actualSnapEnabled == expectedSnapEnabled,
                                $"Expected enabled={expectedSnapEnabled}, got enabled={(snapTurn != null ? snapTurn.enabled.ToString() : "null")}, activeInHierarchy={(snapTurn != null ? snapTurn.gameObject.activeInHierarchy.ToString() : "null")}");

                            bool expectedContinuousTurnEnabled = (turnMode == 1);
                            bool actualContinuousTurnEnabled = (continuousTurn != null && continuousTurn.enabled && continuousTurn.gameObject.activeInHierarchy);
                            AssertTest($"[{sceneName}] ContinuousTurnProvider state matches {modeDesc}",
                                actualContinuousTurnEnabled == expectedContinuousTurnEnabled,
                                $"Expected enabled={expectedContinuousTurnEnabled}, got enabled={(continuousTurn != null ? continuousTurn.enabled.ToString() : "null")}, activeInHierarchy={(continuousTurn != null ? continuousTurn.gameObject.activeInHierarchy.ToString() : "null")}");

                            // Verify ControllerInputActionManager state on Left & Right controllers
                            var inputManagers = rig.GetComponentsInChildren<ControllerInputActionManager>(true);
                            ControllerInputActionManager leftMgr = null;
                            ControllerInputActionManager rightMgr = null;
                            foreach (var mgr in inputManagers)
                            {
                                if (mgr.gameObject.name.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0) leftMgr = mgr;
                                if (mgr.gameObject.name.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0) rightMgr = mgr;
                            }

                            AssertTest($"[{sceneName}] ControllerInputActionManager found on Left & Right",
                                leftMgr != null && rightMgr != null,
                                $"Left={(leftMgr != null ? leftMgr.name : "null")}, Right={(rightMgr != null ? rightMgr.name : "null")}");

                            if (leftMgr != null)
                            {
                                bool expectedLeftSmoothMotion = (locoMode == 1);
                                AssertTest($"[{sceneName}] Left Controller smoothMotionEnabled == {expectedLeftSmoothMotion}",
                                    leftMgr.smoothMotionEnabled == expectedLeftSmoothMotion,
                                    $"Got {leftMgr.smoothMotionEnabled}");
                            }

                            if (rightMgr != null)
                            {
                                bool expectedRightSmoothTurn = (turnMode == 1);
                                AssertTest($"[{sceneName}] Right Controller smoothTurnEnabled == {expectedRightSmoothTurn}",
                                    rightMgr.smoothTurnEnabled == expectedRightSmoothTurn,
                                    $"Got {rightMgr.smoothTurnEnabled}");
                                AssertTest($"[{sceneName}] Right Controller smoothMotionEnabled == false (ready for turn/teleport)",
                                    rightMgr.smoothMotionEnabled == false,
                                    $"Got {rightMgr.smoothMotionEnabled}");
                            }
                        }
                    }
                }

                // SECTION 2: Pause Menu Real-Time Rig Update & Exception Stress Test
                sb.AppendLine("\n--- SECTION 2: PAUSE MENU LIVE UPDATE & EXCEPTION STRESS TEST ---");
                string[] pauseScenes = new string[]
                {
                    "Assets/Prospector-journey/Tutorial/Tutorial scene.unity",
                    "Assets/Prospector-journey/Room/Room scene.unity"
                };

                foreach (string scenePath in pauseScenes)
                {
                    string sceneName = Path.GetFileNameWithoutExtension(scenePath);
                    EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                    var rig = GameObject.Find("XR Origin (XR Rig)");
                    var pauseMenu = UnityEngine.Object.FindAnyObjectByType<PauseMenuController>();

                    AssertTest($"[{sceneName}] PauseMenuController exists", pauseMenu != null, $"Found: {pauseMenu}");
                    if (pauseMenu == null || rig == null) continue;

                    // Simulate opening pause menu Game Options
                    try
                    {
                        pauseMenu.OnClickGameOptions();
                        AssertTest($"[{sceneName}] PauseMenu.OnClickGameOptions executes without error", true, "");
                    }
                    catch (Exception ex)
                    {
                        AssertTest($"[{sceneName}] PauseMenu.OnClickGameOptions executes without error", false, ex.ToString());
                    }

                    // Test toggling to Teleport (0) via CycleLocomotionType and OnSaveAndExitSettings
                    try
                    {
                        // Set currentLocomotionType via reflection or simulate OnLocomotionTypeNext
                        pauseMenu.OnLocomotionTypeNext();
                        pauseMenu.OnSaveAndExitSettings();

                        int savedLoco = PlayerPrefs.GetInt("VR_LocomotionType", -1);
                        AssertTest($"[{sceneName}] PauseMenu.OnSaveAndExitSettings saves PlayerPrefs without error",
                            savedLoco == 0 || savedLoco == 1,
                            $"Saved VR_LocomotionType = {savedLoco}");

                        // Verify live rig was updated immediately
                        var continuousMove = rig.GetComponentInChildren<ContinuousMoveProvider>(true);
                        var leftMgr = rig.transform.Find("Camera Offset/Left Controller")?.GetComponent<ControllerInputActionManager>()
                                   ?? rig.GetComponentInChildren<ControllerInputActionManager>(true);

                        bool expectedContinuous = (savedLoco == 1);
                        bool isMoveActive = continuousMove != null && continuousMove.enabled && continuousMove.gameObject.activeInHierarchy;
                        AssertTest($"[{sceneName}] Live rig ContinuousMoveProvider matches saved loco ({savedLoco})",
                            isMoveActive == expectedContinuous,
                            $"ContinuousMove enabled={continuousMove?.enabled}, activeInHierarchy={continuousMove?.gameObject.activeInHierarchy}");

                        if (leftMgr != null)
                        {
                            AssertTest($"[{sceneName}] Live rig Left Controller smoothMotionEnabled matches saved loco ({savedLoco})",
                                leftMgr.smoothMotionEnabled == expectedContinuous,
                                $"smoothMotionEnabled = {leftMgr.smoothMotionEnabled}");
                        }
                    }
                    catch (Exception ex)
                    {
                        AssertTest($"[{sceneName}] PauseMenu.OnSaveAndExitSettings live update threw exception", false, ex.ToString());
                    }

                    // Test ResumeGame and PauseGame cycles
                    try
                    {
                        pauseMenu.ResumeGame();
                        AssertTest($"[{sceneName}] PauseMenu.ResumeGame executes without error", true, "");

                        pauseMenu.PauseGame();
                        AssertTest($"[{sceneName}] PauseMenu.PauseGame executes without error", true, "");

                        pauseMenu.ResumeGame();
                        AssertTest($"[{sceneName}] PauseMenu.ResumeGame re-execution succeeds", true, "");
                    }
                    catch (Exception ex)
                    {
                        AssertTest($"[{sceneName}] PauseGame/ResumeGame lifecycle threw exception", false, ex.ToString());
                    }
                }

                // SECTION 3: DoorSceneTransition Locomotion Post-Transition Preservation Test
                sb.AppendLine("\n--- SECTION 3: DOOR SCENE TRANSITION POST-TRANSITION TEST ---");
                {
                    string scenePath = "Assets/Prospector-journey/Tutorial/Tutorial scene.unity";
                    EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                    var rig = GameObject.Find("XR Origin (XR Rig)");

                    // Simulate teleport mode
                    PlayerPrefs.SetInt("VR_LocomotionType", 0);
                    PlayerPrefs.Save();

                    // Simulate DoorSceneTransition post-transition flow:
                    // 1. Enable input managers
                    var actionManagers = UnityEngine.Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Inputs.InputActionManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    foreach (var iam in actionManagers)
                    {
                        if (iam != null && iam.isActiveAndEnabled) iam.EnableInput();
                    }

                    // 2. VRSettingsApplier post-transition call
                    VRSettingsApplier.ApplySettingsToRig(rig);

                    var continuousMove = rig.GetComponentInChildren<ContinuousMoveProvider>(true);
                    var leftMgr = rig.transform.Find("Camera Offset/Left Controller")?.GetComponent<ControllerInputActionManager>()
                               ?? rig.GetComponentInChildren<ControllerInputActionManager>(true);

                    AssertTest("DoorSceneTransition preserves Teleport mode (ContinuousMove disabled)",
                        continuousMove != null && (!continuousMove.enabled || !continuousMove.gameObject.activeInHierarchy),
                        $"ContinuousMove enabled={continuousMove?.enabled}");

                    AssertTest("DoorSceneTransition preserves Teleport mode (Left smoothMotionEnabled == false)",
                        leftMgr != null && leftMgr.smoothMotionEnabled == false,
                        $"Left smoothMotionEnabled={leftMgr?.smoothMotionEnabled}");

                    // Now simulate continuous mode
                    PlayerPrefs.SetInt("VR_LocomotionType", 1);
                    PlayerPrefs.Save();
                    VRSettingsApplier.ApplySettingsToRig(rig);

                    AssertTest("DoorSceneTransition preserves Continuous mode (ContinuousMove enabled)",
                        continuousMove != null && continuousMove.enabled && continuousMove.gameObject.activeInHierarchy,
                        $"ContinuousMove enabled={continuousMove?.enabled}");

                    AssertTest("DoorSceneTransition preserves Continuous mode (Left smoothMotionEnabled == true)",
                        leftMgr != null && leftMgr.smoothMotionEnabled == true,
                        $"Left smoothMotionEnabled={leftMgr?.smoothMotionEnabled}");
                }

                // SECTION 4: TunnelingVignetteController Comfort Mechanics Test
                sb.AppendLine("\n--- SECTION 4: TUNNELING VIGNETTE CONTROLLER COMFORT MECHANICS ---");
                foreach (string scenePath in scenes)
                {
                    string sceneName = Path.GetFileNameWithoutExtension(scenePath);
                    EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                    var rig = GameObject.Find("XR Origin (XR Rig)");
                    if (rig == null) continue;

                    var vignette = rig.GetComponentInChildren<TunnelingVignetteController>(true);
                    AssertTest($"[{sceneName}] TunnelingVignetteController exists on rig", vignette != null, $"Found: {vignette}");

                    if (vignette != null)
                    {
                        var providers = vignette.locomotionVignetteProviders;
                        AssertTest($"[{sceneName}] Vignette providers list is not null", providers != null, $"Count: {providers?.Count}");

                        var continuousTurn = rig.GetComponentInChildren<ContinuousTurnProvider>(true);
                        var continuousMove = rig.GetComponentInChildren<ContinuousMoveProvider>(true);

                        bool hasTurnProvider = false;
                        bool hasMoveProvider = false;
                        if (providers != null)
                        {
                            foreach (var p in providers)
                            {
                                if (p.locomotionProvider == continuousTurn) hasTurnProvider = true;
                                if (p.locomotionProvider == continuousMove) hasMoveProvider = true;
                            }
                        }

                        // Run VRSettingsApplier to verify dynamic registration
                        VRSettingsApplier.ApplySettingsToRig(rig);

                        providers = vignette.locomotionVignetteProviders;
                        bool hasTurnPostApplier = false;
                        bool hasMovePostApplier = false;
                        if (providers != null)
                        {
                            foreach (var p in providers)
                            {
                                if (p.locomotionProvider == continuousTurn) hasTurnPostApplier = true;
                                if (p.locomotionProvider == continuousMove) hasMovePostApplier = true;
                            }
                        }

                        AssertTest($"[{sceneName}] Vignette has ContinuousTurnProvider registered",
                            hasTurnPostApplier,
                            $"TurnProvider registered={hasTurnPostApplier}");

                        AssertTest($"[{sceneName}] Vignette has MoveProvider registered",
                            hasMoveProvider || hasMovePostApplier,
                            $"MoveProvider registered={hasMoveProvider || hasMovePostApplier}");
                    }
                }

                // SECTION 5: Teleportation Areas, Reticles, and Anchor Colliders
                sb.AppendLine("\n--- SECTION 5: TELEPORTATION SURFACES, RETICLES & ANCHORS ---");
                {
                    // Mainmenu: Camp_Ground TeleportationArea & Custom Reticle
                    EditorSceneManager.OpenScene("Assets/Prospector-journey/Mainmenu/Mainmenu scene.unity", OpenSceneMode.Single);
                    var campGround = GameObject.Find("Camp_Ground");
                    AssertTest("[Mainmenu] Camp_Ground exists", campGround != null, "");
                    if (campGround != null)
                    {
                        var teleArea = campGround.GetComponent<TeleportationArea>();
                        AssertTest("[Mainmenu] Camp_Ground has TeleportationArea", teleArea != null, "");
                        if (teleArea != null)
                        {
                            bool hasTeleportBit = (teleArea.interactionLayers.value & (1 << 31)) != 0;
                            AssertTest("[Mainmenu] Camp_Ground interactionLayers has bit 31 (Teleport)", hasTeleportBit, $"Layer mask: {teleArea.interactionLayers.value}");
                            AssertTest("[Mainmenu] Camp_Ground has custom reticle assigned", teleArea.customReticle != null, $"Reticle: {teleArea.customReticle}");
                        }
                    }

                    // Tutorial: Anchor_Entrance BoxCollider & Environment2 TeleportationArea
                    EditorSceneManager.OpenScene("Assets/Prospector-journey/Tutorial/Tutorial scene.unity", OpenSceneMode.Single);
                    var anchorEntrance = GameObject.Find("Anchor_Entrance");
                    AssertTest("[Tutorial] Anchor_Entrance exists", anchorEntrance != null, "");
                    if (anchorEntrance != null)
                    {
                        var col = anchorEntrance.GetComponent<Collider>();
                        AssertTest("[Tutorial] Anchor_Entrance has Collider", col != null, $"Collider: {col}");
                        var teleAnchor = anchorEntrance.GetComponent<TeleportationAnchor>();
                        AssertTest("[Tutorial] Anchor_Entrance has TeleportationAnchor", teleAnchor != null, $"Anchor: {teleAnchor}");
                    }

                    var env2 = GameObject.Find("Environment2");
                    AssertTest("[Tutorial] Environment2 exists", env2 != null, "");
                    if (env2 != null)
                    {
                        var teleArea = env2.GetComponent<TeleportationArea>();
                        AssertTest("[Tutorial] Environment2 has TeleportationArea", teleArea != null, "");
                        if (teleArea != null)
                        {
                            AssertTest("[Tutorial] Environment2 has custom reticle assigned", teleArea.customReticle != null, $"Reticle: {teleArea.customReticle}");
                            AssertTest("[Tutorial] Environment2 has registered terrain colliders", teleArea.colliders != null && teleArea.colliders.Count > 0, $"Colliders count: {teleArea.colliders?.Count}");
                        }
                    }

                    var anchorPier = GameObject.Find("Anchor_Pier");
                    if (anchorPier != null)
                    {
                        var teleAnchor = anchorPier.GetComponent<TeleportationAnchor>();
                        bool hasBit31 = teleAnchor != null && (teleAnchor.interactionLayers.value & (1 << 31)) != 0;
                        AssertTest("[Tutorial] Anchor_Pier has bit 31 (Teleport)", hasBit31, $"Mask: {teleAnchor?.interactionLayers.value}");
                    }

                    var anchorPond = GameObject.Find("Anchor_Pond");
                    if (anchorPond != null)
                    {
                        var teleAnchor = anchorPond.GetComponent<TeleportationAnchor>();
                        bool hasBit31 = teleAnchor != null && (teleAnchor.interactionLayers.value & (1 << 31)) != 0;
                        AssertTest("[Tutorial] Anchor_Pond has bit 31 (Teleport)", hasBit31, $"Mask: {teleAnchor?.interactionLayers.value}");
                    }
                }

                // SECTION 6: Main Menu Return & Canvas Eye-Level Height Verification
                sb.AppendLine("\n--- SECTION 6: MAIN MENU RETURN & CANVAS EYE-LEVEL HEIGHT VERIFICATION ---");
                {
                    // Check Main Menu Canvas
                    EditorSceneManager.OpenScene("Assets/Prospector-journey/Mainmenu/Mainmenu scene.unity", OpenSceneMode.Single);
                    var canvasObj = GameObject.Find("VR_MainMenu_Canvas");
                    AssertTest("[Mainmenu] VR_MainMenu_Canvas exists", canvasObj != null, "");

                    if (canvasObj != null)
                    {
                        var rt = canvasObj.GetComponent<RectTransform>();
                        var ctrl = canvasObj.GetComponent<MainMenuVRController>();

                        bool rtYOk = rt != null && rt.localPosition.y >= 1.40f;
                        AssertTest("[Mainmenu] VR_MainMenu_Canvas is positioned at eye level (Y >= 1.40m)", rtYOk,
                            rt != null ? $"LocalPos=({rt.localPosition.x:F2}, {rt.localPosition.y:F2}, {rt.localPosition.z:F2})" : "Missing RT");

                        bool ctrlStationaryOk = ctrl != null && ctrl.StationaryWorldPosition.y >= 1.40f;
                        AssertTest("[Mainmenu] MainMenuVRController stationary position is at eye level", ctrlStationaryOk,
                            ctrl != null ? $"StationaryPos={ctrl.StationaryWorldPosition}" : "Missing Controller");

                        // Simulate cold-start tracking delay (camera Y=0 when scene loads)
                        if (ctrl != null && rt != null)
                        {
                            rt.position = new Vector3(0f, 0f, 1.85f); // submerged artificially
                            ctrl.SnapToFront();
                            bool rescued = rt.position.y >= 1.40f;
                            AssertTest("[Mainmenu] Cold-Start Rescue: Canvas at Y=0 rescued to eye level (>=1.40m)", rescued,
                                $"Rescued Y={rt.position.y:F2}m");
                        }
                    }

                    // Check Room Scene Pause Menu
                    EditorSceneManager.OpenScene("Assets/Prospector-journey/Room/Room scene.unity", OpenSceneMode.Single);
                    var roomPause = UnityEngine.Object.FindAnyObjectByType<PauseMenuController>();
                    AssertTest("[Room] PauseMenuController exists", roomPause != null, "");
                    if (roomPause != null)
                    {
                        var so = new SerializedObject(roomPause);
                        string targetScene = so.FindProperty("mainMenuScene")?.stringValue;
                        AssertTest("[Room] PauseMenuController targets 'Mainmenu scene'", targetScene == "Mainmenu scene", $"Target: '{targetScene}'");
                    }
                }
            }
            finally
            {
                // Restore original PlayerPrefs
                PlayerPrefs.SetInt("VR_LocomotionType", origLoco);
                PlayerPrefs.SetInt("VR_TurnType", origTurn);
                PlayerPrefs.SetInt("VR_SnapTurn", origSnap);
                PlayerPrefs.Save();
            }

            sb.AppendLine();
            sb.AppendLine("================================================================================");
            sb.AppendLine($"   AUDIT SUMMARY: Total: {totalTests} | Passed: {passedTests} | Failed: {failedTests}");
            sb.AppendLine($"   VERDICT: {(failedTests == 0 ? "PASSED (100% SUCCESS)" : "FAILED (BUGS DETECTED)")}");
            sb.AppendLine("================================================================================");

            string reportContent = sb.ToString();
            Debug.Log(reportContent);

            try
            {
                string dir = Path.GetDirectoryName(LogFilePath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(LogFilePath, reportContent, Encoding.UTF8);
                Debug.Log($"[VRLocomotionStressVerifier] Audit written to {LogFilePath}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VRLocomotionStressVerifier] Failed to write log file: {ex}");
            }
        }
    }
}
