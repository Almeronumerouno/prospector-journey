using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using ProspectorJourney.Room;

namespace ProspectorJourney.UI
{
    /// <summary>
    /// Diegetic Follow-Object / Follow-Hand VR tooltip that surfaces pickup mode
    /// (NEAR GRAB ONLY vs NEAR & FAR GRAB) and active hand-hold status with DOTween motion.
    /// </summary>
    public class PickupInfoFollowUI : MonoBehaviour
    {
        public static PickupInfoFollowUI Instance { get; private set; }

        [Header("UI References")]
        [SerializeField] private Canvas infoCanvas;
        [SerializeField] private RectTransform cardTransform;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private Image badgeBackground;
        [SerializeField] private TextMeshProUGUI badgeText;
        [SerializeField] private TextMeshProUGUI hintText;

        [Header("Follow & Sizing")]
        [SerializeField] private float heightAboveObject = 0.16f;
        [SerializeField] private float heightAboveHand = 0.15f;
        [SerializeField] private float followLerpSpeed = 14f;
        [SerializeField] private float baseCanvasScale = 0.00085f;
        [SerializeField] private float aimRaycastDistance = 4.5f;
        [SerializeField] private float aimRaycastInterval = 0.08f;

        [Header("DOTween Settings")]
        [SerializeField] private float showDuration = 0.20f;
        [SerializeField] private float hideDuration = 0.14f;

        private static readonly Color BadgeFarColor = new Color(0.11f, 0.44f, 0.50f, 1.0f);
        private static readonly Color BadgeNearColor = new Color(0.70f, 0.36f, 0.08f, 1.0f);
        private static readonly Color BadgeHeldColor = new Color(0.62f, 0.46f, 0.10f, 1.0f);

        private Camera m_Camera;
        private NearFarInteractor m_LeftInteractor;
        private NearFarInteractor m_RightInteractor;

        private XRGrabInteractable m_CurrentTarget;
        private bool m_CurrentHeld;
        private bool m_CurrentLeftHand;
        private bool m_CurrentDirectOnly;
        private bool m_IsShown;
        private float m_NextRaycastTime;
        private XRGrabInteractable m_CachedRaycastTarget;
        private bool m_CachedRaycastLeftHand;

        // Optional override for deterministic verification/preview
        private bool m_HasManualPreview;
        private XRGrabInteractable m_ManualTarget;
        private bool m_ManualHeld;
        private bool m_ManualLeftHand;

        public bool IsVisible => m_IsShown;
        public XRGrabInteractable CurrentTarget => m_CurrentTarget;
        public string DisplayedTitle => titleText != null ? titleText.text : string.Empty;
        public string DisplayedBadge => badgeText != null ? badgeText.text : string.Empty;
        public string DisplayedHint => hintText != null ? hintText.text : string.Empty;

        private void Awake()
        {
            Instance = this;

            if (infoCanvas == null) infoCanvas = GetComponentInChildren<Canvas>(true);
            if (canvasGroup == null && infoCanvas != null) canvasGroup = infoCanvas.GetComponent<CanvasGroup>();
            if (cardTransform == null && infoCanvas != null)
            {
                Transform card = infoCanvas.transform.Find("Card_Panel");
                if (card != null) cardTransform = card as RectTransform;
            }

            EnsureCardLayoutBounds();

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }

            if (infoCanvas != null)
            {
                infoCanvas.gameObject.SetActive(false);
            }
            m_IsShown = false;
        }

