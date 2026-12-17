using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ProspectorJourney.Tutorial
{
    /// <summary>
    /// Controls physical ground scooping and pan pouring on any Shovel prefab instance:
    /// detects blade penetration + scooping travel into walkable dirt terrain, shows soil visual
    /// with scrape audio and sand particles, then pours into nearby GoldPanController when tilted.
    /// </summary>
    [DisallowMultipleComponent]
    public class ShovelScoopController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private GoldPanningConfig config;

        [Header("Shovel Geometry (Local Reference)")]
        [SerializeField] private Transform bladeCenterPoint;
        [SerializeField] private Transform bladeTipPoint;
        [SerializeField] private Transform dirtMoundTransform;
        [SerializeField] private Collider bladeTriggerCollider;

        [Header("Behavior")]
        [Tooltip("Require the shovel to be gripped in hand when scooping so dropped slides do not scoop.")]
        [SerializeField] private bool requireHeldToScoop = true;

        [Header("Particles & Audio")]
        [SerializeField] private ParticleSystem scoopSandParticles;
        [SerializeField] private ParticleSystem pourSandParticles;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip scrapeClip;
        [SerializeField] private AudioClip pourClip;
        [SerializeField] private AudioClip waterSplashClip;

        private XRGrabInteractable m_Grab;
        private bool m_HasDirt = false;
        private bool m_IsBladeInGround = false;
        private bool m_IsBladeInWater = false;
        private float m_ScoopTravel = 0f;
        private float m_OutOfGroundTimer = 0f;
        private float m_CooldownTimer = 0f;
        private float m_ScrapeFxCooldown = 0f;
        private float m_WaterSplashCooldown = 0f;

        private bool m_HasPrevBladePos = false;
        private Vector3 m_PrevBladePos;

        private static readonly Collider[] s_OverlapBuffer = new Collider[24];
        private static readonly RaycastHit[] s_RayBuffer = new RaycastHit[16];

        public GoldPanningConfig Config => config;
        public bool HasDirt => m_HasDirt;
        public bool IsBladeInGround => m_IsBladeInGround;
        public float CurrentScoopTravel => m_ScoopTravel;

        public event System.Action OnDirtScooped;

        public Vector3 BladeWorldCenter => bladeCenterPoint != null
            ? bladeCenterPoint.position
            : transform.TransformPoint(new Vector3(0f, 0.245f, 0.005f));

        public Vector3 BladeTipWorldPos => bladeTipPoint != null
            ? bladeTipPoint.position
            : transform.TransformPoint(new Vector3(0f, 0.290f, 0.003f));

        // +Z of tool-shovel faces upward when held via grip attach1; dirt mound rests on this face.
        public Vector3 ScoopUpNormal => bladeCenterPoint != null
            ? bladeCenterPoint.forward
            : transform.forward;

        private void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            if (m_Grab != null)
            {
                m_Grab.selectEntered.AddListener(OnSelectChanged);
                m_Grab.selectExited.AddListener(OnSelectReleased);
            }

            if (dirtMoundTransform != null)
                dirtMoundTransform.gameObject.SetActive(false);
        }

        private void Start()
        {
            // Ensure PlayerBodyCollision ignores our child trigger/colliders even if spawned dynamically.
            CharacterController cc = FindFirstObjectByType<CharacterController>();
            if (cc != null)
            {
                foreach (var col in GetComponentsInChildren<Collider>(true))
                {
                    if (col != null) Physics.IgnoreCollision(cc, col);
                }
            }
        }

        private void OnDestroy()
        {
            if (m_Grab != null)
            {
                m_Grab.selectEntered.RemoveListener(OnSelectChanged);
                m_Grab.selectExited.RemoveListener(OnSelectReleased);
            }
        }

        private void OnEnable()
        {
            m_HasPrevBladePos = false;
            m_ScoopTravel = 0f;
            m_OutOfGroundTimer = 0f;
            if (dirtMoundTransform != null)
                dirtMoundTransform.gameObject.SetActive(m_HasDirt);
        }

        private void OnDisable()
        {
            m_HasPrevBladePos = false;
            m_ScoopTravel = 0f;
            m_IsBladeInGround = false;
            m_IsBladeInWater = false;
        }

        private void OnSelectChanged(SelectEnterEventArgs _)
        {
            m_HasPrevBladePos = false;
            m_ScoopTravel = 0f;
        }

        private void OnSelectReleased(SelectExitEventArgs _)
        {
            m_HasPrevBladePos = false;
            m_ScoopTravel = 0f;
        }

        public void SetConfig(GoldPanningConfig newConfig) => config = newConfig;

        public void ClearDirt()
        {
            m_HasDirt = false;
            m_ScoopTravel = 0f;
            m_CooldownTimer = config != null ? config.scoopCooldown : 0.35f;
            if (dirtMoundTransform != null)
                dirtMoundTransform.gameObject.SetActive(false);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            if (m_CooldownTimer > 0f) m_CooldownTimer -= dt;
            if (m_ScrapeFxCooldown > 0f) m_ScrapeFxCooldown -= dt;
            if (m_WaterSplashCooldown > 0f) m_WaterSplashCooldown -= dt;

            UpdateWaterSplash();

            if (!m_HasDirt)
            {
                UpdateScoopDetection(dt);
            }
            else
            {
                m_IsBladeInGround = false;
                m_ScoopTravel = 0f;
                TryPourOntoPan();
            }
        }

        private void UpdateWaterSplash()
        {
            float grace = config != null ? config.waterSurfaceGraceHeight : 0.06f;
            bool inWater = WaterSurfaceVolume.IsPointInWater(BladeWorldCenter, 0.08f, grace, out _);
            if (inWater && !m_IsBladeInWater && m_WaterSplashCooldown <= 0f && audioSource != null && waterSplashClip != null)
            {
                bool isHeld = m_Grab != null && m_Grab.isSelected;
                if (isHeld)
                {
                    audioSource.PlayOneShot(waterSplashClip, 0.65f);
                    m_WaterSplashCooldown = 0.25f;
                }
            }
            m_IsBladeInWater = inWater;
        }

        private void UpdateScoopDetection(float dt)
        {
            bool isHeld = m_Grab == null || m_Grab.isSelected || !requireHeldToScoop;
            Vector3 bladePos = BladeWorldCenter;

            if (!isHeld || m_CooldownTimer > 0f)
            {
                m_IsBladeInGround = false;
                m_ScoopTravel = 0f;
                m_PrevBladePos = bladePos;
                m_HasPrevBladePos = true;
                return;
            }

            bool wasInGround = m_IsBladeInGround;
            m_IsBladeInGround = CheckBladeInScoopableGround();

            if (!m_HasPrevBladePos || dt > 0.25f)
            {
                m_PrevBladePos = bladePos;
                m_HasPrevBladePos = true;
                if (!m_IsBladeInGround)
                    m_ScoopTravel = 0f;
                return;
            }

            Vector3 delta = bladePos - m_PrevBladePos;
            m_PrevBladePos = bladePos;

            if (m_IsBladeInGround)
            {
                m_OutOfGroundTimer = 0f;

                // Entry frame only anchors ground contact so plunging/touching straight down never counts as scooping,
                // while preserving any scoop travel buffered within the <0.14s bump grace window.
                if (!wasInGround)
                {
                    return;
                }

                Vector3 planarDelta = new Vector3(delta.x, 0f, delta.z);
                float scoopStep = Mathf.Abs(delta.y) > planarDelta.magnitude * 2.2f + 0.008f
                    ? planarDelta.magnitude
                    : delta.magnitude;
                float speed = scoopStep / dt;
                float minSpeed = config != null ? config.minScoopSpeed : 0.10f;
                if (speed >= minSpeed)
                {
                    m_ScoopTravel += scoopStep;

                    if (m_ScrapeFxCooldown <= 0f)
                    {
                        m_ScrapeFxCooldown = 0.22f;
                        if (scoopSandParticles != null && !scoopSandParticles.isPlaying)
                            scoopSandParticles.Play();
                        if (audioSource != null && scrapeClip != null)
                            audioSource.PlayOneShot(scrapeClip, 0.35f);
                    }

                    float targetDist = config != null ? config.minScoopDistance : 0.11f;
                    if (m_ScoopTravel >= targetDist)
                    {
                        CompleteScoop();
                    }
                }
            }
            else
            {
                m_OutOfGroundTimer += dt;
                if (m_OutOfGroundTimer > 0.14f)
                {
                    m_ScoopTravel = 0f;
                }
            }
        }

        private bool CheckBladeInScoopableGround()
        {
            Vector3 center = BladeWorldCenter;
            Vector3 tip = BladeTipWorldPos;
            float margin = Mathf.Max(config != null ? config.groundProbeMargin : 0.11f, 0.15f);

            // 1. Direct bounding overlap around blade (accounts for 3x shovel collider half-thickness up to ~0.14m when flat)
            Vector3 halfExtents = new Vector3(0.13f, 0.16f, 0.15f);
            int overlapCount = Physics.OverlapBoxNonAlloc(
                center,
                halfExtents,
                s_OverlapBuffer,
                transform.rotation,
                ~0,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < overlapCount; i++)
            {
                Collider col = s_OverlapBuffer[i];
                s_OverlapBuffer[i] = null;
                if (col == null || col.transform.IsChildOf(transform))
                    continue;
                if (ScoopableGround.IsScoopableCollider(col))
                    return true;
            }

            // 2. Vertical depth ray against thin non-convex MeshCollider terrains so plunging deeper still counts,
            // while rejecting spots occluded from above by solid non-ground obstacles like the wooden pier.
            Vector3 probeTop = new Vector3(tip.x, Mathf.Max(center.y, tip.y) + 0.30f, tip.z);
            float rayLen = (probeTop.y - tip.y) + margin + 0.25f;
            int rayCount = Physics.RaycastNonAlloc(probeTop, Vector3.down, s_RayBuffer, rayLen, ~0, QueryTriggerInteraction.Ignore);

            float closestNonToolDist = float.MaxValue;
            Collider closestCol = null;
            float closestY = 0f;

            for (int i = 0; i < rayCount; i++)
            {
                RaycastHit hit = s_RayBuffer[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform))
                    continue;
                if (hit.collider.GetComponentInParent<XRGrabInteractable>() != null)
                    continue;

                if (hit.distance < closestNonToolDist)
                {
                    closestNonToolDist = hit.distance;
                    closestCol = hit.collider;
                    closestY = hit.point.y;
                }
            }

            if (closestCol != null && ScoopableGround.IsScoopableCollider(closestCol))
            {
                // Blade tip is at or below the ground surface (within small tolerance)
                if (tip.y <= closestY + margin && tip.y >= closestY - 0.35f)
                    return true;
            }

            return false;
        }

        private void CompleteScoop()
        {
            m_HasDirt = true;
            m_ScoopTravel = 0f;

            if (dirtMoundTransform != null)
                dirtMoundTransform.gameObject.SetActive(true);

            if (scoopSandParticles != null)
                scoopSandParticles.Play();

            if (audioSource != null && scrapeClip != null)
                audioSource.PlayOneShot(scrapeClip, 0.85f);

            TriggerHandHaptic(0.40f, 0.12f);
            OnDirtScooped?.Invoke();
        }

        private void TryPourOntoPan()
        {
            float tiltDotMax = config != null ? config.pourTiltDotThreshold : 0.45f;
            float upDot = Vector3.Dot(ScoopUpNormal, Vector3.up);
            if (upDot > tiltDotMax)
                return;

            IReadOnlyList<GoldPanController> pans = GoldPanController.ActivePans;
            if (pans == null || pans.Count == 0)
                return;

            float maxHoriz = config != null ? config.pourMaxHorizontalDistance : 0.30f;
            float minY = config != null ? config.pourMinHeightAbovePan : 0.02f;
            float maxY = config != null ? config.pourMaxHeightAbovePan : 0.65f;

            Vector3 bladePos = BladeWorldCenter;
            GoldPanController bestPan = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < pans.Count; i++)
            {
                GoldPanController pan = pans[i];
                if (pan == null || !pan.gameObject.activeInHierarchy || !pan.CanAcceptPour)
                    continue;

                Vector3 bowlPos = pan.BowlWorldCenter;
                float dy = bladePos.y - bowlPos.y;
                if (dy < minY || dy > maxY)
                    continue;

                float dx = bladePos.x - bowlPos.x;
                float dz = bladePos.z - bowlPos.z;
                float horizSq = dx * dx + dz * dz;
                if (horizSq <= maxHoriz * maxHoriz && horizSq < bestDistSq)
                {
                    bestDistSq = horizSq;
                    bestPan = pan;
                }
            }

            if (bestPan != null && bestPan.TryReceiveDirtPour())
            {
                if (pourSandParticles != null)
                {
                    pourSandParticles.transform.rotation = Quaternion.LookRotation(Vector3.down);
                    pourSandParticles.Play();
                }

                if (audioSource != null && pourClip != null)
                    audioSource.PlayOneShot(pourClip, 0.75f);

                TriggerHandHaptic(0.25f, 0.08f);
                ClearDirt();
            }
        }

        private void TriggerHandHaptic(float amplitude, float duration)
        {
            if (m_Grab == null || m_Grab.interactorsSelecting.Count == 0)
                return;

            for (int i = 0; i < m_Grab.interactorsSelecting.Count; i++)
            {
                var interactor = m_Grab.interactorsSelecting[i];
                if (interactor == null) continue;

                string n = interactor.transform.name;
                string pn = interactor.transform.parent != null ? interactor.transform.parent.name : "";
                bool isLeft = n.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                              pn.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0;

                XRNode node = isLeft ? XRNode.LeftHand : XRNode.RightHand;
                InputDevice device = InputDevices.GetDeviceAtXRNode(node);
                if (device.isValid && device.TryGetHapticCapabilities(out HapticCapabilities caps) && caps.supportsImpulse)
                {
                    device.SendHapticImpulse(0, amplitude, duration);
                }
            }
        }
    }
}
