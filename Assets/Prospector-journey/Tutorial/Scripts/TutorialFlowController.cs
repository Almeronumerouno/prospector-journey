using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using ProspectorJourney.Room;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ProspectorJourney.Tutorial
{
    public enum TutorialObjectiveStep
    {
        RoomPackTools = -2,
        RoomExitDoor = -1,
        GrabTools = 0,
        ScoopDirt = 1,
        PourIntoPan = 2,
        WashInWater = 3,
        CollectGold = 4,
        Completed = 5
    }

    /// <summary>
    /// Unified, self-contained, replayable Tutorial progression controller across BOTH tutorial scenes:
    /// - Part 1 (Room scene): Step 1 Grab/Pack Shovel & Gold Pan -> Step 2 Exit Cabin Door to Tutorial Pond.
    /// - Part 2 (Tutorial scene): Step 3 Equip Tools -> Step 4 Scoop -> Step 5 Pour -> Step 6 Swirl -> Step 7 Collect Gold -> Finished!
    /// - Guarantees a real Gold Nugget reveal on the first completed pan wash and returns cleanly to Mainmenu scene (or replays from Room scene).
    /// </summary>
    [DisallowMultipleComponent]
    public class TutorialFlowController : MonoBehaviour
    {
        [Header("Scene Navigation")]
        [SerializeField] private string mainMenuSceneName = "Mainmenu scene";
        [SerializeField] private string tutorialSceneName = "Room scene";
        [SerializeField] private float autoReturnDelaySeconds = 6.0f;

        [Header("Visual Assets")]
        [SerializeField] private TMP_FontAsset displayFont;
        [SerializeField] private TMP_FontAsset uiFont;
        [SerializeField] private TMP_FontAsset numberFont;
        [SerializeField] private Sprite cardSprite;
        [SerializeField] private Sprite pillSprite;
        [SerializeField] private Sprite frameSprite;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip stepAdvanceClip;
        [SerializeField] private AudioClip tutorialCompleteClip;

        private readonly List<GoldPanController> m_TrackedPans = new List<GoldPanController>();
        private readonly List<ShovelScoopController> m_TrackedShovels = new List<ShovelScoopController>();
        private readonly List<XRGrabInteractable> m_ToolGrabs = new List<XRGrabInteractable>();

        private TutorialObjectiveStep m_Step = TutorialObjectiveStep.GrabTools;
        private bool m_IsVRMode = false;
        private bool m_IsRoomPhase = false;
        private DoorSceneTransition m_RoomExitDoor;
        private bool m_RoomHasShovel = false;
        private bool m_RoomHasPan = false;
        private bool m_PrevVRConfirmPressed = false;
        private bool m_IsReturning = false;
        private bool m_SpillWarningActive = false;
        private float m_SpillWarningEndTime = -1f;
        private float m_CountdownRemaining = -1f;
        private Coroutine m_PendingFinishCoroutine;

        // Top-Center Objective HUD
        private GameObject m_ObjectiveCanvasGo;
        private CanvasGroup m_ObjectiveGroup;
        private TextMeshProUGUI m_StepBadgeText;
        private TextMeshProUGUI m_ObjectiveTitleText;
        private TextMeshProUGUI m_ObjectiveHintText;
        private Image m_ProgressFillImage;

        // Completion Overlay Card
        private GameObject m_CompleteCanvasGo;
        private CanvasGroup m_CompleteGroup;
        private TextMeshProUGUI m_CountdownText;
        private Button m_ReturnMenuButton;
        private Button m_ReplayButton;

        // Frontier Palette (matches redesigned Assay UI)
        private static readonly Color ColCardBg       = new Color(0.08f, 0.06f, 0.05f, 0.94f);
        private static readonly Color ColBrassFrame   = new Color(0.84f, 0.66f, 0.28f, 1.00f);
        private static readonly Color ColGoldBright   = new Color(1.00f, 0.86f, 0.45f, 1.00f);
        private static readonly Color ColGoldMuted    = new Color(0.78f, 0.67f, 0.48f, 1.00f);
        private static readonly Color ColCream        = new Color(0.98f, 0.95f, 0.90f, 1.00f);
        private static readonly Color ColAmberWarn    = new Color(1.00f, 0.65f, 0.28f, 1.00f);
        private static readonly Color ColProgressBg   = new Color(0.20f, 0.16f, 0.12f, 0.95f);
        private static readonly Color ColProgressFill = new Color(0.95f, 0.77f, 0.24f, 1.00f);
        private static readonly Color ColEmeraldBtn   = new Color(0.14f, 0.54f, 0.31f, 1.00f);
        private static readonly Color ColWalnutBtn    = new Color(0.22f, 0.16f, 0.11f, 1.00f);

        public TutorialObjectiveStep CurrentStep => m_Step;
        public bool IsCompleted => m_Step == TutorialObjectiveStep.Completed;
        public float CountdownRemaining => m_CountdownRemaining;
        public Button ReturnMenuButton => m_ReturnMenuButton;
        public Button ReplayButton => m_ReplayButton;
        public bool IsObjectiveHudVisible => m_ObjectiveCanvasGo != null && m_ObjectiveCanvasGo.activeInHierarchy;
        public bool IsCompletionCardVisible => m_CompleteCanvasGo != null && m_CompleteCanvasGo.activeInHierarchy;

        private void Awake()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            }
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;

            m_IsVRMode = PlayerBodyCollision.IsRealVRDeviceActive();
        }

        private void Start()
        {
            string activeScene = SceneManager.GetActiveScene().name;
            m_IsRoomPhase = activeScene.Equals("Room scene", System.StringComparison.OrdinalIgnoreCase);
            m_Step = m_IsRoomPhase ? TutorialObjectiveStep.RoomPackTools : TutorialObjectiveStep.GrabTools;
            m_IsReturning = false;
            m_CountdownRemaining = -1f;

            if (m_IsRoomPhase)
            {
                m_RoomExitDoor = FindFirstObjectByType<DoorSceneTransition>();
            }
            else
            {
                DiscoverAndHookTools();
                if (ProspectorInventory.Instance != null)
                {
                    ProspectorInventory.Instance.OnInventoryUpdated += HandleInventoryUpdated;
                }
            }

            BuildObjectiveHud();
            if (!m_IsRoomPhase)
            {
                BuildCompletionCard();
            }
            ApplyStepUI(animate: false);
        }

        private void OnDestroy()
        {
            UnhookTools();
            if (ProspectorInventory.Instance != null)
            {
                ProspectorInventory.Instance.OnInventoryUpdated -= HandleInventoryUpdated;
            }
            if (m_ObjectiveGroup != null)
            {
                m_ObjectiveGroup.DOKill();
                m_ObjectiveGroup.transform.DOKill();
            }
            if (m_ProgressFillImage != null) m_ProgressFillImage.DOKill();
            if (m_CompleteGroup != null) m_CompleteGroup.DOKill();
        }

        private bool IsAutomatedPlayModeTestRunning()
        {
            return FindFirstObjectByType<TutorialGoldLoopPlayModeTest>() != null;
        }

        private void DiscoverAndHookTools()
        {
            m_TrackedPans.Clear();
            m_TrackedShovels.Clear();
            m_ToolGrabs.Clear();

            var pans = FindObjectsByType<GoldPanController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var pan in pans)
            {
                if (pan == null) continue;
                pan.SetGuaranteedGoldDrop(true);
                pan.OnDirtPoured += HandleDirtPoured;
                pan.OnGoldRevealed += HandleGoldRevealed;
                pan.OnGoldCollected += HandleGoldCollected;
                pan.OnSandSpilled += HandleSandSpilled;
                m_TrackedPans.Add(pan);

                var grab = pan.GetComponent<XRGrabInteractable>();
                if (grab != null) m_ToolGrabs.Add(grab);
            }

            var shovels = FindObjectsByType<ShovelScoopController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var shovel in shovels)
            {
                if (shovel == null) continue;
                shovel.OnDirtScooped += HandleDirtScooped;
                m_TrackedShovels.Add(shovel);

                var grab = shovel.GetComponent<XRGrabInteractable>();
                if (grab != null) m_ToolGrabs.Add(grab);
            }
        }

        private void UnhookTools()
        {
            foreach (var pan in m_TrackedPans)
            {
                if (pan == null) continue;
                pan.OnDirtPoured -= HandleDirtPoured;
                pan.OnGoldRevealed -= HandleGoldRevealed;
                pan.OnGoldCollected -= HandleGoldCollected;
                pan.OnSandSpilled -= HandleSandSpilled;
            }
            foreach (var shovel in m_TrackedShovels)
            {
                if (shovel == null) continue;
                shovel.OnDirtScooped -= HandleDirtScooped;
            }
        }

        private void Update()
        {
            if (ProspectorJourney.UI.PauseMenuController.IsGamePaused) return;

            if (m_IsRoomPhase)
            {
                UpdateRoomTutorialPhase();
                return;
            }

            if (m_Step == TutorialObjectiveStep.Completed)
            {
                UpdateCompletionCountdown();
                return;
            }

            // Clear temporary spill tip after 3.2s
            if (m_SpillWarningActive && Time.unscaledTime >= m_SpillWarningEndTime)
            {
                m_SpillWarningActive = false;
                ApplyStepUI(animate: false);
            }

            // Poll grab state on Step 1 (GrabTools)
            if (m_Step == TutorialObjectiveStep.GrabTools)
            {
                for (int i = 0; i < m_ToolGrabs.Count; i++)
                {
                    if (m_ToolGrabs[i] != null && m_ToolGrabs[i].isSelected)
                    {
                        AdvanceToStep(TutorialObjectiveStep.ScoopDirt);
                        break;
                    }
                }
            }

            // Live wash progress bar during Step 4 (WashInWater)
            if (m_Step == TutorialObjectiveStep.WashInWater && m_ProgressFillImage != null)
            {
                float bestWash = 0f;
                for (int i = 0; i < m_TrackedPans.Count; i++)
                {
                    var pan = m_TrackedPans[i];
                    if (pan != null && pan.CurrentState == PanState.HasSand)
                    {
                        float washRatio = Mathf.Clamp01(1f - pan.SandProgress);
                        if (washRatio > bestWash) bestWash = washRatio;
                    }
                }
                // Step 6 spans 72% -> 96% on the overall progress bar
                float overall = Mathf.Lerp(0.72f, 0.96f, bestWash);
                m_ProgressFillImage.fillAmount = Mathf.Lerp(m_ProgressFillImage.fillAmount, overall, Time.deltaTime * 8f);
            }
        }

        private void UpdateRoomTutorialPhase()
        {
            if (m_RoomExitDoor == null)
                m_RoomExitDoor = FindFirstObjectByType<DoorSceneTransition>();

            bool hasShovel = false;
            bool hasPan = false;
            if (m_RoomExitDoor != null)
            {
                m_RoomExitDoor.HasRequiredToolsForExit(out hasShovel, out hasPan);
            }
            else if (ProspectorInventory.Instance != null)
            {
                hasShovel = ProspectorInventory.Instance.HasItemInBagOrHand("shovel");
                hasPan = ProspectorInventory.Instance.HasItemInBagOrHand("Gold_Pan");
            }

            bool bothReady = hasShovel && hasPan;
            bool stateChanged = (hasShovel != m_RoomHasShovel) || (hasPan != m_RoomHasPan);
            m_RoomHasShovel = hasShovel;
            m_RoomHasPan = hasPan;

            if (bothReady && m_Step == TutorialObjectiveStep.RoomPackTools)
            {
                AdvanceToStep(TutorialObjectiveStep.RoomExitDoor);
            }
            else if (!bothReady && m_Step == TutorialObjectiveStep.RoomExitDoor)
            {
                m_Step = TutorialObjectiveStep.RoomPackTools;
                ApplyStepUI(animate: false);
            }
            else if (stateChanged && m_Step == TutorialObjectiveStep.RoomPackTools)
            {
                ApplyStepUI(animate: true);
            }
        }

        private void HandleDirtScooped()
        {
            if (m_Step == TutorialObjectiveStep.Completed) return;
            if (m_Step < TutorialObjectiveStep.PourIntoPan)
            {
                AdvanceToStep(TutorialObjectiveStep.PourIntoPan);
            }
        }

        private void HandleDirtPoured()
        {
            if (m_Step == TutorialObjectiveStep.Completed) return;
            if (m_Step < TutorialObjectiveStep.WashInWater)
            {
                AdvanceToStep(TutorialObjectiveStep.WashInWater);
            }
        }

        private void HandleSandSpilled()
        {
            if (m_Step == TutorialObjectiveStep.Completed) return;
            if (m_Step == TutorialObjectiveStep.WashInWater)
            {
                m_Step = TutorialObjectiveStep.ScoopDirt;
                m_SpillWarningActive = true;
                m_SpillWarningEndTime = Time.unscaledTime + 3.5f;
                ApplyStepUI(animate: true);
            }
        }

        private void HandleGoldRevealed(GoldRarityTier tier)
        {
            if (m_Step == TutorialObjectiveStep.Completed) return;
            if (tier.IsEmpty) return;

            m_SpillWarningActive = false;
            AdvanceToStep(TutorialObjectiveStep.CollectGold);
        }

        private void HandleGoldCollected(GoldRarityTier tier)
        {
            if (m_Step == TutorialObjectiveStep.Completed) return;
            if (tier.IsEmpty) return;
            if (IsAutomatedPlayModeTestRunning()) return;

            if (m_PendingFinishCoroutine != null) StopCoroutine(m_PendingFinishCoroutine);
            float wait = 0.85f;
            if (m_TrackedPans.Count > 0 && m_TrackedPans[0] != null && m_TrackedPans[0].Config != null)
                wait = m_TrackedPans[0].Config.goldFlyDuration + 0.25f;

            m_PendingFinishCoroutine = StartCoroutine(CompleteAfterGoldFlight(wait));
        }

        private void HandleInventoryUpdated()
        {
            if (m_Step == TutorialObjectiveStep.Completed) return;
            if (IsAutomatedPlayModeTestRunning()) return;
            var inv = ProspectorInventory.Instance;
            if (inv != null && inv.TotalGoldCollected >= 1)
            {
                CompleteTutorial();
            }
        }

        private IEnumerator CompleteAfterGoldFlight(float delaySeconds)
        {
            yield return new WaitForSeconds(delaySeconds);
            CompleteTutorial();
        }

        public void AdvanceToStep(TutorialObjectiveStep nextStep)
        {
            if (m_Step == TutorialObjectiveStep.Completed || nextStep <= m_Step) return;

            m_Step = nextStep;
            m_SpillWarningActive = false;
            PlaySfx(stepAdvanceClip, 0.72f);
            SendHapticPulse(0.18f, 0.05f);
            ApplyStepUI(animate: true);
        }

        public void CompleteTutorial()
        {
            if (m_Step == TutorialObjectiveStep.Completed) return;
            if (IsAutomatedPlayModeTestRunning()) return;

            if (m_PendingFinishCoroutine != null)
            {
                StopCoroutine(m_PendingFinishCoroutine);
                m_PendingFinishCoroutine = null;
            }

            m_Step = TutorialObjectiveStep.Completed;
            m_CountdownRemaining = Mathf.Max(2.0f, autoReturnDelaySeconds);

            // Release any held tools so hands/lasers are free and nothing blocks the Completion Card
            ReleaseHeldInteractables();
            if (ProspectorInventory.Instance != null && ProspectorInventory.Instance.IsOpen)
            {
                ProspectorInventory.Instance.CloseInventory();
            }

            // Hide top objective HUD smoothly
            if (m_ObjectiveGroup != null && m_ObjectiveCanvasGo != null)
            {
                m_ObjectiveGroup.DOKill();
                m_ObjectiveGroup.DOFade(0f, 0.20f).SetUpdate(true).SetLink(m_ObjectiveCanvasGo).OnComplete(() =>
                {
                    if (m_ObjectiveCanvasGo != null) m_ObjectiveCanvasGo.SetActive(false);
                });
            }

            // Position WorldSpace Completion Card cleanly within camera pitch range so it is never clipped at the top edge
            if (m_CompleteCanvasGo != null && Camera.main != null)
            {
                var compCanvas = m_CompleteCanvasGo.GetComponent<Canvas>();
                if (compCanvas != null)
                {
                    compCanvas.worldCamera = Camera.main;
                    compCanvas.sortingOrder = 600;
                }

                Transform cam = Camera.main.transform;
                Vector3 horizFwd = cam.forward;
                horizFwd.y = 0f;
                if (horizFwd.sqrMagnitude < 0.01f) horizFwd = Vector3.forward;
                horizFwd.Normalize();

                float pitchDeg = Mathf.Asin(Mathf.Clamp(cam.forward.y, -0.99f, 0.99f)) * Mathf.Rad2Deg;
                float clampedPitch = Mathf.Clamp(pitchDeg, -22f, 12f);
                Vector3 aimedFwd = (Quaternion.LookRotation(horizFwd, Vector3.up) * Quaternion.Euler(-clampedPitch, 0f, 0f)) * Vector3.forward;

                m_CompleteCanvasGo.transform.position = cam.position + aimedFwd * 1.38f + Vector3.up * -0.02f;
                m_CompleteCanvasGo.transform.rotation = Quaternion.LookRotation(aimedFwd, Vector3.up);
            }

            if (m_CompleteCanvasGo != null && m_CompleteGroup != null)
            {
                m_CompleteCanvasGo.SetActive(true);
                m_CompleteGroup.alpha = 0f;
                m_CompleteGroup.interactable = true;
                m_CompleteGroup.blocksRaycasts = true;
                m_CompleteGroup.DOKill();
                m_CompleteGroup.DOFade(1f, 0.28f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(m_CompleteCanvasGo);
            }

            if (!m_IsVRMode)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            m_PrevVRConfirmPressed = false;
            UpdateCountdownLabel();
            PlaySfx(tutorialCompleteClip != null ? tutorialCompleteClip : stepAdvanceClip, 0.95f);
            SendHapticPulse(0.45f, 0.14f);
        }

        private void ReleaseHeldInteractables()
        {
            var manager = FindFirstObjectByType<XRInteractionManager>();
            if (manager == null) return;

            var grabs = FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < grabs.Length; i++)
            {
                var grab = grabs[i];
                if (grab == null || !grab.isSelected || grab.interactorsSelecting.Count == 0) continue;

                var interactorsCopy = new List<IXRSelectInteractor>(grab.interactorsSelecting);
                for (int j = 0; j < interactorsCopy.Count; j++)
                {
                    if (interactorsCopy[j] != null)
                        manager.SelectExit(interactorsCopy[j], (IXRSelectInteractable)grab);
                }
            }
        }

        private void UpdateCompletionCountdown()
        {
            if (ProspectorJourney.UI.PauseMenuController.IsGamePaused) return;
            if (m_IsReturning) return;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)
                {
                    ReturnToMainMenuNow();
                    return;
                }
                if (kb.rKey.wasPressedThisFrame)
                {
                    ReplayTutorialNow();
                    return;
                }
            }

            // VR Controller primary button ('A' on right, 'X' on left) confirms Return to Main Menu
            bool vrConfirm = false;
            var rightDev = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (rightDev.isValid && rightDev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool rPri) && rPri)
                vrConfirm = true;
            var leftDev = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (leftDev.isValid && leftDev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool lPri) && lPri)
                vrConfirm = true;

            if (vrConfirm && !m_PrevVRConfirmPressed)
            {
                m_PrevVRConfirmPressed = true;
                ReturnToMainMenuNow();
                return;
            }
            m_PrevVRConfirmPressed = vrConfirm;

            if (m_CountdownRemaining > 0f)
            {
                m_CountdownRemaining -= Time.unscaledDeltaTime;
                UpdateCountdownLabel();
                if (m_CountdownRemaining <= 0f)
                {
                    ReturnToMainMenuNow();
                }
            }
        }

        private void UpdateCountdownLabel()
        {
            if (m_CountdownText == null) return;
            int sec = Mathf.Max(0, Mathf.CeilToInt(m_CountdownRemaining));
            m_CountdownText.text = $"Returning to Main Menu in {sec}s...";
        }

        public void ReturnToMainMenuNow()
        {
            if (m_IsReturning) return;
            m_IsReturning = true;
            Time.timeScale = 1.0f;
            PlaySfx(stepAdvanceClip, 0.8f);
            ResetSimulatorBeforeLoad();
            SceneManager.LoadScene(mainMenuSceneName);
        }

        public void ReplayTutorialNow()
        {
            if (m_IsReturning) return;
            m_IsReturning = true;
            Time.timeScale = 1.0f;
            PlaySfx(stepAdvanceClip, 0.8f);
            ResetSimulatorBeforeLoad();
            string startScene = string.IsNullOrEmpty(tutorialSceneName) ? "Room scene" : tutorialSceneName;
            SceneManager.LoadScene(startScene);
        }

        private static void ResetSimulatorBeforeLoad()
        {
            if (PlayerBodyCollision.IsRealVRDeviceActive()) return;
            VRSimulatorSceneBinder.ResetSimulatedInputDevices();
            var sim = FindAnyObjectByType<UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRInteractionSimulator>();
            if (sim != null)
            {
                VRSimulatorSceneBinder.ResetSimulatorTrackingStates(sim);
            }
        }

        private void ApplyStepUI(bool animate)
        {
            if (m_ObjectiveCanvasGo == null) return;

            int stepNum = Mathf.Clamp((int)m_Step + 3, 1, 7);
            string title;
            string hint;
            float progress;

            switch (m_Step)
            {
                case TutorialObjectiveStep.RoomPackTools:
                    title = "Grab Shovel & Gold Pan";
                    string shovelTag = m_RoomHasShovel ? "<color=#7CFC00>[OK] Shovel</color>" : "[ ] Shovel";
                    string panTag = m_RoomHasPan ? "<color=#7CFC00>[OK] Gold Pan</color>" : "[ ] Gold Pan";
                    hint = $"{shovelTag}   {panTag}  |  Hold both or pack in bag [B]/[Tab].";
                    progress = (m_RoomHasShovel || m_RoomHasPan) ? 0.16f : 0.06f;
                    break;
                case TutorialObjectiveStep.RoomExitDoor:
                    title = "Exit Cabin to Tutorial Pond";
                    hint = "Tools ready! Turn around to the Cabin Door and press [E] (VR: [A] / Trigger).";
                    progress = 0.28f;
                    break;
                case TutorialObjectiveStep.GrabTools:
                    title = "Equip Shovel & Gold Pan";
                    hint = "Open bag [B]/[Tab] to take your tools, or grab spare tools on the pier ahead.";
                    progress = 0.36f;
                    break;
                case TutorialObjectiveStep.ScoopDirt:
                    title = "Scoop Paydirt Along the Shore";
                    hint = m_SpillWarningActive
                        ? "Sand spilled! Scoop fresh gravel and swirl more gently."
                        : "Push the Shovel blade through gravel at the pond edge.";
                    progress = 0.50f;
                    break;
                case TutorialObjectiveStep.PourIntoPan:
                    title = "Pour Gravel Into Gold Pan";
                    hint = "Hold the loaded Shovel over the Gold Pan and tilt to pour.";
                    progress = 0.64f;
                    break;
                case TutorialObjectiveStep.WashInWater:
                    title = "Submerge & Swirl in Pond Water";
                    hint = "Dip the pan just below the water surface and move gently in circles.";
                    progress = 0.72f;
                    break;
                case TutorialObjectiveStep.CollectGold:
                    title = "Gold Discovered!";
                    hint = "Nice work! Collecting your first Gold Nugget into your pouch...";
                    progress = 1.0f;
                    break;
                default:
                    return;
            }

            if (m_StepBadgeText != null)
                m_StepBadgeText.text = $"TUTORIAL   |   STEP {stepNum} OF 7";
            if (m_ObjectiveTitleText != null)
                m_ObjectiveTitleText.text = title;
            if (m_ObjectiveHintText != null)
            {
                m_ObjectiveHintText.text = hint;
                m_ObjectiveHintText.color = m_SpillWarningActive ? ColAmberWarn : ColCream;
            }
            if (m_ProgressFillImage != null)
            {
                m_ProgressFillImage.DOKill();
                m_ProgressFillImage.DOFillAmount(progress, animate ? 0.30f : 0f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(m_ObjectiveCanvasGo);
            }

            if (animate && m_ObjectiveGroup != null)
            {
                m_ObjectiveGroup.transform.DOKill();
                m_ObjectiveGroup.transform.localScale = Vector3.one * 0.97f;
                m_ObjectiveGroup.transform.DOScale(Vector3.one, 0.20f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(m_ObjectiveCanvasGo);
            }
        }

        // =========================================================================
        // UI BUILDERS (Desktop ScreenSpaceOverlay + VR Stereo WorldSpace)
        // =========================================================================
        private void BuildObjectiveHud()
        {
            m_ObjectiveCanvasGo = new GameObject("[Tutorial_Objective_HUD]", typeof(RectTransform));
            m_ObjectiveCanvasGo.transform.SetParent(transform, false);

            var canvas = m_ObjectiveCanvasGo.AddComponent<Canvas>();
            canvas.sortingOrder = 420;
            canvas.overrideSorting = true;

            if (m_IsVRMode)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                var rootRt = m_ObjectiveCanvasGo.GetComponent<RectTransform>();
                rootRt.sizeDelta = new Vector2(740f, 132f);
                rootRt.localScale = Vector3.one * 0.00050f;
                if (Camera.main != null)
                {
                    m_ObjectiveCanvasGo.transform.SetParent(Camera.main.transform, false);
                    m_ObjectiveCanvasGo.transform.localPosition = new Vector3(0f, 0.21f, 0.82f);
                    m_ObjectiveCanvasGo.transform.localRotation = Quaternion.Euler(-8f, 0f, 0f);
                }
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = m_ObjectiveCanvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            var cardGo = AddStyledImage("Objective_Card", m_ObjectiveCanvasGo.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                m_IsVRMode ? Vector2.zero : new Vector2(0f, -22f),
                new Vector2(680f, 118f), ColCardBg, cardSprite, sliced: true, raycast: false);
            m_ObjectiveGroup = cardGo.AddComponent<CanvasGroup>();
            m_ObjectiveGroup.alpha = 1f;
            m_ObjectiveGroup.interactable = false;
            m_ObjectiveGroup.blocksRaycasts = false;

            AddStyledImage("Brass_Frame", cardGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, ColBrassFrame, frameSprite, sliced: true, raycast: false);

            m_StepBadgeText = AddTMP("StepBadge", cardGo.transform,
                new Vector2(0f, 0.70f), new Vector2(1f, 0.96f), new Vector2(24f, 0f), new Vector2(-24f, 0f),
                "TUTORIAL   |   STEP 1 OF 7", 15f, FontStyles.Bold, ColGoldMuted, TextAlignmentOptions.MidlineLeft, uiFont);

            m_ObjectiveTitleText = AddTMP("ObjectiveTitle", cardGo.transform,
                new Vector2(0f, 0.40f), new Vector2(1f, 0.74f), new Vector2(24f, 0f), new Vector2(-24f, 0f),
                "Pick Up Shovel & Gold Pan", 25f, FontStyles.Bold, ColGoldBright, TextAlignmentOptions.MidlineLeft, displayFont);

            m_ObjectiveHintText = AddTMP("ObjectiveHint", cardGo.transform,
                new Vector2(0f, 0.16f), new Vector2(1f, 0.44f), new Vector2(24f, 0f), new Vector2(-24f, 0f),
                "Walk to the wooden pier and grab your prospecting tools.", 17f, FontStyles.Normal, ColCream, TextAlignmentOptions.MidlineLeft, uiFont);

            // Progress Bar Track + Fill
            var barBg = AddStyledImage("Progress_Track", cardGo.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 10f), new Vector2(-48f, 8f), ColProgressBg, pillSprite, sliced: true, raycast: false);
            var barBgRt = barBg.GetComponent<RectTransform>();
            barBgRt.offsetMin = new Vector2(24f, 10f);
            barBgRt.offsetMax = new Vector2(-24f, 18f);

            var fillGo = new GameObject("Progress_Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(barBg.transform, false);
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            m_ProgressFillImage = fillGo.GetComponent<Image>();
            m_ProgressFillImage.color = ColProgressFill;
            m_ProgressFillImage.raycastTarget = false;
            if (pillSprite != null) m_ProgressFillImage.sprite = pillSprite;
            m_ProgressFillImage.type = Image.Type.Filled;
            m_ProgressFillImage.fillMethod = Image.FillMethod.Horizontal;
            m_ProgressFillImage.fillOrigin = 0;
            m_ProgressFillImage.fillAmount = 0.08f;
        }

        private void BuildCompletionCard()
        {
            m_CompleteCanvasGo = new GameObject("[Tutorial_Complete_Card]", typeof(RectTransform));
            m_CompleteCanvasGo.layer = 5;
            m_CompleteCanvasGo.transform.SetParent(transform, false);

            var canvas = m_CompleteCanvasGo.AddComponent<Canvas>();
            canvas.sortingOrder = 520;
            canvas.overrideSorting = true;

            // Always use WorldSpace with TrackedDeviceGraphicRaycaster + GraphicRaycaster so buttons are clickable
            // via both VR laser AND Desktop XR Interaction Simulator mouse ray (ScreenSpaceOverlay is blocked when simulator disables mouse UI input).
            canvas.renderMode = RenderMode.WorldSpace;
            if (Camera.main != null) canvas.worldCamera = Camera.main;
            var rt = m_CompleteCanvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(740f, 360f);
            rt.localScale = Vector3.one * 0.00102f;
            m_CompleteCanvasGo.AddComponent<GraphicRaycaster>();
            var xrRay = m_CompleteCanvasGo.AddComponent<TrackedDeviceGraphicRaycaster>();
            xrRay.checkFor3DOcclusion = false;

            var cardGo = AddStyledImage("Complete_Panel", m_CompleteCanvasGo.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(720f, 344f), ColCardBg, cardSprite, sliced: true, raycast: true);
            m_CompleteGroup = cardGo.AddComponent<CanvasGroup>();
            m_CompleteGroup.alpha = 0f;

            AddStyledImage("Complete_BrassFrame", cardGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, ColBrassFrame, frameSprite, sliced: true, raycast: false);

            AddTMP("Badge", cardGo.transform,
                new Vector2(0f, 0.78f), new Vector2(1f, 0.94f), new Vector2(28f, 0f), new Vector2(-28f, 0f),
                "PROSPECTOR TRAINING FINISHED", 16f, FontStyles.Bold, ColGoldMuted, TextAlignmentOptions.Center, uiFont);

            AddTMP("Title", cardGo.transform,
                new Vector2(0f, 0.58f), new Vector2(1f, 0.80f), new Vector2(28f, 0f), new Vector2(-28f, 0f),
                "TUTORIAL COMPLETE!", 40f, FontStyles.Bold, ColGoldBright, TextAlignmentOptions.Center, displayFont);

            AddTMP("Summary", cardGo.transform,
                new Vector2(0f, 0.36f), new Vector2(1f, 0.58f), new Vector2(44f, 0f), new Vector2(-44f, 0f),
                "You found your first Gold Nugget! You're ready to prospect the river and sell your gold in the village.",
                21f, FontStyles.Normal, ColCream, TextAlignmentOptions.Center, uiFont, wrap: true);

            m_CountdownText = AddTMP("Countdown", cardGo.transform,
                new Vector2(0f, 0.24f), new Vector2(1f, 0.36f), new Vector2(28f, 0f), new Vector2(-28f, 0f),
                "Returning to Main Menu in 6s...", 18f, FontStyles.Bold, ColGoldBright, TextAlignmentOptions.Center, numberFont);

            // Button 1: Return to Main Menu (Primary Emerald)
            var menuBtnGo = AddStyledImage("Btn_ReturnMainMenu", cardGo.transform,
                new Vector2(0.06f, 0.06f), new Vector2(0.52f, 0.22f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, ColEmeraldBtn, pillSprite, sliced: true, raycast: true);
            var menuRt = menuBtnGo.GetComponent<RectTransform>();
            menuRt.offsetMin = Vector2.zero; menuRt.offsetMax = Vector2.zero;
            m_ReturnMenuButton = menuBtnGo.AddComponent<Button>();
            ConfigureButtonTint(m_ReturnMenuButton);
            m_ReturnMenuButton.onClick.AddListener(ReturnToMainMenuNow);
            AddTMP("Label", menuBtnGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "MAIN MENU  [E]", 21f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, uiFont);

            // Button 2: Replay Tutorial (Secondary Walnut)
            var replayBtnGo = AddStyledImage("Btn_ReplayTutorial", cardGo.transform,
                new Vector2(0.55f, 0.06f), new Vector2(0.94f, 0.22f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, ColWalnutBtn, pillSprite, sliced: true, raycast: true);
            var repRt = replayBtnGo.GetComponent<RectTransform>();
            repRt.offsetMin = Vector2.zero; repRt.offsetMax = Vector2.zero;
            m_ReplayButton = replayBtnGo.AddComponent<Button>();
            ConfigureButtonTint(m_ReplayButton);
            m_ReplayButton.onClick.AddListener(ReplayTutorialNow);
            AddStyledImage("Replay_Frame", replayBtnGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.84f, 0.66f, 0.28f, 0.55f), frameSprite, sliced: true, raycast: false);
            AddTMP("Label", replayBtnGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "REPLAY  [R]", 21f, FontStyles.Bold, ColGoldBright, TextAlignmentOptions.Center, uiFont);

            m_CompleteCanvasGo.SetActive(false);
        }

        private GameObject AddStyledImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta, Color color, Sprite sprite, bool sliced, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            }
            return go;
        }

        private TextMeshProUGUI AddTMP(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
            string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions align, TMP_FontAsset preferredFont, bool wrap = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset f = preferredFont != null ? preferredFont : (uiFont != null ? uiFont : TMP_Settings.defaultFontAsset);
            if (f != null) tmp.font = f;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            return tmp;
        }

        private static void ConfigureButtonTint(Button btn)
        {
            var c = btn.colors;
            c.normalColor = Color.white;
            c.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            c.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            c.selectedColor = Color.white;
            c.fadeDuration = 0.08f;
            btn.colors = c;
        }

        private void PlaySfx(AudioClip clip, float volume)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip, volume);
        }

        private static void SendHapticPulse(float amplitude, float duration)
        {
            var r = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (r.isValid && r.TryGetHapticCapabilities(out var rc) && rc.supportsImpulse)
                r.SendHapticImpulse(0, amplitude, duration);
            var l = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (l.isValid && l.TryGetHapticCapabilities(out var lc) && lc.supportsImpulse)
                l.SendHapticImpulse(0, amplitude * 0.75f, duration);
        }
    }
}
