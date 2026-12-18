using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProspectorJourney.Tutorial
{
    /// <summary>
    /// Controls the multi-step world-space Tutorial Canvas in the Tutorial scene.
    /// Supports Back/Next navigation, switches Next to Done on the final step,
    /// and animates panel visibility via DOTween (TutorialPanelTween).
    /// </summary>
    public class TutorialPanelController : MonoBehaviour
    {
        [Serializable]
        public struct TutorialStep
        {
            public string title;
            [TextArea(2, 5)] public string body;
        }

        [Header("Panel References")]
        [SerializeField] private TutorialPanelTween panelTween;
        [SerializeField] private CanvasGroup contentGroup;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI bodyText;
        [SerializeField] private TextMeshProUGUI stepCounterText;

        [Header("Buttons")]
        [SerializeField] private UnityEngine.UI.Button backButton;
        [SerializeField] private UnityEngine.UI.Button nextButton;
        [SerializeField] private TextMeshProUGUI nextButtonLabel;

        [Header("External Guide Toggle Button (Optional)")]
        [SerializeField] private UnityEngine.UI.Button reopenButton;
        [SerializeField] private TextMeshProUGUI reopenButtonLabel;

        [Header("Audio Feedback")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip stepClip;
        [SerializeField] private AudioClip doneClip;

        [Header("Behavior")]
        [SerializeField] private bool showOnStart = true;
        [SerializeField] private List<TutorialStep> steps = new List<TutorialStep>
        {
            new TutorialStep
            {
                title = "1. SCOOP PAYDIRT AT THE SHORE",
                body = "Take your Shovel and Gold Pan from your bag [B]/[Tab], or grab the spare set at the wooden pier ahead.\n\nScoop gravel along the pond edge, then tilt the shovel over your pan to pour dirt inside."
            },
            new TutorialStep
            {
                title = "2. SUBMERGE AND SWIRL IN WATER",
                body = "Hold the filled Gold Pan just beneath the pond surface until the water dampens the sand.\n\nMove the pan in a steady circular swirl to wash away silt. Shaking too fast or tilting steeply spills your load."
            },
            new TutorialStep
            {
                title = "3. COLLECT GOLD TO FINISH",
                body = "Once the sand clears, a shining gold nugget emerges in your pan and flies into your satchel.\n\nCollect your first Gold Nugget to complete the tutorial and return automatically to the Main Menu!"
            }
        };

        private int m_CurrentStepIndex;

        public int CurrentStepIndex => m_CurrentStepIndex;
        public int StepCount => steps != null ? steps.Count : 0;
        public bool IsPanelVisible => panelTween != null && panelTween.IsVisible;

        private void Awake()
        {
            SanitizeSteps();
            BindCanvasCamera();
            BindButtons();

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            }
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }

        private void SanitizeSteps()
        {
            if (steps == null) return;
            for (int i = 0; i < steps.Count; i++)
            {
                TutorialStep s = steps[i];
                if (!string.IsNullOrEmpty(s.body))
                {
                    s.body = s.body
                        .Replace("[I]/[B]", "[B]/[Tab]")
                        .Replace("[I] / [B]", "[B] / [Tab]")
                        .Replace("[□]/[B]", "[B]/[Tab]")
                        .Replace("□", string.Empty);
                    steps[i] = s;
                }
            }
        }

        private void Start()
        {
            BindCanvasCamera();
            m_CurrentStepIndex = 0;
            ApplyStepVisuals(animateContent: false);

            if (panelTween != null)
            {
                if (showOnStart)
                    panelTween.Show();
                else
                    panelTween.Hide();
            }

            UpdateReopenButtonLabel();
        }

        private void OnDestroy()
        {
            if (contentGroup != null) contentGroup.DOKill();
        }

        private void BindCanvasCamera()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas != null && canvas.worldCamera == null && Camera.main != null)
            {
                canvas.worldCamera = Camera.main;
            }
        }

        private void BindButtons()
        {
            if (backButton != null)
            {
                backButton.onClick.RemoveListener(OnBackClicked);
                backButton.onClick.AddListener(OnBackClicked);
            }
            if (nextButton != null)
            {
                nextButton.onClick.RemoveListener(OnNextClicked);
                nextButton.onClick.AddListener(OnNextClicked);
            }
            if (reopenButton != null)
            {
                reopenButton.onClick.RemoveListener(OnReopenClicked);
                reopenButton.onClick.AddListener(OnReopenClicked);
            }
        }

        public void OnBackClicked()
        {
            if (steps == null || steps.Count == 0 || m_CurrentStepIndex <= 0) return;

            m_CurrentStepIndex--;
            PlayClip(stepClip, 0.7f);
            ApplyStepVisuals(animateContent: true);
        }

        public void OnNextClicked()
        {
            if (steps == null || steps.Count == 0)
            {
                HideTutorial();
                return;
            }

            if (m_CurrentStepIndex < steps.Count - 1)
            {
                m_CurrentStepIndex++;
                PlayClip(stepClip, 0.7f);
                ApplyStepVisuals(animateContent: true);
            }
            else
            {
                PlayClip(doneClip != null ? doneClip : stepClip, 0.85f);
                HideTutorial();
            }
        }

        public void OnReopenClicked()
        {
            PlayClip(stepClip, 0.7f);
            if (IsPanelVisible)
                HideTutorial();
            else
                ShowTutorial(resetToFirstStep: true);
        }

        public void ShowTutorial(bool resetToFirstStep = false)
        {
            if (resetToFirstStep)
            {
                m_CurrentStepIndex = 0;
                ApplyStepVisuals(animateContent: false);
            }

            if (panelTween != null)
                panelTween.Show();

            UpdateReopenButtonLabel();
        }

        public void HideTutorial()
        {
            if (panelTween != null)
                panelTween.Hide();

            UpdateReopenButtonLabel();
        }

        private void ApplyStepVisuals(bool animateContent)
        {
            if (steps == null || steps.Count == 0) return;
            m_CurrentStepIndex = Mathf.Clamp(m_CurrentStepIndex, 0, steps.Count - 1);
            SyncNavigationButtons();

            if (!animateContent || contentGroup == null || !gameObject.activeInHierarchy)
            {
                WriteStepContent();
                return;
            }

            contentGroup.DOKill();
            contentGroup.DOFade(0f, 0.10f)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetLink(contentGroup.gameObject)
                .OnComplete(() =>
                {
                    WriteStepContent();
                    if (contentGroup != null)
                    {
                        contentGroup.DOFade(1f, 0.14f)
                            .SetEase(Ease.OutQuad)
                            .SetUpdate(true)
                            .SetLink(contentGroup.gameObject);
                    }
                });
        }

        private void SyncNavigationButtons()
        {
            if (backButton != null)
                backButton.interactable = m_CurrentStepIndex > 0;

            bool isLastStep = steps != null && m_CurrentStepIndex >= steps.Count - 1;
            if (nextButtonLabel != null)
                nextButtonLabel.text = isLastStep ? "Done" : "Next";
        }

        private void WriteStepContent()
        {
            TutorialStep step = steps[m_CurrentStepIndex];
            if (titleText != null) titleText.text = step.title;
            if (bodyText != null) bodyText.text = step.body;
            if (stepCounterText != null) stepCounterText.text = $"STEP {m_CurrentStepIndex + 1} OF {steps.Count}";
        }

        private void UpdateReopenButtonLabel()
        {
            if (reopenButtonLabel != null)
                reopenButtonLabel.text = IsPanelVisible ? "Hide Guide" : "Open Guide";
        }

        private void PlayClip(AudioClip clip, float volume)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip, volume);
        }
    }
}
