using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ProspectorJourney.Room
{
    /// <summary>
    /// Physically hinged Chest controller for all Room scenes:
    /// - Pivots the chest's child 'lid' strictly around its rear-seam local X-axis (0° closed -> openAngle° open).
    /// - Supports BOTH VR physical hand grab-and-lift swinging along the hinge AND 1-click toggle (VR ray click, trigger, or [E]).
    /// - Includes visible metallic hinge barrels, subtle proximity prompt, 3D wood open/close SFX, and VR haptics.
    /// </summary>
    [DisallowMultipleComponent]
    public class InteractiveHingedChest : MonoBehaviour
    {
        [Header("Hinge Geometry")]
        [Tooltip("Child lid Transform whose pivot lies on the rear chest hinge seam.")]
        [SerializeField] private Transform lidTransform;
        [Tooltip("Local X Euler angle when fully closed (degrees).")]
        [SerializeField] private float closedAngle = 0f;
        [Tooltip("Local X Euler angle when fully open (negative lifts front +Z edge upward).")]
        [SerializeField] private float openAngle = -88f;
        [SerializeField] private float openDuration = 0.44f;
        [SerializeField] private float closeDuration = 0.34f;
        [Tooltip("Below this open angle on manual release, the lid gently latches shut.")]
        [SerializeField] private float autoCloseSnapThreshold = 16f;

        [Header("Proximity & Keyboard")]
        [SerializeField] private float promptShowDistance = 2.25f;
        [SerializeField] private float keyboardInteractDistance = 2.05f;
        [SerializeField] private bool showProximityPrompt = true;

        [Header("Audio (3D Spatial)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip closeClip;
        [SerializeField] private AudioClip creakTickClip;

        private XRSimpleInteractable m_LidInteractable;
        private IXRSelectInteractor m_ActiveInteractor;
        private Camera m_MainCam;

        private float m_CurrentAngle = 0f;
        private bool m_IsOpen = false;
        private bool m_IsDragging = false;
        private float m_SelectStartTime = 0f;
        private float m_StartHandAngle = 0f;
        private float m_StartLidAngle = 0f;
        private float m_MaxDragDelta = 0f;
        private float m_LastHapticAngle = 0f;
        private Tween m_SwingTween;

        // Lightweight floating diegetic prompt
        private GameObject m_PromptCanvasGo;
        private CanvasGroup m_PromptGroup;
        private TextMeshProUGUI m_PromptText;
        private bool m_IsPromptVisible = false;

        public Transform LidTransform => lidTransform;
        public float CurrentAngle => m_CurrentAngle;
        public bool IsOpen => m_IsOpen;
        public bool IsDragging => m_IsDragging;
        public XRSimpleInteractable LidInteractable => m_LidInteractable;

        private void Awake()
        {
            if (lidTransform == null)
                lidTransform = transform.Find("lid");

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            }
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 1.0f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.minDistance = 0.8f;
            audioSource.maxDistance = 8.5f;

            SetupLidInteractable();
            ApplyLidAngle(closedAngle);
        }

        private void Start()
        {
            m_MainCam = Camera.main;
            IgnorePlayerCollisionOnLid();
            if (showProximityPrompt)
                BuildProximityPrompt();
        }

        private void OnDestroy()
        {
            m_SwingTween?.Kill();
            if (m_PromptGroup != null) m_PromptGroup.DOKill();
            if (m_LidInteractable != null)
            {
                m_LidInteractable.selectEntered.RemoveListener(OnLidSelectEntered);
                m_LidInteractable.selectExited.RemoveListener(OnLidSelectExited);
            }
        }

        private void SetupLidInteractable()
        {
            if (lidTransform == null) return;

            var lidCol = lidTransform.GetComponent<Collider>();
            if (lidCol == null)
            {
                var box = lidTransform.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.042f, 0.125f);
                box.size = new Vector3(0.252f, 0.165f, 0.252f);
                lidCol = box;
            }

            m_LidInteractable = lidTransform.GetComponent<XRSimpleInteractable>();
            if (m_LidInteractable == null)
                m_LidInteractable = lidTransform.gameObject.AddComponent<XRSimpleInteractable>();

            m_LidInteractable.selectMode = InteractableSelectMode.Single;
            if (!m_LidInteractable.colliders.Contains(lidCol))
                m_LidInteractable.colliders.Add(lidCol);

            m_LidInteractable.selectEntered.RemoveListener(OnLidSelectEntered);
            m_LidInteractable.selectEntered.AddListener(OnLidSelectEntered);
            m_LidInteractable.selectExited.RemoveListener(OnLidSelectExited);
            m_LidInteractable.selectExited.AddListener(OnLidSelectExited);
        }

        private void IgnorePlayerCollisionOnLid()
        {
            if (lidTransform == null) return;
            var cc = FindFirstObjectByType<CharacterController>();
            if (cc == null) return;
            foreach (var col in lidTransform.GetComponentsInChildren<Collider>(true))
            {
                if (col != null) Physics.IgnoreCollision(cc, col, true);
            }
        }

        private void Update()
        {
            if (ProspectorJourney.UI.PauseMenuController.IsGamePaused)
            {
                SetPromptVisible(false, immediate: true);
                return;
            }
            if (m_MainCam == null) m_MainCam = Camera.main;

            if (m_IsDragging && m_ActiveInteractor != null && lidTransform != null)
            {
                UpdateManualHingeDrag();
            }

            UpdateProximityPromptAndKeyboard();
        }

        private void OnLidSelectEntered(SelectEnterEventArgs args)
        {
            if (lidTransform == null) return;

            m_SwingTween?.Kill();
            m_ActiveInteractor = args.interactorObject;
            m_IsDragging = true;
            m_SelectStartTime = Time.unscaledTime;
            m_StartLidAngle = m_CurrentAngle;
            m_MaxDragDelta = 0f;
            m_LastHapticAngle = m_CurrentAngle;
            m_StartHandAngle = ComputeInteractorHingeAngle(m_ActiveInteractor);

            SendHandHaptic(m_ActiveInteractor, 0.18f, 0.04f);
        }

        private void OnLidSelectExited(SelectExitEventArgs args)
        {
            if (!m_IsDragging) return;

            float heldDuration = Time.unscaledTime - m_SelectStartTime;
            var releasedInteractor = m_ActiveInteractor;
            m_IsDragging = false;
            m_ActiveInteractor = null;

            // Quick click / ray tap -> smooth animated Open <-> Close toggle
            if (heldDuration < 0.32f && m_MaxDragDelta < 8.0f)
            {
                ToggleOpen();
                return;
            }

            // Physical swing release: snap softly shut if barely open, otherwise settle cleanly where left
            float openedAmount = Mathf.Abs(m_CurrentAngle - closedAngle);
            if (openedAmount < autoCloseSnapThreshold)
            {
                SetOpen(false, immediate: false);
            }
            else
            {
                m_IsOpen = true;
                UpdatePromptText();
                SendHandHaptic(releasedInteractor, 0.14f, 0.04f);
            }
        }

        private void UpdateManualHingeDrag()
        {
            float currentHandAngle = ComputeInteractorHingeAngle(m_ActiveInteractor);
            float delta = Mathf.DeltaAngle(m_StartHandAngle, currentHandAngle);
            // Lifting hand upward increases local Y -> rotates lid toward openAngle (negative X)
            float targetAngle = m_StartLidAngle - delta;
            float minA = Mathf.Min(closedAngle, openAngle);
            float maxA = Mathf.Max(closedAngle, openAngle);
            targetAngle = Mathf.Clamp(targetAngle, minA, maxA);

            float moved = Mathf.Abs(targetAngle - m_StartLidAngle);
            if (moved > m_MaxDragDelta) m_MaxDragDelta = moved;

            float smoothed = Mathf.Lerp(m_CurrentAngle, targetAngle, Time.deltaTime * 18f);
            ApplyLidAngle(smoothed);

            // Tactile mechanical hinge creak feedback every ~14 degrees of swing
            if (Mathf.Abs(m_CurrentAngle - m_LastHapticAngle) >= 14f)
            {
                m_LastHapticAngle = m_CurrentAngle;
                SendHandHaptic(m_ActiveInteractor, 0.10f, 0.025f);
                if (creakTickClip != null) PlaySfx(creakTickClip, 0.35f, Random.Range(0.85f, 1.05f));
            }
        }

        private float ComputeInteractorHingeAngle(IXRSelectInteractor interactor)
        {
            Transform handTr = interactor.GetAttachTransform(m_LidInteractable);
            if (handTr == null) handTr = interactor.transform;
            // Convert hand position into chest local space relative to the rear hinge line
            Vector3 hingeLocal = lidTransform.localPosition;
            Vector3 handLocal = transform.InverseTransformPoint(handTr.position) - hingeLocal;
            return Mathf.Atan2(handLocal.y, Mathf.Max(0.04f, handLocal.z)) * Mathf.Rad2Deg;
        }

        public void ToggleOpen()
        {
            SetOpen(!m_IsOpen, immediate: false);
        }

        public void SetOpen(bool open, bool immediate = false)
        {
            if (lidTransform == null) return;

            m_IsOpen = open;
            float targetAngle = open ? openAngle : closedAngle;
            m_SwingTween?.Kill();

            if (immediate)
            {
                ApplyLidAngle(targetAngle);
                UpdatePromptText();
                return;
            }

            if (open)
            {
                PlaySfx(openClip, 0.85f, 0.96f);
                m_SwingTween = DOVirtual.Float(m_CurrentAngle, targetAngle, openDuration, ApplyLidAngle)
                    .SetEase(Ease.OutBack, 0.75f);
            }
            else
            {
                m_SwingTween = DOVirtual.Float(m_CurrentAngle, targetAngle, closeDuration, ApplyLidAngle)
                    .SetEase(Ease.InQuad)
                    .OnComplete(() => PlaySfx(closeClip != null ? closeClip : openClip, 0.90f, 0.72f));
            }

            UpdatePromptText();
        }

        private void ApplyLidAngle(float angleX)
        {
            m_CurrentAngle = angleX;
            if (lidTransform != null)
            {
                Vector3 e = lidTransform.localEulerAngles;
                lidTransform.localEulerAngles = new Vector3(angleX, e.y, e.z);
            }
        }

        private void SetPromptVisible(bool visible, bool immediate = false)
        {
            if (m_PromptCanvasGo == null) return;

            if (immediate)
            {
                m_IsPromptVisible = visible;
                if (m_PromptGroup != null)
                {
                    m_PromptGroup.DOKill();
                    m_PromptGroup.alpha = visible ? 1f : 0f;
                }
                if (visible) UpdatePromptText();
                if (m_PromptCanvasGo.activeSelf != visible)
                    m_PromptCanvasGo.SetActive(visible);
                return;
            }

            if (visible == m_IsPromptVisible) return;

            m_IsPromptVisible = visible;
            if (m_PromptGroup != null)
            {
                m_PromptGroup.DOKill();
                if (m_IsPromptVisible)
                {
                    m_PromptCanvasGo.SetActive(true);
                    UpdatePromptText();
                    m_PromptGroup.DOFade(1f, 0.15f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(m_PromptCanvasGo);
                }
                else
                {
                    m_PromptGroup.DOFade(0f, 0.14f).SetEase(Ease.InQuad).SetUpdate(true).SetLink(m_PromptCanvasGo).OnComplete(() =>
                    {
                        if (!m_IsPromptVisible && m_PromptCanvasGo != null)
                            m_PromptCanvasGo.SetActive(false);
                    });
                }
            }
        }

        private void UpdateProximityPromptAndKeyboard()
        {
            bool uiBlocked = ProspectorJourney.UI.PauseMenuController.IsGamePaused ||
                             (ProspectorInventory.Instance != null && ProspectorInventory.Instance.IsOpen);
            if (uiBlocked)
            {
                SetPromptVisible(false, immediate: ProspectorJourney.UI.PauseMenuController.IsGamePaused);
                return;
            }

            if (m_MainCam == null) return;

            Vector3 chestWorld = transform.position + Vector3.up * 0.45f;
            float dist = Vector2.Distance(
                new Vector2(m_MainCam.transform.position.x, m_MainCam.transform.position.z),
                new Vector2(chestWorld.x, chestWorld.z));

            Vector3 toChest = (chestWorld - m_MainCam.transform.position).normalized;
            float lookDot = Vector3.Dot(m_MainCam.transform.forward, toChest);
            bool inRangeAndLooking = dist <= promptShowDistance && lookDot >= 0.35f;

            if (m_PromptCanvasGo != null)
            {
                SetPromptVisible(inRangeAndLooking);

                if (m_IsPromptVisible)
                {
                    // Gently face camera horizontally
                    Vector3 face = m_PromptCanvasGo.transform.position - m_MainCam.transform.position;
                    face.y = 0f;
                    if (face.sqrMagnitude > 0.001f)
                        m_PromptCanvasGo.transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
                }
            }

            if (dist <= keyboardInteractDistance && lookDot >= 0.55f)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.eKey.wasPressedThisFrame)
                {
                    ToggleOpen();
                }
            }
        }

        private void BuildProximityPrompt()
        {
            m_PromptCanvasGo = new GameObject("Chest_Prompt_Canvas", typeof(RectTransform));
            m_PromptCanvasGo.transform.SetParent(transform, false);
            // Position cleanly above lid in chest local space (scale is ~3.0, so local Y=0.34 ~= 1.02m world!)
            m_PromptCanvasGo.transform.localPosition = new Vector3(0f, 0.34f, 0.02f);
            float invScale = transform.lossyScale.y > 0.01f ? (0.00085f / transform.lossyScale.y) : 0.0003f;
            var rt = m_PromptCanvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(360f, 76f);
            rt.localScale = Vector3.one * invScale;

            var cv = m_PromptCanvasGo.AddComponent<Canvas>();
            cv.renderMode = RenderMode.WorldSpace;
            cv.sortingOrder = 25;

            m_PromptGroup = m_PromptCanvasGo.AddComponent<CanvasGroup>();
            m_PromptGroup.alpha = 0f;
            m_PromptGroup.interactable = false;
            m_PromptGroup.blocksRaycasts = false;

            var bgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(m_PromptCanvasGo.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(0.08f, 0.06f, 0.05f, 0.88f);
            bgImg.raycastTarget = false;

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(bgGo.transform, false);
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(12f, 6f); txtRt.offsetMax = new Vector2(-12f, -6f);

            m_PromptText = txtGo.GetComponent<TextMeshProUGUI>();
            if (TMP_Settings.defaultFontAsset != null) m_PromptText.font = TMP_Settings.defaultFontAsset;
            m_PromptText.fontSize = 24f;
            m_PromptText.fontStyle = FontStyles.Bold;
            m_PromptText.color = new Color(1.00f, 0.86f, 0.45f, 1f);
            m_PromptText.alignment = TextAlignmentOptions.Center;
            m_PromptText.raycastTarget = false;

            UpdatePromptText();
            m_PromptCanvasGo.SetActive(false);
        }

        private void UpdatePromptText()
        {
            if (m_PromptText == null) return;
            m_PromptText.text = m_IsOpen ? "CLOSE CHEST  [E / Grab]" : "OPEN CHEST  [E / Grab]";
        }

        private void PlaySfx(AudioClip clip, float volume, float pitch)
        {
            if (audioSource == null || clip == null) return;
            audioSource.PlayOneShot(clip, volume);
        }

        private static void SendHandHaptic(IXRSelectInteractor interactor, float amplitude, float duration)
        {
            if (interactor == null) return;
            string n = interactor.transform != null ? interactor.transform.name.ToLowerInvariant() : "";
            XRNode node = n.Contains("left") ? XRNode.LeftHand : XRNode.RightHand;
            var dev = InputDevices.GetDeviceAtXRNode(node);
            if (dev.isValid && dev.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
            {
                dev.SendHapticImpulse(0, amplitude, duration);
            }
        }
    }
}
