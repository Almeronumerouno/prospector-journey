using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

namespace ProspectorJourney.UI
{
    public class MainMenuVRController : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject tutorialPanel;
        [SerializeField] private GameObject creditsPanel;

        [Header("Scene Names")]
        [SerializeField] private string mainGameScene = "Village";
        [SerializeField] private string tutorialScene = "Room scene";

        [Header("Audio SFX")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip hoverClip;
        [SerializeField] private AudioClip clickClip;

        [Header("Background Music")]
        [SerializeField] private AudioSource bgmAudioSource;
        [SerializeField] private AudioClip bgmClip;
        [SerializeField] [Range(0f, 1f)] private float bgmVolume = 0.32f;

        [Header("Settings Controls (Legacy)")]
        [SerializeField] private Toggle snapTurnToggle;
        [SerializeField] private Toggle vignetteToggle;
        [SerializeField] private Slider volumeSlider;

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

        [Header("Main Menu Navigation Buttons (Auto-Bound)")]
        [SerializeField] private Button btnStartExpedition;
        [SerializeField] private Button btnTutorial;
        [SerializeField] private Button btnSettings;
        [SerializeField] private Button btnCredits;
        [SerializeField] private Button btnQuit;
        [SerializeField] private Button btnLaunchTutorialScene;
        [SerializeField] private Button btnBackFromTutorial;
        [SerializeField] private Button btnBackFromCredits;

        public enum TurnTypeOption { Snap = 0, Continuous = 1 }
        public enum LocomotionTypeOption { Teleport = 0, Continuous = 1 }

        private TurnTypeOption currentTurnType = TurnTypeOption.Snap;
        private LocomotionTypeOption currentLocomotionType = LocomotionTypeOption.Continuous;
        private int currentAudioPercent = 100;
        private bool currentFarGrabEnabled = true;

        [Header("VR Lazy Follow Settings")]
        [Tooltip("Enable smooth VR follow that stays at eye height and respects horizontal gaze.")]
        [SerializeField] private bool enableLazyFollow = true;
        [Tooltip("Reference to the VR camera. Defaults to Camera.main.")]
        [SerializeField] private Transform targetCamera;
        [Tooltip("Distance from the camera in meters.")]
        [SerializeField] private float followDistance = 1.55f;
        [Tooltip("Height offset relative to camera eye level.")]
        [SerializeField] private float heightOffset = 0.08f;
        [Tooltip("Horizontal angle deadzone in degrees before menu smoothly catches up to head turn.")]
        [SerializeField] private float deadzoneAngle = 14f;
        [Tooltip("Angle in degrees at which catch-up settles back to still.")]
        [SerializeField] private float catchUpThreshold = 1.5f;
        [Tooltip("Horizontal position & rotation smoothing speed.")]
        [SerializeField] private float followSpeed = 5.0f;
        [Tooltip("Vertical eye-height smoothing speed.")]
        [SerializeField] private float heightSpeed = 4.0f;

        [Header("Stationary 3D World Placement")]
        [Tooltip("World position fallback when enableLazyFollow is false or before camera tracking initializes.")]
        [SerializeField] private Vector3 stationaryWorldPosition = new Vector3(0f, 1.65f, 1.55f);
        [Tooltip("World Euler rotation when enableLazyFollow is false (faces player spawn at 0,0,0).")]
        [SerializeField] private Vector3 stationaryWorldEuler = Vector3.zero;

        [Header("Obstacle Avoidance")]
        [Tooltip("Avoid clipping menu into walls, rocks, and environment obstacles (ignores player rig).")]
        [SerializeField] private bool enableObstacleAvoidance = true;
        [SerializeField] private float obstacleBuffer = 0.25f;
        [SerializeField] private float minFollowDistance = 1.05f;

        [Header("Pitch Tilt Settings")]
        [Tooltip("Allow gentle pitch tilt towards camera without flying into ceiling/floor.")]
        [SerializeField] private bool enableSubtlePitch = false;
        [Tooltip("Max pitch angle in degrees (strictly clamped so menu never flips flat).")]
        [SerializeField] private float maxPitchAngle = 10f;

        public bool EnableLazyFollow => enableLazyFollow;
        public Vector3 StationaryWorldPosition => stationaryWorldPosition;
        public Vector3 StationaryWorldEuler => stationaryWorldEuler;

        public void SetLazyFollow(bool enabled)
        {
            enableLazyFollow = enabled;
        }

        public void SetStationaryPlacement(Vector3 pos, Vector3 euler)
        {
            stationaryWorldPosition = pos;
            stationaryWorldEuler = euler;
        }

        public bool IsMenuMoving { get; private set; }

        private Vector3 currentHorizontalFacing = Vector3.forward;
        private float currentYaw = 0f;
        private bool isCatchingUp = false;
        private Vector3 lastPosition;
        private bool hasInitialSnap = false;

        private void Awake()
        {
            if (!enableLazyFollow)
            {
                PlantAtStationaryPosition();
            }
            else if (transform.position.y < 0.8f)
            {
                transform.position = stationaryWorldPosition;
            }

            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f; // 2D clean UI audio
            }

            ProspectorJourney.Gameplay.GameplayBgmPlayer.StopAndDestroy();
            InitializeBGM();
            LoadSettings();
            ShowPanel(mainPanel);
        }

