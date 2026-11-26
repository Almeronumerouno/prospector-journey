using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace ProspectorJourney.UI
{
    /// <summary>
    /// Applies player preferences for Turn Type (Snap vs Continuous)
    /// and Locomotion Type (Teleport vs Continuous Move) to the XR Origin rig.
    /// Handles both LocomotionProvider components/GameObjects and ControllerInputActionManager state.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class VRSettingsApplier : MonoBehaviour
    {
        private void Awake()
        {
            ApplySettingsToRig(gameObject);
        }

        private void Start()
        {
            ApplySettingsToRig(gameObject);
        }

        public static void ApplyCurrentSettings()
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("Audio_Volume", 1f));

            var rig = GameObject.Find("XR Origin (XR Rig)");
            if (rig == null)
            {
                var origin = Object.FindAnyObjectByType<XROrigin>();
                if (origin != null) rig = origin.gameObject;
            }

            if (rig != null)
            {
                ApplySettingsToRig(rig);
            }
            else
            {
                Debug.LogWarning("[VRSettingsApplier] No XR Origin rig found in scene to apply settings.");
            }
        }

        public static void ApplySettingsToRig(GameObject rigObject)
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("Audio_Volume", 1f));
            if (rigObject == null) return;

            int turnType = PlayerPrefs.GetInt("VR_TurnType", PlayerPrefs.GetInt("VR_SnapTurn", 1) == 1 ? 0 : 1);
            int locoType = PlayerPrefs.GetInt("VR_LocomotionType", 1); // 0 = Teleport, 1 = Continuous

            // 1. Locate providers directly via components
            var snapTurn = rigObject.GetComponentInChildren<SnapTurnProvider>(true);
            var continuousTurn = rigObject.GetComponentInChildren<ContinuousTurnProvider>(true);
            var continuousMove = rigObject.GetComponentInChildren<ContinuousMoveProvider>(true);
            var teleportation = rigObject.GetComponentInChildren<TeleportationProvider>(true);

            // Locate child transforms as hierarchy fallback
            Transform snapTurnTr = FindLocomotionChild(rigObject.transform, "SnapTurn") ?? FindLocomotionChild(rigObject.transform, "Turn");
            Transform continuousTurnTr = FindLocomotionChild(rigObject.transform, "ContinuousTurn");
            Transform continuousMoveTr = FindLocomotionChild(rigObject.transform, "ContinuousMove") ?? FindLocomotionChild(rigObject.transform, "Move");
            Transform teleportationTr = FindLocomotionChild(rigObject.transform, "Teleportation");

            // 2. Apply Turn Type: 0 = Snap, 1 = Continuous
            if (snapTurn != null) snapTurn.enabled = (turnType == 0);
            if (continuousTurn != null) continuousTurn.enabled = (turnType == 1);

            // Manage GameObject active states cleanly
            if (snapTurn != null && continuousTurn != null && snapTurn.gameObject == continuousTurn.gameObject)
            {
                // Unified Turn GameObject (e.g. Starter Assets in Mainmenu scene)
                snapTurn.gameObject.SetActive(true);
            }
            else
            {
                // Split GameObjects (e.g. Tutorial and Room scenes)
                if (snapTurn != null) snapTurn.gameObject.SetActive(turnType == 0);
                else if (snapTurnTr != null) snapTurnTr.gameObject.SetActive(turnType == 0);

                if (continuousTurn != null) continuousTurn.gameObject.SetActive(turnType == 1);
                else if (continuousTurnTr != null) continuousTurnTr.gameObject.SetActive(turnType == 1);
            }

            // 3. Apply Locomotion Type: 0 = Teleport, 1 = Continuous
            if (teleportation != null)
            {
                teleportation.enabled = true;
                teleportation.gameObject.SetActive(true);
            }
            else if (teleportationTr != null)
            {
                teleportationTr.gameObject.SetActive(true);
            }

            if (continuousMove != null)
            {
                continuousMove.enabled = (locoType == 1);
                if (teleportation == null || continuousMove.gameObject != teleportation.gameObject)
                {
                    continuousMove.gameObject.SetActive(locoType == 1);
                }
                else
                {
                    continuousMove.gameObject.SetActive(true);
                }
            }
            else if (continuousMoveTr != null)
            {
                continuousMoveTr.gameObject.SetActive(locoType == 1);
            }

            // 4. Update ControllerInputActionManager on controllers
            var inputManagers = rigObject.GetComponentsInChildren<ControllerInputActionManager>(true);
            foreach (var mgr in inputManagers)
            {
                if (mgr == null) continue;
                string goName = mgr.gameObject.name;

                if (goName.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // Left controller:
                    // locoType == 1 (Continuous) -> smoothMotionEnabled = true (Move enabled, Teleport disabled)
                    // locoType == 0 (Teleport)   -> smoothMotionEnabled = false (Move disabled, Teleport Mode ENABLED!)
                    mgr.smoothMotionEnabled = (locoType == 1);
                }
                else if (goName.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // Right controller:
                    // turnType == 1 (Continuous) -> smoothTurnEnabled = true
                    // turnType == 0 (Snap)       -> smoothTurnEnabled = false
                    mgr.smoothTurnEnabled = (turnType == 1);
                    mgr.smoothMotionEnabled = false; // Right hand stays ready for turn / teleport
                }
            }

            // 5. Update TunnelingVignetteController: ensure ContinuousTurnProvider is registered
            var vignette = rigObject.GetComponentInChildren<TunnelingVignetteController>(true) ?? Object.FindAnyObjectByType<TunnelingVignetteController>();
            if (vignette == null)
            {
                var cam = Camera.main ?? rigObject.GetComponentInChildren<Camera>(true);
                if (cam != null)
                {
                    var vigChild = cam.transform.Find("TunnelingVignette");
                    if (vigChild != null)
                    {
                        vignette = vigChild.GetComponent<TunnelingVignetteController>() ?? vigChild.gameObject.AddComponent<TunnelingVignetteController>();
                    }
                    else
                    {
                        vignette = cam.GetComponent<TunnelingVignetteController>() ?? cam.gameObject.AddComponent<TunnelingVignetteController>();
                    }
                }
            }

            if (vignette != null)
            {
                var providers = vignette.locomotionVignetteProviders;
                if (providers != null)
                {
                    if (continuousTurn != null)
                    {
                        bool foundTurn = false;
                        foreach (var p in providers)
                        {
                            if (p != null && p.locomotionProvider == continuousTurn)
                            {
                                foundTurn = true;
                                break;
                            }
                        }
                        if (!foundTurn)
                        {
                            providers.Add(new LocomotionVignetteProvider
                            {
                                locomotionProvider = continuousTurn,
                                enabled = true
                            });
                        }
                    }

                    if (continuousMove != null)
                    {
                        bool foundMove = false;
                        foreach (var p in providers)
                        {
                            if (p != null && p.locomotionProvider == continuousMove)
                            {
                                foundMove = true;
                                break;
                            }
                        }
                        if (!foundMove)
                        {
                            providers.Add(new LocomotionVignetteProvider
                            {
                                locomotionProvider = continuousMove,
                                enabled = true
                            });
                        }
                    }
                }
            }

            // 6. Ensure Environment2 terrain colliders are registered with TeleportationArea if in Tutorial scene
            var env2 = GameObject.Find("Environment2");
            if (env2 != null)
            {
                var teleArea = env2.GetComponent<TeleportationArea>();
                if (teleArea != null)
                {
                    var childCols = env2.GetComponentsInChildren<Collider>(true);
                    bool addedAny = false;
                    foreach (var col in childCols)
                    {
                        if (col != null && !col.isTrigger && !teleArea.colliders.Contains(col))
                        {
                            teleArea.colliders.Add(col);
                            addedAny = true;
                        }
                    }
                    if (addedAny && teleArea.interactionManager != null)
                    {
                        teleArea.interactionManager.UnregisterInteractable(teleArea as UnityEngine.XR.Interaction.Toolkit.Interactables.IXRInteractable);
                        teleArea.interactionManager.RegisterInteractable(teleArea as UnityEngine.XR.Interaction.Toolkit.Interactables.IXRInteractable);
                    }
                }
            }

            Debug.Log($"[VRSettingsApplier] Successfully applied to '{rigObject.name}': Turn={(turnType == 0 ? "SNAP" : "CONTINUOUS")} (snapTurn={(snapTurn != null ? snapTurn.enabled.ToString() : "null")}, contTurn={(continuousTurn != null ? continuousTurn.enabled.ToString() : "null")}), Locomotion={(locoType == 0 ? "TELEPORT" : "CONTINUOUS")} (teleport={(teleportation != null ? teleportation.enabled.ToString() : "null")}, contMove={(continuousMove != null ? continuousMove.enabled.ToString() : "null")}, inputManagers={inputManagers.Length})");
        }

        private static Transform FindLocomotionChild(Transform parent, string targetName)
        {
            if (parent == null) return null;
            // 1. Direct child
            var direct = parent.Find(targetName);
            if (direct != null) return direct;

            // 2. Under a "Locomotion" container if present
            var loc = parent.Find("Locomotion");
            if (loc != null)
            {
                var underLoc = loc.Find(targetName);
                if (underLoc != null) return underLoc;
            }

            // 3. Recursive search
            foreach (Transform child in parent)
            {
                if (child.name.Equals(targetName, System.StringComparison.OrdinalIgnoreCase))
                    return child;
                var nested = FindLocomotionChild(child, targetName);
                if (nested != null) return nested;
            }
            return null;
        }
    }
}
