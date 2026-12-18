using Unity.XR.CoreUtils;
using UnityEngine;
using ProspectorJourney.Room;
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
        [SerializeField] private AudioClip[] waterFootstepClips;
        [SerializeField] private AudioClip[] waterEntryClips;
        [SerializeField] private float stepDistanceInWater = 0.62f;
        [SerializeField] private float stepCooldown = 0.28f;
        [SerializeField] private float minMoveSpeedForLoop = 0.24f;
        [SerializeField] private float maxWadingLoopVolume = 0.13f;

        private XROrigin m_Origin;
        private CharacterController m_Controller;
        private PlayerBodyCollision m_BodyCollision;
        private Vector3 m_LastPlanarPos;
        private bool m_HasLastPos;
        private bool m_WasInWater;
        private float m_WaterStepAccum;
        private float m_SplashCooldown;
        private int m_LastStepClipIndex = -1;
        private int m_LastEntryClipIndex = -1;

        public bool IsPlayerInWater => m_WasInWater;
        public int WaterRespawnCount { get; private set; }
        public int WaterFootstepClipCount => waterFootstepClips != null ? waterFootstepClips.Length : 0;
        public int WaterEntryClipCount => waterEntryClips != null ? waterEntryClips.Length : 0;
        public AudioClip WadingLoopClip => wadingLoopSource != null ? wadingLoopSource.clip : null;

        private void Awake()
        {
            ResolvePlayer();
        }

        private void ResolvePlayer()
        {
            if (m_Origin == null)
                m_Origin = FindFirstObjectByType<XROrigin>();
            if (m_Origin != null)
            {
                if (m_Controller == null)
                    m_Controller = m_Origin.GetComponent<CharacterController>();
                if (m_BodyCollision == null)
                    m_BodyCollision = m_Origin.GetComponent<PlayerBodyCollision>();
            }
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
            bool isTeleportJump = false;
            if (m_HasLastPos)
            {
                planarDist = Vector3.Distance(planarNow, m_LastPlanarPos);
                if (planarDist >= 1.5f)
                    isTeleportJump = true;
            }
            m_LastPlanarPos = planarNow;
            m_HasLastPos = true;

            float planarSpeed = isTeleportJump ? 0f : (planarDist / dt);

            if (inWater && !m_WasInWater)
            {
                PlayWaterEntry(0.38f, Random.Range(0.95f, 1.05f));
                m_WaterStepAccum = 0f;
            }
            else if (inWater && !isTeleportJump && planarDist > 0.001f)
            {
                m_WaterStepAccum += planarDist;
                if (m_WaterStepAccum >= stepDistanceInWater)
                {
                    m_WaterStepAccum = 0f;
                    PlayWaterStep(Random.Range(0.32f, 0.42f), Random.Range(0.94f, 1.06f));
                }
            }
            else if (!inWater)
            {
                m_WaterStepAccum = 0f;
            }

            if (isTeleportJump)
                m_WaterStepAccum = 0f;

            UpdateWadingLoop(!isTeleportJump && inWater && planarSpeed >= minMoveSpeedForLoop, planarSpeed, footPos, dt);
            m_WasInWater = inWater;
        }

        public AudioClip PlayWaterStep(float volume = 0.36f, float pitch = 1f)
        {
            AudioClip clip = PickNextClip(waterFootstepClips, ref m_LastStepClipIndex) ?? splashClip;
            return PlayOneShotClip(clip, volume, pitch);
        }

        public AudioClip PlayWaterEntry(float volume = 0.38f, float pitch = 1f)
        {
            AudioClip clip = PickNextClip(waterEntryClips, ref m_LastEntryClipIndex)
                ?? PickNextClip(waterFootstepClips, ref m_LastStepClipIndex)
                ?? splashClip;
            return PlayOneShotClip(clip, volume, pitch);
        }

        private AudioClip PickNextClip(AudioClip[] pool, ref int lastIndex)
        {
            if (pool == null || pool.Length == 0) return null;
            if (pool.Length == 1)
            {
                lastIndex = 0;
                return pool[0];
            }

            int idx = Random.Range(0, pool.Length);
            if (idx == lastIndex)
                idx = (idx + 1 + Random.Range(0, pool.Length - 1)) % pool.Length;

            lastIndex = idx;
            return pool[idx];
        }

        private AudioClip PlayOneShotClip(AudioClip clip, float volume, float pitch)
        {
            if (oneShotSource == null || clip == null || m_SplashCooldown > 0f) return null;
            if (m_Origin != null)
                oneShotSource.transform.position = m_Origin.transform.position + Vector3.up * 0.15f;
            oneShotSource.PlayOneShot(clip, volume);
            m_SplashCooldown = stepCooldown;
            return clip;
        }

        private void UpdateWadingLoop(bool movingInWater, float speed, Vector3 footPos, float dt)
        {
            if (wadingLoopSource == null || wadingLoopSource.clip == null) return;

            wadingLoopSource.transform.position = footPos + Vector3.up * 0.18f;
            if (movingInWater)
            {
                float norm = Mathf.Clamp01((speed - minMoveSpeedForLoop) / 1.35f);
                if (!wadingLoopSource.isPlaying)
                    wadingLoopSource.Play();
                float targetVol = Mathf.Lerp(maxWadingLoopVolume * 0.35f, maxWadingLoopVolume, norm);
                wadingLoopSource.volume = Mathf.Lerp(wadingLoopSource.volume, targetVol, dt * 6f);
                wadingLoopSource.pitch = Mathf.Lerp(0.95f, 1.05f, norm);
            }
            else
            {
                wadingLoopSource.volume = Mathf.Lerp(wadingLoopSource.volume, 0f, dt * 7f);
                if (wadingLoopSource.isPlaying && wadingLoopSource.volume < 0.005f)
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
            if (m_BodyCollision != null) m_BodyCollision.ResetVerticalVelocity();
            Physics.SyncTransforms();

            m_HasLastPos = false;
            m_WasInWater = false;
            m_WaterStepAccum = 0f;
            WaterRespawnCount++;
            m_SplashCooldown = 0f;
            PlayWaterEntry(0.45f, 0.92f);
        }
    }
}