        private void EnsureCardLayoutBounds()
        {
            if (infoCanvas != null)
            {
                RectTransform canvasRT = infoCanvas.GetComponent<RectTransform>();
                if (canvasRT != null && (canvasRT.sizeDelta.x < 600f || canvasRT.sizeDelta.y < 210f))
                    canvasRT.sizeDelta = new Vector2(Mathf.Max(600f, canvasRT.sizeDelta.x), Mathf.Max(210f, canvasRT.sizeDelta.y));
            }

            if (cardTransform != null && cardTransform.anchorMin == cardTransform.anchorMax)
            {
                if (cardTransform.sizeDelta.x < 600f || cardTransform.sizeDelta.y < 210f)
                    cardTransform.sizeDelta = new Vector2(Mathf.Max(600f, cardTransform.sizeDelta.x), Mathf.Max(210f, cardTransform.sizeDelta.y));
            }

            if (titleText != null)
            {
                RectTransform titleRT = titleText.rectTransform;
                if (titleRT.anchorMin.x == titleRT.anchorMax.x && titleRT.sizeDelta.x < 560f)
                    titleRT.sizeDelta = new Vector2(560f, Mathf.Max(54f, titleRT.sizeDelta.y));
                titleText.enableAutoSizing = true;
                titleText.fontSizeMin = 24f;
                titleText.fontSizeMax = Mathf.Max(28f, titleText.fontSize > 0f ? titleText.fontSize : 42f);
                titleText.overflowMode = TextOverflowModes.Ellipsis;
            }

            if (badgeBackground != null)
            {
                RectTransform badgeRT = badgeBackground.rectTransform;
                if (badgeRT.sizeDelta.x < 490f || badgeRT.sizeDelta.y < 50f)
                    badgeRT.sizeDelta = new Vector2(Mathf.Max(490f, badgeRT.sizeDelta.x), Mathf.Max(50f, badgeRT.sizeDelta.y));
            }

            if (badgeText != null)
            {
                RectTransform badgeLblRT = badgeText.rectTransform;
                if (badgeLblRT.anchorMin == Vector2.zero && badgeLblRT.anchorMax == Vector2.one)
                {
                    badgeLblRT.offsetMin = new Vector2(12f, 0f);
                    badgeLblRT.offsetMax = new Vector2(-12f, 0f);
                }
                badgeText.enableAutoSizing = true;
                badgeText.fontSizeMin = 18f;
                badgeText.fontSizeMax = Mathf.Max(22f, badgeText.fontSize > 0f ? badgeText.fontSize : 28f);
                badgeText.textWrappingMode = TextWrappingModes.NoWrap;
                badgeText.overflowMode = TextOverflowModes.Ellipsis;
            }

            if (hintText != null)
            {
                RectTransform hintRT = hintText.rectTransform;
                if (hintRT.anchorMin.x == hintRT.anchorMax.x && hintRT.sizeDelta.x < 560f)
                    hintRT.sizeDelta = new Vector2(560f, Mathf.Max(44f, hintRT.sizeDelta.y));
                hintText.enableAutoSizing = true;
                hintText.fontSizeMin = 16f;
                hintText.fontSizeMax = Mathf.Max(18f, hintText.fontSize > 0f ? hintText.fontSize : 24f);
                hintText.textWrappingMode = TextWrappingModes.NoWrap;
                hintText.overflowMode = TextOverflowModes.Ellipsis;
            }
        }

        private void Start()
        {
            ResolveCameraAndInteractors();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            KillTweens();
        }

        public void SetManualPreviewTarget(XRGrabInteractable target, bool isHeld, bool isLeftHand)
        {
            m_HasManualPreview = target != null;
            m_ManualTarget = target;
            m_ManualHeld = isHeld;
            m_ManualLeftHand = isLeftHand;
            if (m_HasManualPreview)
            {
                ApplyTarget(target, isHeld, isLeftHand, snapPosition: true);
            }
            else
            {
                HideImmediateOrTween();
            }
        }

        public void ClearManualPreview()
        {
            m_HasManualPreview = false;
            m_ManualTarget = null;
            HideImmediateOrTween();
        }

        private void LateUpdate()
        {
            if (PauseMenuController.IsGamePaused)
            {
                if (m_IsShown) HideImmediateOrTween();
                return;
            }

            if (m_Camera == null) m_Camera = Camera.main;
            if (m_LeftInteractor == null || m_RightInteractor == null) ResolveCameraAndInteractors();

            XRGrabInteractable target;
            bool isHeld;
            bool isLeftHand;

            if (m_HasManualPreview && m_ManualTarget != null && m_ManualTarget.gameObject.activeInHierarchy)
            {
                target = m_ManualTarget;
                isHeld = m_ManualHeld;
                isLeftHand = m_ManualLeftHand;
            }
            else
            {
                FindActiveTarget(out target, out isHeld, out isLeftHand);
            }

            if (target != null)
            {
                bool isDirectOnly = !VRSettingsApplier.IsFarGrabEnabled;
                bool changed = target != m_CurrentTarget || isHeld != m_CurrentHeld || isLeftHand != m_CurrentLeftHand || isDirectOnly != m_CurrentDirectOnly || !m_IsShown;
                if (changed)
                {
                    bool snap = !m_IsShown;
                    ApplyTarget(target, isHeld, isLeftHand, snap);
                }

                UpdateFollowTransform(target, isHeld, isLeftHand, snap: false);
            }
            else if (m_IsShown)
            {
                HideImmediateOrTween();
            }
        }

