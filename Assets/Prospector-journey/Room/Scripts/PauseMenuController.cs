using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;
using UnityEngine.XR;

namespace ProspectorJourney.UI
{
    /// <summary>
    /// Controls the in-game Pause UI for Room and Tutorial scenes.
    /// Provides Resume, Game Options (identik plek ketiplek dengan Main Menu), and Quit to Main Menu.
    /// Freezes gameplay physics/locomotion using Time.timeScale and spatial VR positioning.
    /// </summary>
    public class PauseMenuController : MonoBehaviour
    {
        public static PauseMenuController Instance { get; private set; }
        public static bool IsGamePaused { get; private set; }

        public enum TurnTypeOption { Snap = 0, Continuous = 1 }
        public enum LocomotionTypeOption { Teleport = 0, Continuous = 1 }

        [Header("UI Panels")]
        [Tooltip("Root canvas GameObject that appears when paused.")]
        [SerializeField] private GameObject pauseMenuCanvas;
        [Tooltip("Main pause menu panel (Resume, Options, Quit).")]
        [SerializeField] private GameObject pausePanel;
        [Tooltip("Game Options panel (Turn Type, Locomotion Type, Save & Exit).")]
        [SerializeField] private GameObject settingsPanel;
        [Tooltip("Follow-Head Quit Confirmation panel with Yes/Cancel buttons.")]
        [SerializeField] private GameObject confirmQuitPanel;

        [Header("Main Pause Buttons")]
        [SerializeField] private Button btnResume;
        [SerializeField] private Button btnGameOptions;
        [SerializeField] private Button btnQuit;

        [Header("Confirm Quit Dialog Buttons")]
        [SerializeField] private Button btnConfirmQuitYes;
        [SerializeField] private Button btnConfirmQuitCancel;

        [Header("Game Options UI (Turn, Locomotion, Audio & Far Grab)")]
        [SerializeField] private TextMeshProUGUI turnTypeText;
        [SerializeField] private TextMeshProUGUI locomotionTypeText;
        [SerializeField] private TextMeshProUGUI audioVolumeText;
        [SerializeField] private TextMeshProUGUI farGrabText;
        [SerializeField] private Button turnPrevButton;
        [SerializeField] private Button turnNextButton;
        [SerializeField] private Button locomotionPrevButton;
        [SerializeField] private Button locomotionNextButton;
        [SerializeField] private Button audioPrevButton;
        [SerializeField] private Button audioNextButton;
        [SerializeField] private Button farGrabPrevButton;
        [SerializeField] private Button farGrabNextButton;
        [SerializeField] private Button saveAndExitButton;

        [Header("Spatial VR Follow Settings")]
        [Tooltip("Reference to the VR camera. Defaults to Camera.main.")]
        [SerializeField] private Transform targetCamera;
        [Tooltip("Distance in front of the camera when spawned.")]
        [SerializeField] private float followDistance = 1.45f;
        [Tooltip("Height offset relative to camera eye level.")]
        [SerializeField] private float heightOffset = 0.0f;
        [Tooltip("Enable smooth VR follow when player turns their head.")]
        [SerializeField] private bool enableLazyFollow = true;
        [SerializeField] private float deadzoneAngle = 22f;
        [SerializeField] private float catchUpThreshold = 2.0f;
        [SerializeField] private float followSpeed = 4.0f;
        [SerializeField] private float heightSpeed = 3.5f;

        [Header("Obstacle Avoidance & Comfort")]
        [SerializeField] private bool enableObstacleAvoidance = true;
        [SerializeField] private float obstacleBuffer = 0.22f;
        [SerializeField] private float minFollowDistance = 0.65f;
        [SerializeField, Range(0.5f, 1.2f)] private float comfortScaleFactor = 0.84f;

        [Header("Audio SFX")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip hoverClip;
        [SerializeField] private AudioClip clickClip;

        [Header("Scene Navigation")]
        [SerializeField] private string mainMenuScene = "Mainmenu scene";

        public bool IsMenuMoving { get; private set; }

        private TurnTypeOption currentTurnType = TurnTypeOption.Snap;
        private LocomotionTypeOption currentLocomotionType = LocomotionTypeOption.Teleport;
        private int currentAudioPercent = 100;
        private bool currentFarGrabEnabled = true;

        private Vector3 currentHorizontalFacing = Vector3.forward;
        private bool isCatchingUp = false;
        private Vector3 lastPosition;
        private bool m_PrevMenuPressed = false;
        private Vector3 m_CanvasBaseScale = Vector3.one * 0.00165f;
        private CanvasGroup m_PauseCanvasGroup;
        private CanvasGroup m_ConfirmCanvasGroup;
        private float m_CurrentEffectiveDist = 1.35f;

        public bool IsConfirmQuitOpen => confirmQuitPanel != null && confirmQuitPanel.activeSelf;

        private void Awake()
        {
            Instance = this;
            IsGamePaused = false;
            Time.timeScale = 1.0f;

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                }
            }
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f; // 2D clean stereo UI audio
            audioSource.ignoreListenerPause = true;

