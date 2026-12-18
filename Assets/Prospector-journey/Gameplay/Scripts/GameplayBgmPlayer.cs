using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProspectorJourney.Gameplay
{
    /// <summary>
    /// Plays 2D stereo background music tracks in random non-repeating order across
    /// gameplay and tutorial scenes, persisting seamlessly across door transitions
    /// and automatically yielding to MainMenuVRController when returning to Main Menu.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameplayBgmPlayer : MonoBehaviour
    {
        public static GameplayBgmPlayer Instance { get; private set; }

        [Header("2D BGM Playlist")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip[] tracks;
        [SerializeField, Range(0f, 1f)] private float targetVolume = 0.28f;
        [SerializeField, Range(0f, 3f)] private float fadeInDuration = 0.75f;
        [SerializeField] private string mainMenuSceneName = "Mainmenu scene";

        private int m_CurrentTrackIndex = -1;
        private float m_FadeElapsed = 0f;
        private bool m_HasStartedPlayback = false;

        public AudioSource AudioSource => audioSource;
        public int CurrentTrackIndex => m_CurrentTrackIndex;
        public AudioClip CurrentClip => audioSource != null ? audioSource.clip : null;
        public int TrackCount => tracks != null ? tracks.Length : 0;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                    audioSource = gameObject.AddComponent<AudioSource>();
            }

            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f; // 2D stereo BGM
            audioSource.ignoreListenerPause = true;
            audioSource.volume = 0f;

            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void Start()
        {
            if (IsMainMenuScene(SceneManager.GetActiveScene().name))
            {
                Destroy(gameObject);
                return;
            }

            PlayNextRandomTrack();
        }

        public static void StopAndDestroy()
        {
            if (Instance == null) return;
            var inst = Instance;
            Instance = null;
            inst.m_HasStartedPlayback = false;
            if (inst.audioSource != null && inst.audioSource.isPlaying)
                inst.audioSource.Stop();
            Destroy(inst.gameObject);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this)
                Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsMainMenuScene(scene.name))
            {
                if (audioSource != null && audioSource.isPlaying)
                    audioSource.Stop();
                Destroy(gameObject);
            }
        }

        private void Update()
        {
            if (audioSource == null || !m_HasStartedPlayback) return;

            if (fadeInDuration > 0.01f && m_FadeElapsed < fadeInDuration)
            {
                m_FadeElapsed += Time.unscaledDeltaTime;
                audioSource.volume = Mathf.Lerp(0f, targetVolume, Mathf.Clamp01(m_FadeElapsed / fadeInDuration));
            }
            else
            {
                audioSource.volume = targetVolume;
            }

            // Advance to another random track as soon as the current clip ends
            if (Application.isFocused && !audioSource.isPlaying)
            {
                PlayNextRandomTrack();
            }
        }

        public void PlayNextRandomTrack()
        {
            if (audioSource == null || tracks == null || tracks.Length == 0)
                return;

            int validCount = 0;
            for (int i = 0; i < tracks.Length; i++)
                if (tracks[i] != null) validCount++;
            if (validCount == 0)
                return;

            int nextIndex = PickRandomTrackIndex(validCount);
            m_CurrentTrackIndex = nextIndex;
            audioSource.clip = tracks[nextIndex];
            m_FadeElapsed = 0f;
            audioSource.volume = fadeInDuration > 0.01f ? 0f : targetVolume;
            audioSource.Play();
            m_HasStartedPlayback = true;
        }

        private int PickRandomTrackIndex(int validCount)
        {
            if (validCount == 1)
            {
                for (int i = 0; i < tracks.Length; i++)
                    if (tracks[i] != null) return i;
                return 0;
            }

            // Pick uniformly at random from all valid tracks other than the one that just played
            int candidateCount = 0;
            for (int i = 0; i < tracks.Length; i++)
                if (tracks[i] != null && i != m_CurrentTrackIndex) candidateCount++;

            int pick = Random.Range(0, candidateCount);
            for (int i = 0; i < tracks.Length; i++)
            {
                if (tracks[i] == null || i == m_CurrentTrackIndex) continue;
                if (pick == 0) return i;
                pick--;
            }

            return 0;
        }

        private bool IsMainMenuScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return false;
            return sceneName.Equals(mainMenuSceneName, System.StringComparison.OrdinalIgnoreCase) ||
                   sceneName.IndexOf("Mainmenu", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
