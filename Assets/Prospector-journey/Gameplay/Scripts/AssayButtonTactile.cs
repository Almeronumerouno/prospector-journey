using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR;

namespace ProspectorJourney.Gameplay
{
    /// <summary>
    /// Lightweight tactile hover/press feedback for VR raycast & mouse buttons on the Assay Ledger.
    /// Kept in its own file so Unity serializes its MonoScript GUID cleanly across scene reloads.
    /// </summary>
    public class AssayButtonTactile : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private float hoverScale = 1.035f;
        [SerializeField] private float pressScale = 0.965f;

        private Button m_Button;
        private Vector3 m_BaseScale = Vector3.one;
        private bool m_IsHovered;

        private void Awake()
        {
            m_Button = GetComponent<Button>();
            m_BaseScale = transform.localScale;
        }

        private void OnDisable()
        {
            m_IsHovered = false;
            transform.DOKill();
            transform.localScale = m_BaseScale;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (m_Button != null && !m_Button.interactable) return;
            m_IsHovered = true;
            transform.DOKill();
            transform.DOScale(m_BaseScale * hoverScale, 0.10f).SetEase(Ease.OutQuad).SetUpdate(true);
            SendHoverHaptic();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            m_IsHovered = false;
            transform.DOKill();
            transform.DOScale(m_BaseScale, 0.10f).SetEase(Ease.OutQuad).SetUpdate(true);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (m_Button != null && !m_Button.interactable) return;
            transform.DOKill();
            transform.DOScale(m_BaseScale * pressScale, 0.06f).SetEase(Ease.OutQuad).SetUpdate(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            transform.DOKill();
            float target = (m_IsHovered && (m_Button == null || m_Button.interactable)) ? hoverScale : 1f;
            transform.DOScale(m_BaseScale * target, 0.10f).SetEase(Ease.OutBack).SetUpdate(true);
        }

        private static void SendHoverHaptic()
        {
            var dev = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (dev.isValid && dev.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
            {
                dev.SendHapticImpulse(0, 0.08f, 0.025f);
            }
        }
    }
}