            LoadSettings();
            BindButtons();

            // Cache base scale and CanvasGroups for DOTween animations
            if (pauseMenuCanvas != null)
            {
                m_CanvasBaseScale = pauseMenuCanvas.transform.localScale;
                m_PauseCanvasGroup = pauseMenuCanvas.GetComponent<CanvasGroup>();
                if (m_PauseCanvasGroup == null) m_PauseCanvasGroup = pauseMenuCanvas.AddComponent<CanvasGroup>();
            }
            if (confirmQuitPanel != null)
            {
                m_ConfirmCanvasGroup = confirmQuitPanel.GetComponent<CanvasGroup>();
                if (m_ConfirmCanvasGroup == null) m_ConfirmCanvasGroup = confirmQuitPanel.AddComponent<CanvasGroup>();
            }

            // Default state: canvas inactive, pause panel ready
            if (pausePanel != null) pausePanel.SetActive(true);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (confirmQuitPanel != null) confirmQuitPanel.SetActive(false);
            if (pauseMenuCanvas != null) pauseMenuCanvas.SetActive(false);
        }

        private void Start()
        {
            if (targetCamera == null)
            {
                var cam = Camera.main;
                if (cam != null) targetCamera = cam.transform;
            }

            var canvas = pauseMenuCanvas != null ? pauseMenuCanvas.GetComponent<Canvas>() : GetComponentInChildren<Canvas>(true);
            if (canvas != null && canvas.worldCamera == null && targetCamera != null)
            {
                canvas.worldCamera = targetCamera.GetComponent<Camera>();
            }

            UpdateOptionsUI();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            // Always ensure timeScale is restored if scene changes
            Time.timeScale = 1.0f;
            IsGamePaused = false;
        }

        private void Update()
        {
            CheckPauseInput();
        }

        private void CheckPauseInput()
        {
            bool toggleRequested = false;
            bool escPressed = false;
            bool pPressed = false;

            // 1. Keyboard Input: Escape or P
            var kb = Keyboard.current;
            if (kb != null)
            {
                escPressed = kb.escapeKey.wasPressedThisFrame;
                pPressed = kb.pKey.wasPressedThisFrame;
                if (escPressed || pPressed)
                {
                    toggleRequested = true;
                }
            }

            // 2. VR Controller Input: Menu button on Left Controller
            var leftDevice = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (leftDevice.isValid)
            {
                if (leftDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.menuButton, out bool menuPressed))
                {
                    if (menuPressed && !m_PrevMenuPressed)
                    {
                        toggleRequested = true;
                    }
                    m_PrevMenuPressed = menuPressed;
                }
            }