        private void ResolveCameraAndInteractors()
        {
            if (m_Camera == null) m_Camera = Camera.main;
            if (infoCanvas != null && infoCanvas.worldCamera == null && m_Camera != null)
                infoCanvas.worldCamera = m_Camera;

            NearFarInteractor[] interactors = FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < interactors.Length; i++)
            {
                NearFarInteractor nf = interactors[i];
                if (nf == null) continue;
                string parentName = nf.transform.parent != null ? nf.transform.parent.name : nf.name;
                if (parentName.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0)
                    m_LeftInteractor = nf;
                else if (parentName.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0)
                    m_RightInteractor = nf;
            }
        }

        private void FindActiveTarget(out XRGrabInteractable target, out bool isHeld, out bool isLeftHand)
        {
            target = null;
            isHeld = false;
            isLeftHand = false;

            // Priority 1: Held object (Follow Hand / Object)
            if (TryGetSelectedGrab(m_RightInteractor, out target))
            {
                m_CachedRaycastTarget = null;
                isHeld = true;
                isLeftHand = false;
                return;
            }
            if (TryGetSelectedGrab(m_LeftInteractor, out target))
            {
                m_CachedRaycastTarget = null;
                isHeld = true;
                isLeftHand = true;
                return;
            }

            // Priority 2: Active XRI hover (Near or Far)
            if (TryGetHoveredGrab(m_RightInteractor, out target))
            {
                m_CachedRaycastTarget = null;
                isHeld = false;
                isLeftHand = false;
                return;
            }
            if (TryGetHoveredGrab(m_LeftInteractor, out target))
            {
                m_CachedRaycastTarget = null;
                isHeld = false;
                isLeftHand = true;
                return;
            }

            // Priority 3: Throttled aim raycast so pointing at NEAR GRAB ONLY props from afar shows distance info without per-frame ~0 raycasts
            if (Time.unscaledTime >= m_NextRaycastTime)
            {
                m_NextRaycastTime = Time.unscaledTime + Mathf.Max(0.02f, aimRaycastInterval);
                if (TryRaycastGrab(m_RightInteractor, out XRGrabInteractable rightHit))
                {
                    m_CachedRaycastTarget = rightHit;
                    m_CachedRaycastLeftHand = false;
                }
                else if (TryRaycastGrab(m_LeftInteractor, out XRGrabInteractable leftHit))
                {
                    m_CachedRaycastTarget = leftHit;
                    m_CachedRaycastLeftHand = true;
                }
                else
                {
                    m_CachedRaycastTarget = null;
                }
            }

            if (m_CachedRaycastTarget != null && m_CachedRaycastTarget.isActiveAndEnabled && m_CachedRaycastTarget.gameObject.activeInHierarchy)
            {
                target = m_CachedRaycastTarget;
                isHeld = false;
                isLeftHand = m_CachedRaycastLeftHand;
                return;
            }
            m_CachedRaycastTarget = null;
        }

        private static bool TryGetSelectedGrab(NearFarInteractor interactor, out XRGrabInteractable grab)
        {
            grab = null;
            if (interactor == null || !interactor.isActiveAndEnabled || !interactor.hasSelection) return false;
            if (interactor.firstInteractableSelected is XRGrabInteractable g && g.gameObject.activeInHierarchy)
            {
                grab = g;
                return true;
            }
            return false;
        }

        private static bool TryGetHoveredGrab(NearFarInteractor interactor, out XRGrabInteractable grab)
        {
            grab = null;
            if (interactor == null || !interactor.isActiveAndEnabled) return false;
            List<IXRHoverInteractable> hovered = interactor.interactablesHovered;
            for (int i = 0; i < hovered.Count; i++)
            {
                if (hovered[i] is XRGrabInteractable g && g.gameObject.activeInHierarchy)
                {
                    grab = g;
                    return true;
                }
            }
            return false;
        }

        private bool TryRaycastGrab(NearFarInteractor interactor, out XRGrabInteractable grab)
        {
            grab = null;
            if (interactor == null || !interactor.isActiveAndEnabled || interactor.hasSelection || interactor.hasHover)
                return false;

            Transform originTf = interactor.transform;
            if (Physics.Raycast(originTf.position, originTf.forward, out RaycastHit hit, aimRaycastDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                XRGrabInteractable candidate = hit.collider.GetComponentInParent<XRGrabInteractable>();
                if (candidate != null && candidate.isActiveAndEnabled)
                {
                    grab = candidate;
                    return true;
                }
            }
            return false;
        }

        private void ApplyTarget(XRGrabInteractable target, bool isHeld, bool isLeftHand, bool snapPosition)
        {
            bool wasShown = m_IsShown;
            m_CurrentTarget = target;
            m_CurrentHeld = isHeld;
            m_CurrentLeftHand = isLeftHand;

            bool isDirectOnly = !VRSettingsApplier.IsFarGrabEnabled;
            m_CurrentDirectOnly = isDirectOnly;

            if (titleText != null)
                titleText.text = FormatDisplayName(target.gameObject.name);

            if (isHeld)
            {
                if (badgeBackground != null) badgeBackground.color = BadgeHeldColor;
                if (!isDirectOnly)
                {
                    if (badgeText != null)
                        badgeText.text = isLeftHand ? "HELD: LEFT AUTO-SNAP" : "HELD: RIGHT FAR ATTACH";
                    if (hintText != null)
                        hintText.text = isLeftHand
                            ? "Snapped to Left Hand  |  Release Grip to Drop"
                            : "Thumbstick: Push, Pull & Rotate";
                }
                else
                {
                    if (badgeText != null)
                        badgeText.text = isLeftHand ? "HELD IN LEFT HAND" : "HELD IN RIGHT HAND";
                    if (hintText != null)
                        hintText.text = "Near Grab Mode  |  Release Grip to Drop";
                }
            }
            else if (isDirectOnly)
            {
                if (badgeBackground != null) badgeBackground.color = BadgeNearColor;
                if (badgeText != null) badgeText.text = "NEAR GRAB ONLY";
                if (hintText != null) hintText.text = "Move Close to Grab With Hand";
            }
            else
            {
                if (badgeBackground != null) badgeBackground.color = BadgeFarColor;
                if (badgeText != null) badgeText.text = "NEAR & FAR GRAB";
                if (hintText != null) hintText.text = "L: Auto-Snap  |  R: Far Attach";
            }

            if (infoCanvas != null && !infoCanvas.gameObject.activeSelf)
                infoCanvas.gameObject.SetActive(true);

            m_IsShown = true;
            UpdateFollowTransform(target, isHeld, isLeftHand, snap: snapPosition);

            KillTweens();
            if (!wasShown)
            {
                if (cardTransform != null)
                {
                    cardTransform.localScale = Vector3.one * 0.80f;
                    cardTransform.DOScale(Vector3.one, showDuration)
                        .SetEase(Ease.OutBack)
                        .SetUpdate(true)
                        .SetLink(gameObject);
                }
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 0f;
                    canvasGroup.DOFade(1f, showDuration * 0.8f)
                        .SetEase(Ease.OutQuad)
                        .SetUpdate(true)
                        .SetLink(gameObject);
                }
            }
            else
            {
                if (canvasGroup != null) canvasGroup.alpha = 1f;
                if (cardTransform != null)
                {
                    cardTransform.localScale = Vector3.one;
                    cardTransform.DOPunchScale(new Vector3(0.06f, 0.06f, 0f), 0.16f, 4, 0.5f)
                        .SetUpdate(true)
                        .SetLink(gameObject);
                }
            }
        }

        private void HideImmediateOrTween()
        {
            m_CurrentTarget = null;
            m_IsShown = false;
            KillTweens();

            if (infoCanvas == null || !infoCanvas.gameObject.activeInHierarchy)
            {
                if (canvasGroup != null) canvasGroup.alpha = 0f;
                if (infoCanvas != null) infoCanvas.gameObject.SetActive(false);
                return;
            }

            if (cardTransform != null)
            {
                cardTransform.DOScale(Vector3.one * 0.84f, hideDuration)
                    .SetEase(Ease.InQuad)
                    .SetUpdate(true)
                    .SetLink(gameObject);
            }

            if (canvasGroup != null)
            {
                canvasGroup.DOFade(0f, hideDuration)
                    .SetEase(Ease.InQuad)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .OnComplete(() =>
                    {
                        if (!m_IsShown && infoCanvas != null)
                            infoCanvas.gameObject.SetActive(false);
                    });
            }
            else
            {
                infoCanvas.gameObject.SetActive(false);
            }
        }

        private void UpdateFollowTransform(XRGrabInteractable target, bool isHeld, bool isLeftHand, bool snap)
        {
            if (infoCanvas == null || target == null) return;

            Vector3 anchorPos = ComputeAnchorPosition(target, isHeld, isLeftHand);

            if (snap)
            {
                infoCanvas.transform.position = anchorPos;
            }
            else
            {
                infoCanvas.transform.position = Vector3.Lerp(
                    infoCanvas.transform.position,
                    anchorPos,
                    Mathf.Clamp01(followLerpSpeed * Time.unscaledDeltaTime));
            }

            if (m_Camera != null)
            {
                Vector3 awayFromCam = infoCanvas.transform.position - m_Camera.transform.position;
                float dist = awayFromCam.magnitude;
                awayFromCam.y = 0f;
                if (awayFromCam.sqrMagnitude > 0.0001f)
                {
                    Quaternion desiredRot = Quaternion.LookRotation(awayFromCam.normalized, Vector3.up);
                    infoCanvas.transform.rotation = snap
                        ? desiredRot
                        : Quaternion.Slerp(infoCanvas.transform.rotation, desiredRot, Mathf.Clamp01(followLerpSpeed * Time.unscaledDeltaTime));
                }

                float scaleFactor = Mathf.Clamp(dist / 1.5f, 0.72f, 1.50f);
                infoCanvas.transform.localScale = Vector3.one * (baseCanvasScale * scaleFactor);
            }
        }

        private Vector3 ComputeAnchorPosition(XRGrabInteractable target, bool isHeld, bool isLeftHand)
        {
            if (isHeld)
            {
                NearFarInteractor hand = isLeftHand ? m_LeftInteractor : m_RightInteractor;
                if (hand != null && Vector3.Distance(hand.transform.position, target.transform.position) < 0.45f)
                {
                    return hand.transform.position + Vector3.up * heightAboveHand;
                }
            }

            if (TryGetObjectBounds(target.gameObject, out Bounds b))
            {
                return new Vector3(b.center.x, b.max.y + heightAboveObject, b.center.z);
            }

            return target.transform.position + Vector3.up * (heightAboveObject + 0.12f);
        }

        private static bool TryGetObjectBounds(GameObject go, out Bounds combined)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(false);
            bool hasBounds = false;
            combined = default;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer) continue;
                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }
            return hasBounds;
        }

        private void KillTweens()
        {
            if (cardTransform != null) cardTransform.DOKill();
            if (canvasGroup != null) canvasGroup.DOKill();
        }

        public static string FormatDisplayName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return "ITEM";
            string n = rawName.Trim();
            string lower = n.ToLowerInvariant();

            if (lower.Contains("gold_bar") || lower.Contains("goldbar")) return "GOLD BAR";
            if (lower.Contains("gold_pouch") || lower.Contains("goldpouch")) return "GOLD POUCH";
            if (lower.Contains("remote")) return "TV REMOTE";
            if (lower.Contains("bucket")) return "WOODEN BUCKET";
            if (lower.Contains("goldpan") || lower.Contains("gold_pan")) return "GOLD PAN";
            if (lower.Contains("pickaxe")) return lower.Contains("upgraded") ? "UPGRADED PICKAXE" : "PICKAXE";
            if (lower.Contains("shovel")) return lower.Contains("upgraded") ? "UPGRADED SHOVEL" : "SHOVEL";
            if (lower.Contains("axe")) return "WOOD AXE";
            if (lower.Contains("hammer")) return "HAMMER";
            if (lower.Contains("bottle")) return "GLASS BOTTLE";
            if (lower.Contains("lantern")) return "LANTERN";

            n = n.Replace("Tutorial_", "").Replace("Village_", "").Replace("tool-", "").Replace("_", " ").Replace("-", " ");
            return n.Trim().ToUpperInvariant();
        }
    }
}
