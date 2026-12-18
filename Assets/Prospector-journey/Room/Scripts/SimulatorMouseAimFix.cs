using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace ProspectorJourney.Room
{
    /// <summary>
    /// Desktop XR Interaction Simulator mouse aiming & grab accuracy corrector.
    /// Active ONLY when no real VR headset is running. Fixes:
    /// 1. Disables CurveInteractionCaster stabilization lag & anti-rotation pull in mouse mode.
    /// 2. Extends CurveVisualController laser to the cursor target instead of retracting to a 25cm stub.
    /// 3. Replaces XRInteractionSimulator's trigger-hitting physics raycast with a trigger-free,
    ///    held-object-ignoring raycast (+ tight interactable assist) so the controller ray lands
    ///    accurately on the cursor and routes Grip vs Trigger reliably for grabs and World-Space UI.
    /// </summary>
    [DefaultExecutionOrder(XRInteractionUpdateOrder.k_InteractionSimulator + 1)]
    public class SimulatorMouseAimFix : MonoBehaviour
    {
        private const float MaxAimDistance = 25f;
        private const float EmptyAimDistance = 10f;
        private const float InteractableAssistRadius = 0.028f;
        private const float InteractableAssistMaxDistance = 10f;
        private const int IgnoreRaycastMask = ~(1 << 2);

        private XRInteractionSimulator m_Simulator;
        private XROrigin m_CachedRig;
        private readonly List<NearFarInteractor> m_Interactors = new List<NearFarInteractor>(4);
        private readonly RaycastHit[] m_RayHits = new RaycastHit[32];
        private readonly RaycastHit[] m_SphereHits = new RaycastHit[16];
        private readonly List<RaycastResult> m_UIResults = new List<RaycastResult>(16);
        private PointerEventData m_PointerData;
        private EventSystem m_PointerEventSystem;

        private XRSimulatedController m_LeftSimController;
        private XRSimulatedController m_RightSimController;

        // Cached reflection members on XRInteractionSimulator (populated once)
        private static bool s_ReflectionInit;
        private static FieldInfo s_LeftStateField;
        private static FieldInfo s_RightStateField;
        private static FieldInfo s_LeftEulerField;
        private static FieldInfo s_RightEulerField;
        private static FieldInfo s_HitEndPointField;
        private static FieldInfo s_PrevDistField;
        private static FieldInfo s_RotDeltaField;
        private static FieldInfo s_PerfLeftGripField;
        private static FieldInfo s_PerfLeftTrigField;
        private static FieldInfo s_PerfRightGripField;
        private static FieldInfo s_PerfRightTrigField;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (PlayerBodyCollision.IsRealVRDeviceActive())
                return;

            TryAttachToActiveSimulator();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttachToActiveSimulator();
        }

        public static void TryAttachToActiveSimulator()
        {
            if (PlayerBodyCollision.IsRealVRDeviceActive())
                return;

            var sim = XRInteractionSimulator.instance ?? FindAnyObjectByType<XRInteractionSimulator>();
            if (sim != null)
                EnsureAttached(sim);
        }

        private void Awake()
        {
            m_Simulator = GetComponent<XRInteractionSimulator>();
            EnsureReflection();
        }

        public static void EnsureAttached(XRInteractionSimulator simulator)
        {
            if (simulator == null || PlayerBodyCollision.IsRealVRDeviceActive())
                return;

            var fix = simulator.GetComponent<SimulatorMouseAimFix>();
            if (fix == null)
                fix = simulator.gameObject.AddComponent<SimulatorMouseAimFix>();

            fix.RefreshRigReferences();
        }

        public void RefreshRigReferences()
        {
            if (PlayerBodyCollision.IsRealVRDeviceActive())
                return;

            m_CachedRig = FindAnyObjectByType<XROrigin>();
            m_Interactors.Clear();

            if (m_CachedRig != null)
            {
                m_CachedRig.GetComponentsInChildren(true, m_Interactors);
                ConfigureInteractorsForDesktopMouse();
            }

            RefreshSimulatedControllerDevices();
        }

        private void ConfigureInteractorsForDesktopMouse()
        {
            for (int i = 0; i < m_Interactors.Count; i++)
            {
                var nf = m_Interactors[i];
                if (nf == null) continue;

                // Remove VR tremor stabilization lag so cursor aiming is 1:1 instant
                var farCaster = nf.GetComponentInChildren<CurveInteractionCaster>(true);
                if (farCaster != null)
                {
                    farCaster.enableStabilization = false;
                }

                // Keep visual laser extended to the exact cursor hit point instead of a 25cm stub
                var visual = nf.GetComponentInChildren<CurveVisualController>(true);
                if (visual != null)
                {
                    visual.extendLineToEmptyHit = true;
                    visual.extensionRate = 0f;
                    visual.lineDynamicsMode = LineDynamicsMode.Traditional;
                }
            }
        }

        private void RefreshSimulatedControllerDevices()
        {
            m_LeftSimController = null;
            m_RightSimController = null;

            foreach (var device in InputSystem.devices)
            {
                if (device is XRSimulatedController ctrl && ctrl.added)
                {
                    if (ctrl.name.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0)
                        m_LeftSimController = ctrl;
                    else if (ctrl.name.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0)
                        m_RightSimController = ctrl;
                }
            }
        }

        private void Update()
        {
            if (PlayerBodyCollision.IsRealVRDeviceActive())
                return;

            if (m_Simulator == null)
            {
                m_Simulator = GetComponent<XRInteractionSimulator>();
                if (m_Simulator == null) return;
            }

            if (!m_Simulator.isActiveAndEnabled || !m_Simulator.pointAndClickActive)
                return;

            // Ensure current scene's rig interactors have desktop mouse settings applied
            if (m_CachedRig == null || m_Interactors.Count == 0)
            {
                RefreshRigReferences();
            }

            // Do not fight manual camera rotation (right-click drag or rotation keys)
            if (IsRotationActive())
                return;

            var mouse = Mouse.current;
            if (mouse == null)
                return;

            Camera cam = ResolveCamera();
            if (cam == null)
                return;

            Vector2 screenPos = mouse.position.ReadValue();
            if (screenPos.x < 0f || screenPos.y < 0f || screenPos.x > cam.pixelWidth || screenPos.y > cam.pixelHeight)
                return;

            bool manipLeft = m_Simulator.manipulatingLeftController;
            bool manipRight = m_Simulator.manipulatingRightController;
            if (!manipLeft && !manipRight)
                return;

            Ray camRay = cam.ScreenPointToRay(screenPos);
            bool foundHit = TryFindCursorTarget(camRay, screenPos, out Vector3 targetPoint, out float targetDistance, out bool isWorldUI, out bool isScreenUI, out bool isSimpleInteractable);

            if (isScreenUI)
                return;

            if (!foundHit)
            {
                targetPoint = camRay.GetPoint(EmptyAimDistance);
                targetDistance = EmptyAimDistance;
            }

            if (s_HitEndPointField != null)
                s_HitEndPointField.SetValue(m_Simulator, targetPoint);
            if (s_PrevDistField != null && foundHit)
                s_PrevDistField.SetValue(m_Simulator, targetDistance);

            // Read simulator's current controller states (after XRInteractionSimulator.Update)
            if (s_LeftStateField == null || s_RightStateField == null)
                return;

            var leftState = (XRSimulatedControllerState)s_LeftStateField.GetValue(m_Simulator);
            var rightState = (XRSimulatedControllerState)s_RightStateField.GetValue(m_Simulator);

            bool leftChanged = false;
            bool rightChanged = false;

            if (manipLeft && m_Simulator.leftControllerTransform != null)
            {
                leftChanged |= AimControllerState(ref leftState, m_Simulator.leftControllerTransform, camRay, targetPoint, s_LeftEulerField);
            }

            if (manipRight && m_Simulator.rightControllerTransform != null)
            {
                rightChanged |= AimControllerState(ref rightState, m_Simulator.rightControllerTransform, camRay, targetPoint, s_RightEulerField);
            }

            // Correct click button routing (Trigger for WorldUI or XRSimpleInteractable without XRGrabInteractable,
            // Grip for XRGrabInteractable / 3D objects) on mouse-down frame.
            bool useTrigger = isWorldUI || isSimpleInteractable;
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (manipLeft)
                {
                    ApplyClickButton(ref leftState, useTrigger, s_PerfLeftGripField, s_PerfLeftTrigField);
                    leftChanged = true;
                }
                if (manipRight)
                {
                    ApplyClickButton(ref rightState, useTrigger, s_PerfRightGripField, s_PerfRightTrigField);
                    rightChanged = true;
                }
            }

            if (leftChanged)
            {
                s_LeftStateField.SetValue(m_Simulator, leftState);
                if (m_LeftSimController == null || !m_LeftSimController.added) RefreshSimulatedControllerDevices();
                if (m_LeftSimController != null && m_LeftSimController.added)
                    InputState.Change(m_LeftSimController, leftState);
                if (m_Simulator.leftControllerTransform != null)
                    m_Simulator.leftControllerTransform.localRotation = leftState.deviceRotation;
            }

            if (rightChanged)
            {
                s_RightStateField.SetValue(m_Simulator, rightState);
                if (m_RightSimController == null || !m_RightSimController.added) RefreshSimulatedControllerDevices();
                if (m_RightSimController != null && m_RightSimController.added)
                    InputState.Change(m_RightSimController, rightState);
                if (m_Simulator.rightControllerTransform != null)
                    m_Simulator.rightControllerTransform.localRotation = rightState.deviceRotation;
            }
        }

        private bool IsRotationActive()
        {
            if (Mouse.current != null && Mouse.current.rightButton.isPressed)
                return true;

            if (m_Simulator.toggleMouseInput != null && m_Simulator.toggleMouseInput.ReadIsPerformed())
                return true;

            if (s_RotDeltaField != null)
            {
                var rotDelta = (Vector2)s_RotDeltaField.GetValue(m_Simulator);
                if (rotDelta != Vector2.zero)
                    return true;
            }

            return false;
        }

        private Camera ResolveCamera()
        {
            if (m_Simulator.cameraTransform != null)
            {
                var cam = m_Simulator.cameraTransform.GetComponent<Camera>();
                if (cam != null && cam.isActiveAndEnabled) return cam;
            }

            if (m_CachedRig != null && m_CachedRig.Camera != null && m_CachedRig.Camera.isActiveAndEnabled)
                return m_CachedRig.Camera;

            return Camera.main;
        }

        private bool TryFindCursorTarget(Ray camRay, Vector2 screenPos, out Vector3 targetPoint, out float targetDistance, out bool isWorldUI, out bool isScreenUI, out bool isSimpleInteractable)
        {
            targetPoint = default;
            targetDistance = 0f;
            isWorldUI = false;
            isScreenUI = false;
            isSimpleInteractable = false;

            // 1. Physics raycast strictly ignoring triggers and Ignore Raycast layer
            int hitCount = Physics.RaycastNonAlloc(camRay, m_RayHits, MaxAimDistance, IgnoreRaycastMask, QueryTriggerInteraction.Ignore);
            bool hasPhysHit = false;
            RaycastHit closestPhys = default;
            float closestPhysDist = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                var h = m_RayHits[i];
                if (h.collider == null || h.distance >= closestPhysDist)
                    continue;
                if (IsPartOfHeldObject(h.collider.transform))
                    continue;

                closestPhys = h;
                closestPhysDist = h.distance;
                hasPhysHit = true;
            }

            // 2. UI raycast (World-Space and Screen-Space UI)
            bool hasUIHit = TryRaycastUI(screenPos, out RaycastResult uiResult);
            if (hasUIHit)
            {
                if (uiResult.distance <= 0f)
                {
                    // Screen-space overlay UI
                    isScreenUI = true;
                    return false;
                }

                // Prefer World-Space UI if closer than (or co-planar with) closest solid collider
                if (!hasPhysHit || uiResult.distance <= closestPhysDist + 0.02f)
                {
                    targetPoint = uiResult.worldPosition;
                    targetDistance = uiResult.distance;
                    isWorldUI = true;
                    return true;
                }
            }

            // 3. Direct physics hit — if it's already an interactable, lock directly onto it
            if (hasPhysHit && HasInteractable(closestPhys.collider))
            {
                targetPoint = closestPhys.point;
                targetDistance = closestPhysDist;
                isSimpleInteractable = IsSimpleOnlyInteractable(closestPhys.collider);
                return true;
            }

            // 4. Forgiving tight sphere-cast assist for thin handles / small props right under the cursor
            float maxAssistDist = hasPhysHit ? Mathf.Min(InteractableAssistMaxDistance, closestPhysDist + 0.12f) : InteractableAssistMaxDistance;
            int sphereCount = Physics.SphereCastNonAlloc(camRay, InteractableAssistRadius, m_SphereHits, maxAssistDist, IgnoreRaycastMask, QueryTriggerInteraction.Ignore);
            float bestInteractableDist = float.MaxValue;
            Vector3 bestInteractablePoint = default;
            Collider bestInteractableCollider = null;
            bool foundAssist = false;

            for (int i = 0; i < sphereCount; i++)
            {
                var sh = m_SphereHits[i];
                if (sh.collider == null || sh.distance <= 0f || sh.distance >= bestInteractableDist)
                    continue;
                if (IsPartOfHeldObject(sh.collider.transform))
                    continue;
                if (!HasAssistableInteractable(sh.collider, sh.distance))
                    continue;

                bestInteractableDist = sh.distance;
                bestInteractablePoint = sh.point;
                bestInteractableCollider = sh.collider;
                foundAssist = true;
            }

            if (foundAssist)
            {
                targetPoint = bestInteractablePoint;
                targetDistance = bestInteractableDist;
                isSimpleInteractable = IsSimpleOnlyInteractable(bestInteractableCollider);
                return true;
            }

            if (hasPhysHit)
            {
                targetPoint = closestPhys.point;
                targetDistance = closestPhysDist;
                return true;
            }

            return false;
        }

        private bool TryRaycastUI(Vector2 screenPos, out RaycastResult firstValid)
        {
            firstValid = default;
            var es = EventSystem.current;
            if (es == null) return false;

            if (m_PointerData == null || m_PointerEventSystem != es)
            {
                m_PointerData = new PointerEventData(es);
                m_PointerEventSystem = es;
            }

            m_PointerData.position = screenPos;
            m_UIResults.Clear();
            es.RaycastAll(m_PointerData, m_UIResults);

            for (int i = 0; i < m_UIResults.Count; i++)
            {
                if (m_UIResults[i].gameObject != null && m_UIResults[i].isValid)
                {
                    firstValid = m_UIResults[i];
                    return true;
                }
            }

            return false;
        }

        private bool IsPartOfHeldObject(Transform target)
        {
            if (target == null) return false;

            for (int i = 0; i < m_Interactors.Count; i++)
            {
                var nf = m_Interactors[i];
                if (nf == null || !nf.hasSelection) continue;

                var selected = nf.firstInteractableSelected;
                if (selected != null && selected.transform != null)
                {
                    if (target == selected.transform || target.IsChildOf(selected.transform))
                        return true;
                }
            }

            return false;
        }

        private static bool HasInteractable(Collider col)
        {
            if (col == null) return false;
            var grab = col.GetComponentInParent<XRGrabInteractable>();
            if (grab != null && grab.isActiveAndEnabled) return true;
            var simple = col.GetComponentInParent<XRSimpleInteractable>();
            return simple != null && simple.isActiveAndEnabled;
        }

        private static bool IsSimpleOnlyInteractable(Collider col)
        {
            if (col == null) return false;
            var grab = col.GetComponentInParent<XRGrabInteractable>();
            if (grab != null && grab.isActiveAndEnabled) return false;
            var simple = col.GetComponentInParent<XRSimpleInteractable>();
            return simple != null && simple.isActiveAndEnabled;
        }

        private static bool HasAssistableInteractable(Collider col, float hitDistance)
        {
            if (col == null) return false;
            var simple = col.GetComponentInParent<XRSimpleInteractable>();
            if (simple != null && simple.isActiveAndEnabled) return true;

            var grab = col.GetComponentInParent<XRGrabInteractable>();
            if (grab != null && grab.isActiveAndEnabled)
            {
                return ProspectorJourney.UI.VRSettingsApplier.IsFarGrabEnabled || hitDistance <= 0.85f;
            }
            return false;
        }

        private bool AimControllerState(ref XRSimulatedControllerState state, Transform controllerTransform, Ray camRay, Vector3 worldTarget, FieldInfo eulerField)
        {
            Transform parent = controllerTransform.parent;
            if (parent == null) return false;

            Vector3 ctrlWorldPos = parent.TransformPoint(state.devicePosition);
            Vector3 worldDir = worldTarget - ctrlWorldPos;

            // If target is behind or almost on top of the controller (e.g. looking straight down at close object),
            // aim along the camera ray direction instead of flipping backwards toward the player.
            if (worldDir.sqrMagnitude < 0.0025f || Vector3.Dot(worldDir, camRay.direction) < 0.05f)
            {
                worldDir = camRay.direction;
            }

            Vector3 localDir = parent.InverseTransformDirection(worldDir).normalized;
            if (localDir.sqrMagnitude < 0.0001f)
                return false;

            Quaternion newRot = Quaternion.LookRotation(localDir, Vector3.up);
            state.deviceRotation = newRot;
            if (eulerField != null)
                eulerField.SetValue(m_Simulator, newRot.eulerAngles);

            return true;
        }

        private void ApplyClickButton(ref XRSimulatedControllerState state, bool useTrigger, FieldInfo perfGripField, FieldInfo perfTrigField)
        {
            if (useTrigger)
            {
                state.grip = 0f;
                state.WithButton(ControllerButton.GripButton, false);
                state.trigger = m_Simulator.triggerAmount;
                state.WithButton(ControllerButton.TriggerButton, true);
                if (perfGripField != null) perfGripField.SetValue(m_Simulator, false);
                if (perfTrigField != null) perfTrigField.SetValue(m_Simulator, true);
            }
            else
            {
                state.trigger = 0f;
                state.WithButton(ControllerButton.TriggerButton, false);
                state.grip = m_Simulator.gripAmount;
                state.WithButton(ControllerButton.GripButton, true);
                if (perfTrigField != null) perfTrigField.SetValue(m_Simulator, false);
                if (perfGripField != null) perfGripField.SetValue(m_Simulator, true);
            }
        }

        private static void EnsureReflection()
        {
            if (s_ReflectionInit) return;
            s_ReflectionInit = true;

            const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance;
            Type simType = typeof(XRInteractionSimulator);

            s_LeftStateField = simType.GetField("m_LeftControllerState", Flags);
            s_RightStateField = simType.GetField("m_RightControllerState", Flags);
            s_LeftEulerField = simType.GetField("m_LeftControllerEuler", Flags);
            s_RightEulerField = simType.GetField("m_RightControllerEuler", Flags);
            s_HitEndPointField = simType.GetField("m_HitEndPoint", Flags);
            s_PrevDistField = simType.GetField("m_PreviousRaycastHitDistance", Flags);
            s_RotDeltaField = simType.GetField("m_RotationDeltaValue", Flags);
            s_PerfLeftGripField = simType.GetField("m_PerformingLeftPointAndClickGripInteraction", Flags);
            s_PerfLeftTrigField = simType.GetField("m_PerformingLeftPointAndClickTriggerInteraction", Flags);
            s_PerfRightGripField = simType.GetField("m_PerformingRightPointAndClickGripInteraction", Flags);
            s_PerfRightTrigField = simType.GetField("m_PerformingRightPointAndClickTriggerInteraction", Flags);
        }
    }
}