        private void InitializeBGM()
        {
            if (bgmAudioSource == null)
            {
                var bgmObj = new GameObject("BGM_MusicPlayer");
                bgmObj.transform.SetParent(transform, false);
                bgmAudioSource = bgmObj.AddComponent<AudioSource>();
            }

            bgmAudioSource.playOnAwake = false;
            bgmAudioSource.loop = true;
            bgmAudioSource.spatialBlend = 0f; // 2D clean stereo audio
            bgmAudioSource.volume = bgmVolume;

            if (bgmClip != null && !bgmAudioSource.isPlaying)
            {
                bgmAudioSource.clip = bgmClip;
                bgmAudioSource.Play();
            }
        }

        private void Start()
        {
            if (targetCamera == null)
            {
                var cam = Camera.main;
                if (cam != null) targetCamera = cam.transform;
            }

            var canvas = GetComponent<Canvas>();
            if (canvas != null && canvas.worldCamera == null && targetCamera != null)
            {
                canvas.worldCamera = targetCamera.GetComponent<Camera>();
            }

            BindButtonsRuntime();
            UpdateOptionsUI();
            if (enableLazyFollow)
            {
                SnapToFront();
            }
            else
            {
                PlantAtStationaryPosition();
            }
        }

        private float lastHoverSoundTime = -1f;
        private float lastClickSoundTime = -1f;

        public void PlayHoverSound()
        {
            // Jangan bunyikan suara hover kalau menu sedang bergeser/nengok
            if (IsMenuMoving)
            {
                return;
            }

            if (Time.unscaledTime - lastHoverSoundTime < 0.10f)
            {
                return;
            }
            lastHoverSoundTime = Time.unscaledTime;

            if (audioSource != null && hoverClip != null)
            {
                audioSource.PlayOneShot(hoverClip, 0.4f);
            }
        }

