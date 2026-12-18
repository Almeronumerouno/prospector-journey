using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ProspectorJourney.Room
{
    /// <summary>
    /// Automatically attaches grab sound feedback to all XRGrabInteractable tools and objects
    /// across every scene (including dynamically spawned nuggets and inventory-retrieved tools).
    /// Excludes XRSocketInteractor attachments so wall racks and storage sockets never double-trigger.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GlobalXRGrabSound : MonoBehaviour
    {
        private const string ClipPathPrimary = "Audio/SFX_Grab_01";
        private const string ClipPathSecondary = "Audio/SFX_Grab_02";
        private const float GrabVolume = 0.85f;
        private const float MinPitch = 0.94f;
        private const float MaxPitch = 1.06f;
        private const float DebounceSeconds = 0.06f;

        private static GlobalXRGrabSound s_Instance;

        private readonly HashSet<XRInteractionManager> m_HookedManagers = new HashSet<XRInteractionManager>();
        private readonly HashSet<XRGrabInteractable> m_HookedGrabs = new HashSet<XRGrabInteractable>();
        private readonly List<AudioClip> m_GrabClips = new List<AudioClip>(2);

        private AudioSource m_AudioSource;
        private float m_LastPlayTime = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InitializeOnLoad()
        {
            if (s_Instance != null)
            {
                s_Instance.RefreshSceneHooks();
                return;
            }

            var host = new GameObject("[GlobalXRGrabSound]");
            DontDestroyOnLoad(host);
            s_Instance = host.AddComponent<GlobalXRGrabSound>();
        }

        private void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            LoadClips();
            EnsureAudioSource();
            SceneManager.sceneLoaded += OnSceneLoaded;
            RefreshSceneHooks();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;

            foreach (var manager in m_HookedManagers)
            {
                if (manager == null) continue;
                manager.interactableRegistered -= OnInteractableRegistered;
                manager.interactableUnregistered -= OnInteractableUnregistered;
            }
            m_HookedManagers.Clear();

            foreach (var grab in m_HookedGrabs)
            {
                if (grab == null) continue;
                grab.selectEntered.RemoveListener(OnGrabSelectEntered);
            }
            m_HookedGrabs.Clear();

            if (s_Instance == this)
                s_Instance = null;
        }

        private void LoadClips()
        {
            m_GrabClips.Clear();
            var primary = Resources.Load<AudioClip>(ClipPathPrimary);
            if (primary != null) m_GrabClips.Add(primary);

            var secondary = Resources.Load<AudioClip>(ClipPathSecondary);
            if (secondary != null) m_GrabClips.Add(secondary);
        }

        private void EnsureAudioSource()
        {
            if (m_AudioSource != null) return;

            var sourceGo = new GameObject("GrabAudioSource");
            sourceGo.transform.SetParent(transform, false);
            m_AudioSource = sourceGo.AddComponent<AudioSource>();
            m_AudioSource.playOnAwake = false;
            m_AudioSource.loop = false;
            m_AudioSource.spatialBlend = 0.75f;
            m_AudioSource.rolloffMode = AudioRolloffMode.Linear;
            m_AudioSource.minDistance = 1.0f;
            m_AudioSource.maxDistance = 10.0f;
            m_AudioSource.dopplerLevel = 0f;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RefreshSceneHooks();
        }

        private void RefreshSceneHooks()
        {
            m_HookedManagers.RemoveWhere(m => m == null);
            m_HookedGrabs.RemoveWhere(g => g == null);

            var managers = FindObjectsByType<XRInteractionManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < managers.Length; i++)
            {
                var manager = managers[i];
                if (manager != null && m_HookedManagers.Add(manager))
                {
                    manager.interactableRegistered += OnInteractableRegistered;
                    manager.interactableUnregistered += OnInteractableUnregistered;
                }
            }

            var grabs = FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < grabs.Length; i++)
            {
                HookGrab(grabs[i]);
            }
        }

        private void OnInteractableRegistered(InteractableRegisteredEventArgs args)
        {
            if (args.interactableObject is XRGrabInteractable grab)
            {
                HookGrab(grab);
            }
        }

        private void OnInteractableUnregistered(InteractableUnregisteredEventArgs args)
        {
            if (args.interactableObject is XRGrabInteractable grab)
            {
                UnhookGrab(grab);
            }
        }

        private void HookGrab(XRGrabInteractable grab)
        {
            if (grab == null) return;
            if (m_HookedGrabs.Add(grab))
            {
                grab.selectEntered.AddListener(OnGrabSelectEntered);
            }
        }

        private void UnhookGrab(XRGrabInteractable grab)
        {
            if (grab == null) return;
            if (m_HookedGrabs.Remove(grab))
            {
                grab.selectEntered.RemoveListener(OnGrabSelectEntered);
            }
        }

        private void OnGrabSelectEntered(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor)
                return;

            if (args.interactableObject is not XRGrabInteractable grab)
                return;

            if (m_GrabClips.Count == 0 || AudioListener.volume <= 0.001f)
                return;

            float now = Time.unscaledTime;
            if (now - m_LastPlayTime < DebounceSeconds)
                return;
            m_LastPlayTime = now;

            EnsureAudioSource();
            m_AudioSource.transform.position = grab.transform.position;
            m_AudioSource.pitch = Random.Range(MinPitch, MaxPitch);

            var clip = m_GrabClips[Random.Range(0, m_GrabClips.Count)];
            if (clip != null)
            {
                m_AudioSource.PlayOneShot(clip, GrabVolume);
            }
        }
    }
}
