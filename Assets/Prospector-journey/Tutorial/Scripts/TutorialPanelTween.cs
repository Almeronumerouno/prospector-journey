using DG.Tweening;
using UnityEngine;

namespace ProspectorJourney.Tutorial
{
    /// <summary>
    /// Animates a world-space UI panel in and out using DOTween scale and CanvasGroup alpha.
    /// Keeps motion brief and bounded so VR UI never rushes toward the headset.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    [DisallowMultipleComponent]
    public class TutorialPanelTween : MonoBehaviour
    {
        [Header("DOTween Settings")]
        [SerializeField, Range(0.12f, 0.5f)] private float duration = 0.25f;
        [SerializeField] private Vector3 shownScale = Vector3.one;
        [SerializeField, Range(0.7f, 0.98f)] private float hiddenScaleFactor = 0.88f;

        [Header("References")]
        [SerializeField] private CanvasGroup group;

        public bool IsVisible { get; private set; }

        private void Awake()
        {
            EnsureReferences();
            IsVisible = gameObject.activeSelf && group.alpha > 0.5f;
        }

        private void OnDisable()
        {
            transform.DOKill();
            if (group != null) group.DOKill();
        }

        private void EnsureReferences()
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        }

        public void Show()
        {
            EnsureReferences();
            gameObject.SetActive(true);

            transform.DOKill();
            group.DOKill();

            Vector3 startScale = shownScale * hiddenScaleFactor;
            transform.localScale = startScale;
            group.alpha = 0f;
            group.interactable = true;
            group.blocksRaycasts = true;
            IsVisible = true;

            transform.DOScale(shownScale, duration)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true)
                .SetLink(gameObject);

            group.DOFade(1f, duration * 0.9f)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        public void Hide()
        {
            EnsureReferences();
            if (!gameObject.activeInHierarchy)
            {
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
                IsVisible = false;
                return;
            }

            transform.DOKill();
            group.DOKill();

            group.interactable = false;
            group.blocksRaycasts = false;
            IsVisible = false;

            float hideDur = Mathf.Max(0.14f, duration * 0.85f);
            Vector3 endScale = shownScale * hiddenScaleFactor;

            transform.DOScale(endScale, hideDur)
                .SetEase(Ease.InCubic)
                .SetUpdate(true)
                .SetLink(gameObject);

            group.DOFade(0f, hideDur * 0.9f)
                .SetEase(Ease.InQuad)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    if (!IsVisible && this != null)
                        gameObject.SetActive(false);
                });
        }
    }
}