        public void PlayClickSound()
        {
            // Cegah double-sound jika dipanggil bersamaan dari IPointerClickHandler dan Button.onClick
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

        public void OnClickStartExpedition()
        {
            PlayClickSound();
            if (string.IsNullOrEmpty(mainGameScene))
            {
                Debug.LogWarning("[Prospector Journey] mainGameScene belum diset!");
                return;
            }
            Debug.Log($"[Prospector Journey] Loading main gameplay scene: {mainGameScene}");
            SceneManager.LoadSceneAsync(mainGameScene);
        }

        public void OnClickTutorial()
        {
            PlayClickSound();
            ShowPanel(tutorialPanel);
        }

        public void OnClickLaunchTutorialScene()
        {
            PlayClickSound();
            Debug.Log($"[Prospector Journey] Loading tutorial scene: {tutorialScene}");
            SceneManager.LoadSceneAsync(tutorialScene);
        }

        public void OnClickSettings()
        {
            PlayClickSound();
            LoadSettings();
            UpdateOptionsUI();
            ShowPanel(settingsPanel);
        }

        public void OnClickCredits()
        {
            PlayClickSound();
            ShowPanel(creditsPanel);
        }

        public void OnClickBack()
        {
            PlayClickSound();
            ShowPanel(mainPanel);
        }

        public void OnClickQuit()
        {
            PlayClickSound();
            Debug.Log("[Prospector Journey] Quitting application.");
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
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
            float vol = currentAudioPercent / 100f;
            AudioListener.volume = vol;
            if (volumeSlider != null) volumeSlider.value = vol;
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

        public void OnSaveAndExitSettings()
        {
            float vol = currentAudioPercent / 100f;
            PlayerPrefs.SetInt("VR_TurnType", (int)currentTurnType);
            PlayerPrefs.SetInt("VR_LocomotionType", (int)currentLocomotionType);
            PlayerPrefs.SetInt("VR_SnapTurn", currentTurnType == TurnTypeOption.Snap ? 1 : 0);
            PlayerPrefs.SetFloat("Audio_Volume", vol);
            PlayerPrefs.SetInt(VRSettingsApplier.PrefFarGrab, currentFarGrabEnabled ? 1 : 0);
            PlayerPrefs.Save();

            // Apply immediately to rig & master audio
            AudioListener.volume = vol;
            ProspectorJourney.UI.VRSettingsApplier.ApplyCurrentSettings();

            PlayClickSound();
            Debug.Log($"[Prospector Journey] Saved Game Options: Turn={currentTurnType}, Locomotion={currentLocomotionType}, Audio={currentAudioPercent}%, FarGrab={(currentFarGrabEnabled ? "ON" : "OFF")}");
            ShowPanel(mainPanel);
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
        #endregion

        #region Legacy Settings Toggles
        public void OnToggleSnapTurn(bool isSnap)
        {
            currentTurnType = isSnap ? TurnTypeOption.Snap : TurnTypeOption.Continuous;
            PlayerPrefs.SetInt("VR_SnapTurn", isSnap ? 1 : 0);
            PlayerPrefs.SetInt("VR_TurnType", (int)currentTurnType);
            PlayerPrefs.Save();
            UpdateOptionsUI();
            PlayClickSound();
        }

        public void OnToggleVignette(bool enabled)
        {
            PlayerPrefs.SetInt("VR_Vignette", enabled ? 1 : 0);
            PlayerPrefs.Save();
            PlayClickSound();
        }

        public void OnVolumeChanged(float volume)
        {
            AudioListener.volume = volume;
            PlayerPrefs.SetFloat("Audio_Volume", volume);
        }
        #endregion

        private void LoadSettings()
        {
            // Game Options
            currentTurnType = (TurnTypeOption)PlayerPrefs.GetInt("VR_TurnType", PlayerPrefs.GetInt("VR_SnapTurn", 1) == 1 ? 0 : 1);
            currentLocomotionType = (LocomotionTypeOption)PlayerPrefs.GetInt("VR_LocomotionType", 1);

            if (snapTurnToggle != null)
            {
                snapTurnToggle.isOn = currentTurnType == TurnTypeOption.Snap;
            }

            if (vignetteToggle != null)
            {
                vignetteToggle.isOn = PlayerPrefs.GetInt("VR_Vignette", 1) == 1;
            }

            float vol = Mathf.Clamp01(PlayerPrefs.GetFloat("Audio_Volume", 1f));
            currentAudioPercent = Mathf.Clamp(Mathf.RoundToInt(vol * 100f), 0, 100);
            currentFarGrabEnabled = VRSettingsApplier.IsFarGrabEnabled;
            AudioListener.volume = vol;
            if (volumeSlider != null)
            {
                volumeSlider.value = vol;
            }

            UpdateOptionsUI();
            ProspectorJourney.UI.VRSettingsApplier.ApplyCurrentSettings();
        }

        private void BindButtonsRuntime()
        {
            // Auto-locate navigation buttons if unassigned
            if (mainPanel != null)
            {
                if (btnStartExpedition == null) btnStartExpedition = FindButtonByName(mainPanel.transform, "Btn_StartExpedition");
                if (btnTutorial == null) btnTutorial = FindButtonByName(mainPanel.transform, "Btn_Tutorial");
                if (btnSettings == null) btnSettings = FindButtonByName(mainPanel.transform, "Btn_Settings");
                if (btnCredits == null) btnCredits = FindButtonByName(mainPanel.transform, "Btn_Credits");
                if (btnQuit == null) btnQuit = FindButtonByName(mainPanel.transform, "Btn_Quit");
            }

            if (tutorialPanel != null)
            {
                if (btnLaunchTutorialScene == null) btnLaunchTutorialScene = FindButtonByName(tutorialPanel.transform, "Btn_LaunchTutorialScene");
                if (btnBackFromTutorial == null) btnBackFromTutorial = FindButtonByName(tutorialPanel.transform, "Btn_BackFromTutorial");
            }

            if (creditsPanel != null)
            {
                if (btnBackFromCredits == null) btnBackFromCredits = FindButtonByName(creditsPanel.transform, "Btn_BackFromCredits");
            }

            if (settingsPanel != null)
            {
                if (turnPrevButton == null) turnPrevButton = FindButtonByName(settingsPanel.transform, "Btn_TurnPrev");
                if (turnNextButton == null) turnNextButton = FindButtonByName(settingsPanel.transform, "Btn_TurnNext");
                if (locomotionPrevButton == null) locomotionPrevButton = FindButtonByName(settingsPanel.transform, "Btn_LocoPrev");
                if (locomotionNextButton == null) locomotionNextButton = FindButtonByName(settingsPanel.transform, "Btn_LocoNext");
                if (audioPrevButton == null) audioPrevButton = FindButtonByName(settingsPanel.transform, "Btn_AudioPrev");
                if (audioNextButton == null) audioNextButton = FindButtonByName(settingsPanel.transform, "Btn_AudioNext");
                if (farGrabPrevButton == null) farGrabPrevButton = FindButtonByName(settingsPanel.transform, "Btn_FarGrabPrev");
                if (farGrabNextButton == null) farGrabNextButton = FindButtonByName(settingsPanel.transform, "Btn_FarGrabNext");
                if (saveAndExitButton == null) saveAndExitButton = FindButtonByName(settingsPanel.transform, "Btn_SaveAndExit");
                if (saveAndExitButton == null) saveAndExitButton = FindButtonByName(settingsPanel.transform, "Btn_BackFromSettings");

                if (turnTypeText == null) turnTypeText = FindTextByName(settingsPanel.transform, "Text_TurnValue");
                if (locomotionTypeText == null) locomotionTypeText = FindTextByName(settingsPanel.transform, "Text_LocoValue");
                if (audioVolumeText == null) audioVolumeText = FindTextByName(settingsPanel.transform, "Text_AudioValue");
                if (farGrabText == null) farGrabText = FindTextByName(settingsPanel.transform, "Text_FarGrabValue");
            }

            // Hook up listeners reliably
            BindClick(btnStartExpedition, OnClickStartExpedition);
            BindClick(btnTutorial, OnClickTutorial);
            BindClick(btnSettings, OnClickSettings);
            BindClick(btnCredits, OnClickCredits);
            BindClick(btnQuit, OnClickQuit);

            BindClick(btnLaunchTutorialScene, OnClickLaunchTutorialScene);
            BindClick(btnBackFromTutorial, OnClickBack);
            BindClick(btnBackFromCredits, OnClickBack);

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
            var buttons = root.GetComponentsInChildren<Button>(true);
            foreach (var b in buttons)
            {
                if (b.gameObject.name == buttonName) return b;
            }
            return null;
        }

        private static TextMeshProUGUI FindTextByName(Transform root, string textName)
        {
            if (root == null) return null;
            var texts = root.GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var t in texts)
            {
                if (t.gameObject.name == textName) return t;
            }
            return null;
        }

        private static void BindClick(Button btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null || action == null) return;
            btn.onClick.RemoveListener(action);
            btn.onClick.AddListener(action);
        }

        private void ShowPanel(GameObject panelToShow)
        {
            if (mainPanel != null) mainPanel.SetActive(mainPanel == panelToShow);
            if (settingsPanel != null) settingsPanel.SetActive(settingsPanel == panelToShow);
            if (tutorialPanel != null) tutorialPanel.SetActive(tutorialPanel == panelToShow);
            if (creditsPanel != null) creditsPanel.SetActive(creditsPanel == panelToShow);
        }

        public void PlantAtStationaryPosition()
        {
            transform.position = stationaryWorldPosition;
            transform.rotation = Quaternion.Euler(stationaryWorldEuler);
            lastPosition = stationaryWorldPosition;
            IsMenuMoving = false;
        }

        public void SnapToFront()
        {
            if (!enableLazyFollow) return;

            if (targetCamera == null)
            {
                var cam = Camera.main;
                if (cam != null) targetCamera = cam.transform;
            }

            if (targetCamera == null) return;

            Vector3 camFwd = targetCamera.forward;
            camFwd.y = 0f;
            if (camFwd.sqrMagnitude > 0.001f)
            {
                camFwd.Normalize();
                currentYaw = Mathf.Atan2(camFwd.x, camFwd.z) * Mathf.Rad2Deg;
            }
            else
            {
                currentYaw = 0f;
            }
            currentHorizontalFacing = Quaternion.Euler(0f, currentYaw, 0f) * Vector3.forward;

            float effectiveDist = ComputeEffectiveDistance(targetCamera.position, currentHorizontalFacing);
            float eyeY = targetCamera.position.y >= 0.8f ? targetCamera.position.y : stationaryWorldPosition.y;
            Vector3 snapPos = targetCamera.position + currentHorizontalFacing * effectiveDist;
            snapPos.y = eyeY + heightOffset;

            transform.position = snapPos;
            transform.rotation = ComputeTargetRotation(snapPos, currentHorizontalFacing);
            lastPosition = snapPos;
            isCatchingUp = false;
            hasInitialSnap = targetCamera.position.y >= 0.8f;
            IsMenuMoving = false;
        }

        private void LateUpdate()
        {
            if (!enableLazyFollow)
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

            // If XR tracking wasn't ready during Start (camY < 0.8m), snap cleanly once tracking arrives
            if (!hasInitialSnap && targetCamera.position.y >= 0.8f)
            {
                SnapToFront();
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Vector3 camPos = targetCamera.position;
            Vector3 camFwd = targetCamera.forward;
            camFwd.y = 0f;

            // Only update target horizontal yaw when player isn't looking almost straight up/down
            if (camFwd.sqrMagnitude > 0.02f)
            {
                camFwd.Normalize();
                float targetYaw = Mathf.Atan2(camFwd.x, camFwd.z) * Mathf.Rad2Deg;
                float yawError = Mathf.Abs(Mathf.DeltaAngle(currentYaw, targetYaw));

                if (!isCatchingUp && yawError > deadzoneAngle)
                {
                    isCatchingUp = true;
                }
                else if (isCatchingUp && yawError <= catchUpThreshold)
                {
                    isCatchingUp = false;
                }

                if (isCatchingUp)
                {
                    float yawT = 1f - Mathf.Exp(-followSpeed * dt);
                    currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, yawT);
                }
            }

            currentHorizontalFacing = Quaternion.Euler(0f, currentYaw, 0f) * Vector3.forward;

            // Optional obstacle avoidance that strictly ignores the player XR Rig & UI layers
            float effectiveDist = ComputeEffectiveDistance(camPos, currentHorizontalFacing);

            // Compute smooth target position on horizontal arc around player's eye level
            float eyeLevelY = camPos.y >= 0.8f ? camPos.y : stationaryWorldPosition.y;
            float desiredY = eyeLevelY + heightOffset;
            float posT = 1f - Mathf.Exp(-followSpeed * dt);
            float heightT = 1f - Mathf.Exp(-heightSpeed * dt);

            Vector3 targetPos = camPos + currentHorizontalFacing * effectiveDist;
            targetPos.y = transform.position.y < 0.8f ? desiredY : Mathf.Lerp(transform.position.y, desiredY, heightT);

            Vector3 nextPos = Vector3.Lerp(transform.position, targetPos, posT);
            nextPos.y = targetPos.y;
            transform.position = nextPos;

            Quaternion targetRot = ComputeTargetRotation(transform.position, currentHorizontalFacing);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, posT);

            float moveDelta = (transform.position - lastPosition).sqrMagnitude;
            lastPosition = transform.position;
            IsMenuMoving = isCatchingUp || (moveDelta > 0.0004f);
        }

