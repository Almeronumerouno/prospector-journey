using Unity.XR.CoreUtils;
using UnityEngine;
using ProspectorJourney.Tutorial;

namespace ProspectorJourney.Gameplay
{
    /// <summary>
    /// Adds water-entry and wading footstep audio when the player steps into river water,
    /// and prevents out-of-bounds softlocks by returning the player onto the panning dock
    /// if they ever fall below the riverbed safety threshold.
    /// </summary>
    public class RiverWadingAndSafety : MonoBehaviour
    {
        [Header("Safety Respawn")]
        [SerializeField] private Transform safeReturnAnchor;
        [SerializeField] private float minSafePlayerY = -5.2f;
        [SerializeField] private Vector3 returnOffset = new Vector3(0f, 0.15f, 0f);

        [Header("Wading Audio")]
        [SerializeField] private AudioSource oneShotSource;
        [SerializeField] private AudioSource wadingLoopSource;
        [SerializeField] private AudioClip splashClip;
        [SerializeField] private float stepDistanceInWater = 0.58f;
        [SerializeField] private float minMoveSpeedForLoop = 0.18f;

        private XROrigin m_Origin;
        private CharacterController m_Controller;
        private Vector3 m_LastPlanarPos;
        private bool m_HasLastPos;
        private bool m_WasInWater;
        private float m_WaterStepAccum;
        private float m_SplashCooldown;

        public bool IsPlayerInWater => m_WasInWater;
        public int WaterRespawnCount { get; private set; }

        private void Awake()
        {
            ResolvePlayer();
        }

        private void ResolvePlayer()
        {
            if (m_Origin == null)
                m_Origin = FindFirstObjectByType<XROrigin>();
            if (m_Origin != null && m_Controller == null)
                m_Controller = m_Origin.GetComponent<CharacterController>();
        }

        private void Update()
        {
            if (m_Origin == null)
            {
                ResolvePlayer();
                if (m_Origin == null) return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;
            if (m_SplashCooldown > 0f) m_SplashCooldown -= dt;

            Transform playerTr = m_Origin.transform;
            Vector3 footPos = playerTr.position;

            // 1. Void fall-safety net
            if (footPos.y < minSafePlayerY)
            {
                ReturnPlayerToSafeDock();
                return;
            }

            // 2. Water wading detection at shin/ankle height (+0.15m above boots)
            Vector3 probePos = footPos + Vector3.up * 0.15f;
            bool inWater = WaterSurfaceVolume.IsPointInWater(probePos, 0.22f, 0.06f, out _);

            Vector3 planarNow = new Vector3(footPos.x, 0f, footPos.z);
            float planarDist = 0f;
            if (m_HasLastPos)
                planarDist = Vector3.Distance(planarNow, m_LastPlanarPos);
            m_LastPlanarPos = planarNow;
            m_HasLastPos = true;

            float planarSpeed = planarDist / dt;

            if (inWater && !m_WasInWater)
            {
                PlaySplash(0.48f, Random.Range(0.92f, 1.06f));
                m_WaterStepAccum = 0f;
            }
            else if (inWater && planarDist > 0.001f && planarDist < 1.5f)
            {
                m_WaterStepAccum += planarDist;
                if (m_WaterStepAccum >= stepDistanceInWater)
                {
                    m_WaterStepAccum = 0f;
                    PlaySplash(0.24f, Random.Range(0.78f, 0.96f));
                }
            }
            else if (!inWater)
            {
                m_WaterStepAccum = 0f;
            }

            UpdateWadingLoop(inWater && planarSpeed >= minMoveSpeedForLoop, planarSpeed, footPos, dt);
            m_WasInWater = inWater;
        }

        private void PlaySplash(float volume, float pitch)
        {
            if (oneShotSource == null || splashClip == null || m_SplashCooldown > 0f) return;
            if (m_Origin != null)
                oneShotSource.transform.position = m_Origin.transform.position + Vector3.up * 0.2f;
            oneShotSource.pitch = pitch;
            oneShotSource.PlayOneShot(splashClip, volume);
            m_SplashCooldown = 0.22f;
        }

        private void UpdateWadingLoop(bool movingInWater, float speed, Vector3 footPos, float dt)
        {
            if (wadingLoopSource == null || wadingLoopSource.clip == null) return;

            wadingLoopSource.transform.position = footPos + Vector3.up * 0.25f;
            if (movingInWater)
            {
                float norm = Mathf.Clamp01((speed - minMoveSpeedForLoop) / 1.4f);
                if (!wadingLoopSource.isPlaying)
                    wadingLoopSource.Play();
                wadingLoopSource.volume = Mathf.Lerp(wadingLoopSource.volume, Mathf.Lerp(0.10f, 0.30f, norm), dt * 8f);
                wadingLoopSource.pitch = Mathf.Lerp(0.82f, 1.08f, norm);
            }
            else
            {
                wadingLoopSource.volume = Mathf.Lerp(wadingLoopSource.volume, 0f, dt * 8f);
                if (wadingLoopSource.isPlaying && wadingLoopSource.volume < 0.01f)
                    wadingLoopSource.Pause();
            }
        }

        public void ReturnPlayerToSafeDock()
        {
            if (m_Origin == null) return;

            Vector3 target = safeReturnAnchor != null
                ? safeReturnAnchor.position + returnOffset
                : new Vector3(-6.5f, -3.10f, -17.4f);

            if (m_Controller != null) m_Controller.enabled = false;
            m_Origin.transform.position = target;
            if (m_Controller != null) m_Controller.enabled = true;
            Physics.SyncTransforms();

            m_HasLastPos = false;
            m_WasInWater = false;
            m_WaterStepAccum = 0f;
            WaterRespawnCount++;
            PlaySplash(0.55f, 0.85f);
        }
    }
}
