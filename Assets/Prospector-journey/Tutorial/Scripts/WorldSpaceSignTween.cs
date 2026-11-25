using DG.Tweening;
using UnityEngine;

namespace ProspectorJourney.Tutorial
{
    /// <summary>
    /// Animates real-world environmental signage in world space with DOTween.
    /// Supports either immediate entrance reveal or proximity-gated reveal near the player.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    [DisallowMultipleComponent]
    public class WorldSpaceSignTween : MonoBehaviour
    {
        [Header("Reveal Mode")]
        [SerializeField] private bool revealOnStart = true;
        [SerializeField] private bool useProximityReveal = false;
        [SerializeField] private float revealDistance = 8.5f;
        [SerializeField] private float hideDistance = 11.5f;
        [SerializeField, Range(0f, 1f)] private float distantAlpha = 0.35f;

        [Header("DOTween Motion")]
        [SerializeField, Range(0.15f, 0.6f)] private float tweenDuration = 0.32f;
        [SerializeField] private float hiddenScaleFactor = 0.92f;

        private CanvasGroup m_Group;
        private Vector3 m_BaseScale;
        private Camera m_Cam;
        private bool m_IsRevealed;

        private void Awake()
        {
            m_Group = GetComponent<CanvasGroup>();
            m_BaseScale = transform.localScale;
            EnsureCanvasCamera();
        }

        private void Start()
        {
            EnsureCanvasCamera();

            if (revealOnStart && !useProximityReveal)
            {
                m_Group.alpha = 0f;
                transform.localScale = m_BaseScale * hiddenScaleFactor;
                AnimateState(revealed: true);
            }
            else if (useProximityReveal)
            {
                float dist = DistanceToPlayer();
                bool startNear = dist <= revealDistance;
                m_IsRevealed = startNear;
                m_Group.alpha = startNear ? 1f : distantAlpha;
                transform.localScale = startNear ? m_BaseScale : m_BaseScale * hiddenScaleFactor;
            }
        }

        private void Update()
        {
            if (!useProximityReveal) return;

            float dist = DistanceToPlayer();
            if (!m_IsRevealed && dist <= revealDistance)
            {
                AnimateState(revealed: true);
            }
            else if (m_IsRevealed && dist >= hideDistance)
            {
                AnimateState(revealed: false);
            }
        }

        private void OnDisable()
        {
            transform.DOKill();
            if (m_Group != null) m_Group.DOKill();
        }

        private void AnimateState(bool revealed)
        {
            m_IsRevealed = revealed;
            transform.DOKill();
            m_Group.DOKill();

            float targetAlpha = revealed ? 1f : distantAlpha;
            Vector3 targetScale = revealed ? m_BaseScale : m_BaseScale * hiddenScaleFactor;
            Ease ease = revealed ? Ease.OutCubic : Ease.InOutQuad;

            m_Group.DOFade(targetAlpha, tweenDuration)
                .SetEase(ease)
                .SetUpdate(true)
                .SetLink(gameObject);

            transform.DOScale(targetScale, tweenDuration)
                .SetEase(ease)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        private float DistanceToPlayer()
        {
            if (m_Cam == null) m_Cam = Camera.main;
            if (m_Cam == null) return float.MaxValue;
            return Vector3.Distance(transform.position, m_Cam.transform.position);
        }

        private void EnsureCanvasCamera()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas != null && canvas.worldCamera == null && Camera.main != null)
            {
                canvas.worldCamera = Camera.main;
            }
        }
    }
}