        private float ComputeEffectiveDistance(Vector3 camPos, Vector3 forwardDir)
        {
            if (!enableObstacleAvoidance)
                return followDistance;

            int obstacleMask = ~LayerMask.GetMask("UI", "Ignore Raycast");
            Transform rigRoot = targetCamera != null ? targetCamera.root : null;
            Vector3 castOrigin = camPos + Vector3.down * 0.14f;
            RaycastHit[] hits = Physics.SphereCastAll(castOrigin, 0.22f, forwardDir, followDistance, obstacleMask, QueryTriggerInteraction.Ignore);
            float nearestHit = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;
                if (rigRoot != null && h.collider.transform.IsChildOf(rigRoot)) continue;
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.distance > 0.05f && h.distance < nearestHit)
                    nearestHit = h.distance;
            }

            if (nearestHit < float.MaxValue)
            {
                return Mathf.Clamp(nearestHit - obstacleBuffer, minFollowDistance, followDistance);
            }

            return followDistance;
        }

        private Quaternion ComputeTargetRotation(Vector3 menuPos, Vector3 forwardDir)
        {
            if (!enableSubtlePitch || targetCamera == null)
            {
                return Quaternion.LookRotation(forwardDir, Vector3.up);
            }

            Vector3 toCamera = targetCamera.position - menuPos;
            if (toCamera.sqrMagnitude < 0.001f)
            {
                return Quaternion.LookRotation(forwardDir, Vector3.up);
            }

            // Canvas forward points away from camera so front face is visible
            Vector3 desiredFwd = -toCamera.normalized;
            float pitch = Mathf.Asin(Mathf.Clamp(desiredFwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(pitch, -maxPitchAngle, maxPitchAngle);

            Vector3 horizontalDir = forwardDir.normalized;
            Quaternion yawRot = Quaternion.LookRotation(horizontalDir, Vector3.up);
            Quaternion pitchRot = Quaternion.Euler(pitch, 0f, 0f);

            return yawRot * pitchRot;
        }

        private void OnDisable()
        {
            IsMenuMoving = false;
        }
    }
}
