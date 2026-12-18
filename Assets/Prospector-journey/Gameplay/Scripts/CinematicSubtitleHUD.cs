using DG.Tweening;
using ProspectorJourney.Room;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProspectorJourney.Gameplay
{
    /// <summary>
    /// Film/game-style subtitle bar anchored to the bottom-center of the screen.
    /// - Desktop / XR Simulator: pixel-crisp ScreenSpaceOverlay canvas stuck to bottom-center.
    /// - Real VR HMD (Quest 3 / OpenXR): stereo WorldSpace canvas attached to Main Camera at comfortable lower-center depth.
    /// Never blocks pointer raycasts and auto-fades out cleanly once dialogue ends.
    /// </summary>
    [DisallowMultipleComponent]
    public class CinematicSubtitleHUD : MonoBehaviour
    {
        private static CinematicSubtitleHUD s_Instance;

        private Canvas m_Canvas;
        private CanvasGroup m_CanvasGroup;
        private RectTransform m_ContainerRect;
        private TextMeshProUGUI m_SubtitleText;
        private TextMeshProUGUI m_ShadowDropText;
        private TextMeshProUGUI m_ShadowTopText;
        private float m_HideAtUnscaledTime = -1f;
        private bool m_IsVisible = false;
        private bool m_IsVRMode = false;
        private Transform m_AttachedCamera;

        private static readonly Color ColText = new Color(0.99f, 0.98f, 0.95f, 1.00f);
        private static readonly Color ColShadowDrop = new Color(0f, 0f, 0f, 0.92f);
        private static readonly Color ColShadowHalo = new Color(0f, 0f, 0f, 0.60f);

        private const float MaxDesktopWidth = 960f;

        public static CinematicSubtitleHUD Instance => s_Instance;
        public bool IsVisible => m_IsVisible;
        public string CurrentText => m_SubtitleText != null ? m_SubtitleText.text : string.Empty;
        public RenderMode ActiveRenderMode => m_Canvas != null ? m_Canvas.renderMode : RenderMode.ScreenSpaceOverlay;

        public static void Show(string speaker, string line, float durationSeconds = 4.0f)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            EnsureInstance().ShowInternal(speaker, line.Trim(), durationSeconds);
        }

        public static void Hide()
        {
            if (s_Instance != null)
            {
                s_Instance.HideInternal();
            }
        }

        private static CinematicSubtitleHUD EnsureInstance()
        {
            if (s_Instance != null) return s_Instance;

            var existing = FindFirstObjectByType<CinematicSubtitleHUD>(FindObjectsInactive.Include);
            if (existing != null)
            {
                s_Instance = existing;
                return s_Instance;
            }

            var go = new GameObject("[Cinematic_Subtitle_HUD]");
            s_Instance = go.AddComponent<CinematicSubtitleHUD>();
            return s_Instance;
        }

        private void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            s_Instance = this;
            BuildUI();
        }

        private void OnDestroy()
        {
            if (s_Instance == this) s_Instance = null;
            if (m_CanvasGroup != null) m_CanvasGroup.DOKill();
        }

        private void LateUpdate()
        {
            if (m_IsVRMode && m_AttachedCamera == null && Camera.main != null)
            {
                AttachToMainCamera();
            }

            if (m_IsVisible && m_HideAtUnscaledTime > 0f)
            {
                if (ProspectorJourney.UI.PauseMenuController.IsGamePaused)
                {
                    m_HideAtUnscaledTime += Time.unscaledDeltaTime;
                }
                else if (Time.unscaledTime >= m_HideAtUnscaledTime)
                {
                    HideInternal();
                }
            }
        }

        private void BuildUI()
        {
            m_IsVRMode = PlayerBodyCollision.IsRealVRDeviceActive();

            m_Canvas = gameObject.AddComponent<Canvas>();
            m_Canvas.sortingOrder = 500;
            m_Canvas.overrideSorting = true;

            if (m_IsVRMode)
            {
                m_Canvas.renderMode = RenderMode.WorldSpace;
                var rootRt = GetComponent<RectTransform>();
                rootRt.sizeDelta = new Vector2(960f, 160f);
                rootRt.localScale = Vector3.one * 0.00052f;
                AttachToMainCamera();
            }
            else
            {
                m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            // Transparent bottom-center container (no black background box — crisp cinema outline + drop shadow only)
            var containerGo = new GameObject("Subtitle_Container", typeof(RectTransform), typeof(CanvasGroup));
            containerGo.transform.SetParent(transform, false);
            m_ContainerRect = containerGo.GetComponent<RectTransform>();
            m_ContainerRect.anchorMin = new Vector2(0.5f, 0f);
            m_ContainerRect.anchorMax = new Vector2(0.5f, 0f);
            m_ContainerRect.pivot = new Vector2(0.5f, 0f);
            m_ContainerRect.anchoredPosition = m_IsVRMode ? new Vector2(0f, 10f) : new Vector2(0f, 44f);
            m_ContainerRect.sizeDelta = new Vector2(m_IsVRMode ? 900f : MaxDesktopWidth, 120f);

            m_CanvasGroup = containerGo.GetComponent<CanvasGroup>();
            m_CanvasGroup.alpha = 0f;
            m_CanvasGroup.interactable = false;
            m_CanvasGroup.blocksRaycasts = false;

            // Crisp twin drop-shadow layers behind text (zero custom shader keywords -> 100% URP & Quest safe)
            float fontSize = m_IsVRMode ? 34f : 29f;
            m_ShadowDropText = CreateSubtitleLayer("Subtitle_ShadowDrop", containerGo.transform, new Vector2(2.2f, -2.4f), fontSize, ColShadowDrop);
            m_ShadowTopText  = CreateSubtitleLayer("Subtitle_ShadowHalo", containerGo.transform, new Vector2(-1.2f, 1.2f), fontSize, ColShadowHalo);
            m_SubtitleText   = CreateSubtitleLayer("Subtitle_Text",       containerGo.transform, Vector2.zero,              fontSize, ColText);

            containerGo.SetActive(false);
        }

        private TextMeshProUGUI CreateSubtitleLayer(string layerName, Transform parent, Vector2 offset, float fontSize, Color color)
        {
            var go = new GameObject(layerName, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offset;
            rt.offsetMax = offset;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Bottom;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.richText = true;
            tmp.raycastTarget = false;
            return tmp;
        }

        private void AttachToMainCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            m_AttachedCamera = cam.transform;
            transform.SetParent(m_AttachedCamera, false);
            transform.localPosition = new Vector3(0f, -0.21f, 0.72f);
            transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
        }

        private void ShowInternal(string speaker, string line, float durationSeconds)
        {
            if (m_SubtitleText == null || m_ContainerRect == null || m_CanvasGroup == null) return;

            string formatted = string.IsNullOrWhiteSpace(speaker)
                ? line
                : $"<color=#FFD86B><b>{speaker}:</b></color>  {line}";
            string shadowFormatted = string.IsNullOrWhiteSpace(speaker)
                ? line
                : $"<b>{speaker}:</b>  {line}";

            m_SubtitleText.text = formatted;
            if (m_ShadowDropText != null) m_ShadowDropText.text = shadowFormatted;
            if (m_ShadowTopText != null)  m_ShadowTopText.text = shadowFormatted;

            float maxTextWidth = m_IsVRMode ? 900f : MaxDesktopWidth;
            Vector2 pref = m_SubtitleText.GetPreferredValues(formatted, maxTextWidth, 200f);
            m_ContainerRect.sizeDelta = new Vector2(maxTextWidth, Mathf.Clamp(pref.y + 12f, 44f, 160f));

            m_HideAtUnscaledTime = Time.unscaledTime + Mathf.Max(1.2f, durationSeconds);
            m_IsVisible = true;

            m_ContainerRect.gameObject.SetActive(true);
            m_CanvasGroup.DOKill();
            m_CanvasGroup.DOFade(1f, 0.14f).SetEase(Ease.OutQuad).SetUpdate(true);
        }

        private void HideInternal()
        {
            m_IsVisible = false;
            m_HideAtUnscaledTime = -1f;
            if (m_CanvasGroup == null || m_ContainerRect == null) return;

            m_CanvasGroup.DOKill();
            m_CanvasGroup.DOFade(0f, 0.26f).SetEase(Ease.InQuad).SetUpdate(true).OnComplete(() =>
            {
                if (!m_IsVisible && m_ContainerRect != null)
                {
                    m_ContainerRect.gameObject.SetActive(false);
                }
            });
        }
    }
}
