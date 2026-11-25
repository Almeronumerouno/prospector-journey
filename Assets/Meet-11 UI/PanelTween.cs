using UnityEngine;
using DG.Tweening;

[RequireComponent(typeof(CanvasGroup))]
public class PanelTween : MonoBehaviour
{
    [SerializeField] float duration = 0.3f;

    [SerializeField]  CanvasGroup group;
    [SerializeField] Vector3 shownScale;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        shownScale = transform.localScale;   // remember the original size
    }

    public void Show()
    {
        gameObject.SetActive(true);
        transform.DOKill();
        group.DOKill();

        group.alpha = 0f;
        transform.localScale = shownScale * 0.8f;

        group.DOFade(1f, duration);
        transform.DOScale(shownScale, duration).SetEase(Ease.OutBack);
    }

    public void Hide()
    {
        transform.DOKill();
        group.DOKill();

        group.DOFade(0f, duration);
        transform.DOScale(shownScale * 0.8f, duration)
            .OnComplete(() => gameObject.SetActive(false));
    }
}