            if (toggleRequested)
            {
                if (!IsGamePaused)
                {
                    if (escPressed && !pPressed)
                    {
                        var shopUI = FindFirstObjectByType<ProspectorJourney.Gameplay.GoldBuyerShopCounterUI>();
                        if (shopUI != null && (shopUI.IsTradeOpen || shopUI.ClosedTradeThisFrame))
                        {
                            if (shopUI.IsTradeOpen)
                                shopUI.CloseTradeMenu();
                            return;
                        }
                    }

                    PauseGame();
                }
                else
                {
                    // If in Settings or Confirm Quit panel, Escape / Menu returns to Pause panel
                    if (confirmQuitPanel != null && confirmQuitPanel.activeSelf)
                    {
                        OnCancelQuitConfirmation();
                    }
                    else if (settingsPanel != null && settingsPanel.activeSelf)
                    {
                        OnBackFromSettings();
                    }
                    else
                    {
                        ResumeGame();
                    }
                }
            }
        }

        public void PauseGame()
        {
            if (IsGamePaused) return;

            IsGamePaused = true;
            Time.timeScale = 0f;

            // Close inventory if open
            var inv = FindFirstObjectByType<ProspectorJourney.Room.ProspectorInventory>();
            if (inv != null && inv.IsOpen)
            {
                inv.CloseInventory();
            }

            // Temporarily disable locomotion so player doesn't move while paused
            SetRigLocomotionEnabled(false);

            // Position UI right in front of camera at eye height
            SnapToFront();

            if (pausePanel != null) pausePanel.SetActive(true);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (confirmQuitPanel != null) confirmQuitPanel.SetActive(false);
            if (pauseMenuCanvas != null)
            {
                pauseMenuCanvas.SetActive(true);
                AnimatePanelIn(pauseMenuCanvas.transform, m_PauseCanvasGroup, GetTargetCanvasScale(m_CurrentEffectiveDist));
            }

            PlayClickSound();

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void ResumeGame()
        {
            if (!IsGamePaused) return;

            IsGamePaused = false;
            Time.timeScale = 1.0f;

            // Re-enable locomotion and apply settings
            SetRigLocomotionEnabled(true);
            var rig = GameObject.Find("XR Origin (XR Rig)");
            if (rig != null)
            {
                VRSettingsApplier.ApplySettingsToRig(rig);
            }

            if (pauseMenuCanvas != null)
            {
                pauseMenuCanvas.transform.DOKill();
                if (m_PauseCanvasGroup != null) m_PauseCanvasGroup.DOKill();
                pauseMenuCanvas.transform.localScale = m_CanvasBaseScale;
                pauseMenuCanvas.SetActive(false);
            }
            if (confirmQuitPanel != null) confirmQuitPanel.SetActive(false);
            IsMenuMoving = false;

            PlayClickSound();
        }

        public void OnClickGameOptions()
        {
            PlayClickSound();
            LoadSettings();
            UpdateOptionsUI();
            if (pausePanel != null) pausePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        public void OnBackFromSettings()
        {
            LoadSettings();
            PlayClickSound();
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(true);
        }

        public void OnSaveAndExitSettings()
        {
            float vol = currentAudioPercent / 100f;
            PlayerPrefs.SetInt("VR_TurnType", (int)currentTurnType);
            PlayerPrefs.SetInt("VR_LocomotionType", (int)currentLocomotionType);
            PlayerPrefs.SetInt("VR_SnapTurn", currentTurnType == TurnTypeOption.Snap ? 1 : 0);
            PlayerPrefs.SetFloat("Audio_Volume", vol);
            PlayerPrefs.SetInt(VRSettingsApplier.PrefFarGrab, currentFarGrabEnabled ? 1 : 0);
            PlayerPrefs.Save();

            AudioListener.volume = vol;
            PlayClickSound();
            Debug.Log($"[PauseMenuController] Saved Game Options: Turn={currentTurnType}, Locomotion={currentLocomotionType}, Audio={currentAudioPercent}%, FarGrab={(currentFarGrabEnabled ? "ON" : "OFF")}");

            // Apply immediately to rig
            VRSettingsApplier.ApplyCurrentSettings();

            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(true);
        }

        public void OnRequestQuitToMainMenu()
        {
            PlayClickSound();
            if (confirmQuitPanel == null)
            {
                OnClickQuitToMainMenu();
                return;
            }

            if (pausePanel != null) pausePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            confirmQuitPanel.SetActive(true);
            AnimatePanelIn(confirmQuitPanel.transform, m_ConfirmCanvasGroup, Vector3.one);
        }

        public void OnCancelQuitConfirmation()
        {
            PlayClickSound();
            if (confirmQuitPanel != null)
            {
                confirmQuitPanel.transform.DOKill();
                if (m_ConfirmCanvasGroup != null) m_ConfirmCanvasGroup.DOKill();
                confirmQuitPanel.SetActive(false);
            }
            if (pausePanel != null)
            {
                pausePanel.SetActive(true);
                AnimatePanelIn(pausePanel.transform, null, Vector3.one);
            }
        }

        private void AnimatePanelIn(Transform target, CanvasGroup cg, Vector3 finalScale)
        {
            if (target == null) return;
            target.DOKill();
            target.localScale = finalScale * 0.88f;
            target.DOScale(finalScale, 0.22f)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetLink(target.gameObject);

            if (cg != null)
            {
                cg.DOKill();
                cg.alpha = 0f;
                cg.DOFade(1f, 0.18f)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true)
                    .SetLink(target.gameObject);
            }
        }

        public void OnClickQuitToMainMenu()
        {
            PlayClickSound();

            // Hide canvas IMMEDIATELY before anything else — prevents canvas from
            // falling / drifting during the async scene load transition.
            if (pauseMenuCanvas != null) pauseMenuCanvas.SetActive(false);

            // Stop lazy-follow from running during transition
            IsGamePaused = false;
            IsMenuMoving = false;

            Time.timeScale = 1.0f;
            Debug.Log($"[PauseMenuController] Quitting to Main Menu: {mainMenuScene}");

            // Reset simulated input devices and simulator tracking state before transitioning when running in editor simulation
            if (!ProspectorJourney.Room.PlayerBodyCollision.IsRealVRDeviceActive())
            {
                ProspectorJourney.Room.VRSimulatorSceneBinder.ResetSimulatedInputDevices();
                var sim = FindAnyObjectByType<UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRInteractionSimulator>();
                if (sim != null)
                {
                    ProspectorJourney.Room.VRSimulatorSceneBinder.ResetSimulatorTrackingStates(sim);
                }
            }

            ProspectorJourney.Gameplay.GameplayBgmPlayer.StopAndDestroy();
            SceneManager.LoadSceneAsync(mainMenuScene);
        }

        #region Game Options Controls (Turn Type & Locomotion Type)
        public void OnTurnTypePrev()
        {
            CycleTurnType(-1);
        }

        public void OnTurnTypeNext()
        {
            CycleTurnType(1);
        }

        public void OnLocomotionTypePrev()
        {
            CycleLocomotionType(-1);
        }

        public void OnLocomotionTypeNext()
        {
            CycleLocomotionType(1);
        }

        public void OnAudioVolumePrev()
        {
            StepAudioVolume(-10);
        }

        public void OnAudioVolumeNext()
        {
            StepAudioVolume(10);
        }

        public void OnFarGrabPrev()
        {
            ToggleFarGrab();
        }

        public void OnFarGrabNext()
        {
            ToggleFarGrab();
        }

        private void ToggleFarGrab()
        {
            currentFarGrabEnabled = !currentFarGrabEnabled;
            UpdateOptionsUI();
            PlayClickSound();
        }

        private void StepAudioVolume(int deltaPercent)
        {
            currentAudioPercent = Mathf.Clamp(currentAudioPercent + deltaPercent, 0, 100);
            AudioListener.volume = currentAudioPercent / 100f;
            UpdateOptionsUI();
            PlayClickSound();
        }

        private void CycleTurnType(int dir)
        {
            int total = 2; // Snap (0), Continuous (1)
            int val = (int)currentTurnType + dir;
            if (val < 0) val = total - 1;
            else if (val >= total) val = 0;
            currentTurnType = (TurnTypeOption)val;
            UpdateOptionsUI();
            PlayClickSound();
        }

        private void CycleLocomotionType(int dir)
        {
            int total = 2; // Teleport (0), Continuous (1)
            int val = (int)currentLocomotionType + dir;
            if (val < 0) val = total - 1;
            else if (val >= total) val = 0;
            currentLocomotionType = (LocomotionTypeOption)val;
            UpdateOptionsUI();
            PlayClickSound();
        }

        private void UpdateOptionsUI()
        {
            if (turnTypeText != null)
            {
                turnTypeText.text = currentTurnType == TurnTypeOption.Snap ? "SNAP" : "CONTINUOUS";
            }

            if (locomotionTypeText != null)
            {
                locomotionTypeText.text = currentLocomotionType == LocomotionTypeOption.Teleport ? "TELEPORT" : "CONTINUOUS";
            }

            if (audioVolumeText != null)
            {
                audioVolumeText.text = currentAudioPercent <= 0 ? "MUTE" : $"{currentAudioPercent}%";
            }

            if (farGrabText != null)
            {
                farGrabText.text = currentFarGrabEnabled ? "ON" : "OFF";
            }
        }

        private void LoadSettings()
        {
            currentTurnType = (TurnTypeOption)PlayerPrefs.GetInt("VR_TurnType", PlayerPrefs.GetInt("VR_SnapTurn", 1) == 1 ? 0 : 1);
            currentLocomotionType = (LocomotionTypeOption)PlayerPrefs.GetInt("VR_LocomotionType", 1);
            float vol = Mathf.Clamp01(PlayerPrefs.GetFloat("Audio_Volume", 1f));
            currentAudioPercent = Mathf.Clamp(Mathf.RoundToInt(vol * 100f), 0, 100);
            currentFarGrabEnabled = VRSettingsApplier.IsFarGrabEnabled;
            AudioListener.volume = vol;
            UpdateOptionsUI();
        }
        #endregion

        #region Locomotion Safety
        private void SetRigLocomotionEnabled(bool enabled)
        {
            var rig = GameObject.Find("XR Origin (XR Rig)");
            if (rig == null) return;

            var locomotionTr = rig.transform.Find("Locomotion");
            if (locomotionTr != null)
            {
                locomotionTr.gameObject.SetActive(enabled);
            }

            var providers = rig.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider>(true);
            foreach (var p in providers)
            {
                p.enabled = enabled;
            }
        }
        #endregion

        #region Spatial Lazy Follow
        public void SnapToFront()
        {
            if (targetCamera == null)
            {
                var cam = Camera.main;
                if (cam != null) targetCamera = cam.transform;
            }

            if (targetCamera == null) return;

            Vector3 camFwd = targetCamera.forward;
            camFwd.y = 0f;
            currentHorizontalFacing = camFwd.sqrMagnitude > 0.001f ? camFwd.normalized : Vector3.forward;

            m_CurrentEffectiveDist = ComputeEffectiveDistance(targetCamera.position, currentHorizontalFacing);
            float comfortHeight = Mathf.Max(heightOffset, 0.08f);

            Vector3 snapPos = targetCamera.position + currentHorizontalFacing * m_CurrentEffectiveDist;
            snapPos.y = targetCamera.position.y + comfortHeight;
            transform.position = snapPos;
            transform.rotation = Quaternion.LookRotation(currentHorizontalFacing, Vector3.up);
            if (pauseMenuCanvas != null)
            {
                pauseMenuCanvas.transform.localScale = GetTargetCanvasScale(m_CurrentEffectiveDist);
            }
            lastPosition = snapPos;
            isCatchingUp = false;
            IsMenuMoving = false;
        }

        private float ComputeEffectiveDistance(Vector3 camPos, Vector3 forwardDir)
        {
            if (!enableObstacleAvoidance)
                return followDistance;

            int obstacleMask = ~LayerMask.GetMask("UI", "Ignore Raycast");
            Transform rigRoot = targetCamera != null ? targetCamera.root : null;
            Vector3 castOrigin = camPos + Vector3.down * 0.12f;
            RaycastHit[] hits = Physics.SphereCastAll(castOrigin, 0.22f, forwardDir, followDistance, obstacleMask, QueryTriggerInteraction.Ignore);
            float nearestHit = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;
                if (rigRoot != null && h.collider.transform.IsChildOf(rigRoot)) continue;
                if (h.collider.transform.IsChildOf(transform)) continue;

                var grab = h.collider.GetComponentInParent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
                if (grab != null && grab.isSelected) continue;

                if (h.distance > 0.05f && h.distance < nearestHit)
                    nearestHit = h.distance;
            }

            if (nearestHit < float.MaxValue)
            {
                return Mathf.Clamp(nearestHit - obstacleBuffer, minFollowDistance, followDistance);
            }

            return followDistance;
        }

        private Vector3 GetTargetCanvasScale(float effectiveDist)
        {
            float distRatio = followDistance > 0.1f ? Mathf.Clamp(effectiveDist / followDistance, 0.45f, 1f) : 1f;
            return m_CanvasBaseScale * (comfortScaleFactor * distRatio);
        }

        private void LateUpdate()
        {
            if (!IsGamePaused || !enableLazyFollow)
            {
                IsMenuMoving = false;
                return;
            }

            if (targetCamera == null)
            {
                var cam = Camera.main;
                if (cam != null) targetCamera = cam.transform;
                else return;
            }

            float dt = Time.unscaledDeltaTime; // Must use unscaledDeltaTime when timeScale == 0!
            Vector3 camPos = targetCamera.position;
            Vector3 camFwd = targetCamera.forward;
            camFwd.y = 0f;

            if (camFwd.sqrMagnitude < 0.001f) return;
            camFwd.Normalize();

            float angle = Vector3.Angle(currentHorizontalFacing, camFwd);
            if (!isCatchingUp && angle > deadzoneAngle)
            {
                isCatchingUp = true;
            }
            else if (isCatchingUp && angle < catchUpThreshold)
            {
                isCatchingUp = false;
            }

            if (isCatchingUp)
            {
                currentHorizontalFacing = Vector3.Slerp(currentHorizontalFacing, camFwd, followSpeed * dt).normalized;
            }

            float targetEffectiveDist = ComputeEffectiveDistance(camPos, currentHorizontalFacing);
            m_CurrentEffectiveDist = Mathf.Lerp(m_CurrentEffectiveDist, targetEffectiveDist, followSpeed * dt);
            float comfortHeight = Mathf.Max(heightOffset, 0.08f);

            Vector3 targetPos = camPos + currentHorizontalFacing * m_CurrentEffectiveDist;
            float desiredY = camPos.y + comfortHeight;
            float newY = Mathf.Lerp(transform.position.y, desiredY, heightSpeed * dt);
            targetPos.y = newY;

            transform.position = Vector3.Lerp(transform.position, targetPos, followSpeed * dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(currentHorizontalFacing, Vector3.up), followSpeed * dt);

            if (pauseMenuCanvas != null && !DOTween.IsTweening(pauseMenuCanvas.transform))
            {
                pauseMenuCanvas.transform.localScale = GetTargetCanvasScale(m_CurrentEffectiveDist);
            }

            float moveDelta = (transform.position - lastPosition).sqrMagnitude;
            lastPosition = transform.position;
            IsMenuMoving = isCatchingUp || (moveDelta > 0.0001f);
        }
        #endregion

        #region Audio Feedback
        public void PlayHoverSound()
        {
            if (IsMenuMoving) return;
            if (audioSource != null && hoverClip != null)
            {
                audioSource.PlayOneShot(hoverClip, 0.4f);
            }
        }

        private float lastClickSoundTime = -1f;

        public void PlayClickSound()
        {
            if (Time.unscaledTime - lastClickSoundTime < 0.08f)
            {
                return;
            }
            lastClickSoundTime = Time.unscaledTime;

            if (audioSource != null && clickClip != null)
            {
                audioSource.PlayOneShot(clickClip, 0.8f);
            }
        }
        #endregion

        #region Button Binding
        private void BindButtons()
        {
            if (settingsPanel != null)
            {
                if (audioPrevButton == null) audioPrevButton = FindButtonByName(settingsPanel.transform, "Btn_AudioPrev");
                if (audioNextButton == null) audioNextButton = FindButtonByName(settingsPanel.transform, "Btn_AudioNext");
                if (audioVolumeText == null) audioVolumeText = FindTextByName(settingsPanel.transform, "Text_AudioValue");
                if (farGrabPrevButton == null) farGrabPrevButton = FindButtonByName(settingsPanel.transform, "Btn_FarGrabPrev");
                if (farGrabNextButton == null) farGrabNextButton = FindButtonByName(settingsPanel.transform, "Btn_FarGrabNext");
                if (farGrabText == null) farGrabText = FindTextByName(settingsPanel.transform, "Text_FarGrabValue");
            }

            if (confirmQuitPanel != null)
            {
                if (btnConfirmQuitYes == null) btnConfirmQuitYes = FindButtonByName(confirmQuitPanel.transform, "Btn_ConfirmQuit");
                if (btnConfirmQuitCancel == null) btnConfirmQuitCancel = FindButtonByName(confirmQuitPanel.transform, "Btn_ConfirmCancel");
            }

            BindClick(btnResume, ResumeGame);
            BindClick(btnGameOptions, OnClickGameOptions);
            BindClick(btnQuit, OnRequestQuitToMainMenu);
            BindClick(btnConfirmQuitYes, OnClickQuitToMainMenu);
            BindClick(btnConfirmQuitCancel, OnCancelQuitConfirmation);

            BindClick(turnPrevButton, OnTurnTypePrev);
            BindClick(turnNextButton, OnTurnTypeNext);
            BindClick(locomotionPrevButton, OnLocomotionTypePrev);
            BindClick(locomotionNextButton, OnLocomotionTypeNext);
            BindClick(audioPrevButton, OnAudioVolumePrev);
            BindClick(audioNextButton, OnAudioVolumeNext);
            BindClick(farGrabPrevButton, OnFarGrabPrev);
            BindClick(farGrabNextButton, OnFarGrabNext);
            BindClick(saveAndExitButton, OnSaveAndExitSettings);
        }

        private static Button FindButtonByName(Transform root, string buttonName)
        {
            if (root == null) return null;
            foreach (var b in root.GetComponentsInChildren<Button>(true))
                if (b.gameObject.name == buttonName) return b;
            return null;
        }

        private static TextMeshProUGUI FindTextByName(Transform root, string textName)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<TextMeshProUGUI>(true))
                if (t.gameObject.name == textName) return t;
            return null;
        }

        private static void BindClick(Button btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null || action == null) return;
            btn.onClick.RemoveListener(action);
            btn.onClick.AddListener(action);
        }
        #endregion
    }
}
