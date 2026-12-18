using System;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ProspectorJourney.Tutorial
{
    public enum PanState
    {
        Empty,
        HasSand,
        GoldRevealed
    }

    /// <summary>
    /// Controls VR gold panning behavior on any pan prefab instance:
    /// accepts dirt pours from ShovelScoopController, tracks water immersion,
    /// measures smooth circular washing motion, enforces spill thresholds,
    /// and reveals/auto-collects weighted tutorial gold nuggets.
    /// </summary>
    [DisallowMultipleComponent]
    public class GoldPanController : MonoBehaviour
    {
        private static readonly List<GoldPanController> s_ActivePans = new List<GoldPanController>();
        public static IReadOnlyList<GoldPanController> ActivePans => s_ActivePans;

        [Header("Configuration")]
        [SerializeField] private GoldPanningConfig config;
        [Tooltip("When enabled (e.g. in Tutorial scene), panning always reveals a Gold Nugget instead of empty/base ore.")]
        [SerializeField] private bool guaranteeGoldDrop = false;

        [Header("References")]
        [SerializeField] private Transform bowlCenterPoint;
        [SerializeField] private Transform sandMoundTransform;
        [SerializeField] private Transform goldSpawnPoint;
        [SerializeField] private Transform diegeticSwirlRing;
        [SerializeField] private Renderer diegeticRingRenderer;

        [Header("Particle Systems")]
        [SerializeField] private ParticleSystem washParticles;
        [SerializeField] private ParticleSystem spillParticles;
        [SerializeField] private ParticleSystem goldSparkleParticles;

        [Header("Audio")]
        [SerializeField] private AudioSource oneShotAudio;
        [SerializeField] private AudioSource washLoopAudio;
        [SerializeField] private AudioClip pourReceiveClip;
        [SerializeField] private AudioClip waterEnterClip;
        [SerializeField] private AudioClip spillClip;
        [SerializeField] private AudioClip goldRevealClip;
        [SerializeField] private AudioClip emptyRevealClip;
        [SerializeField] private AudioClip goldCollectClip;

        private XRGrabInteractable m_Grab;
        private Rigidbody m_Rigidbody;

        private PanState m_State = PanState.Empty;
        private float m_SandProgress = 0f;
        private bool m_IsInWater = false;
        private bool m_PrevInWater = false;
        private float m_WaterSplashCooldown = 0f;

        // Motion & circular gesture tracking
        private XROrigin m_XROrigin;
        private bool m_HasPrevOrigin = false;
        private Vector3 m_PrevOriginPos;
        private bool m_HasPrevSample = false;
        private Vector3 m_PrevPos;
        private Vector3 m_SmoothedVel;
        private Vector3 m_PrevSmoothedVel;
        private Vector3 m_SmoothedAccelVec;
        private Vector2 m_PrevDirXZ;
        private bool m_HasPrevDir = false;
        private float m_SignedOmega = 0f;
        private float m_CircleArcRad = 0f;
        private int m_ArcSign = 0;

        // Spill grace accumulators & pour settle timer
        private float m_OverspeedTimer = 0f;
        private float m_JerkTimer = 0f;
        private float m_TiltTimer = 0f;
        private float m_PourGraceTimer = 0f;
        private float m_TeleportGraceTimer = 0f;

        private const float TeleportOriginJumpSqrThreshold = 0.35f * 0.35f;

        // Revealed gold runtime tracking
        private GameObject m_ActiveGoldVisual;
        private GoldRarityTier m_PendingTier;
        private float m_GoldRevealTimer = 0f;
        private float m_LastWashEffectiveness = 0f;

        private MaterialPropertyBlock m_RingPropBlock;
        private static readonly int s_BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int s_ColorId = Shader.PropertyToID("_Color");

        public GoldPanningConfig Config => config;
        public PanState CurrentState => m_State;
        public float SandProgress => m_SandProgress;
        public bool IsInWater => m_IsInWater;
        public bool CanAcceptPour => m_State == PanState.Empty;
        public float LastWashEffectiveness => m_LastWashEffectiveness;
        public Vector3 BowlWorldCenter => bowlCenterPoint != null ? bowlCenterPoint.position : transform.position;
        public Vector3 BowlUpNormal => bowlCenterPoint != null ? bowlCenterPoint.up : transform.up;

        public event Action OnDirtPoured;
        public event Action<GoldRarityTier> OnGoldRevealed;
        public event Action<GoldRarityTier> OnGoldCollected;
        public event Action OnEmptyPanRevealed;
        public event Action OnSandSpilled;

        public bool GuaranteeGoldDrop => guaranteeGoldDrop;
        public void SetGuaranteedGoldDrop(bool guaranteed) => guaranteeGoldDrop = guaranteed;

        private void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Rigidbody = GetComponent<Rigidbody>();
            m_RingPropBlock = new MaterialPropertyBlock();

            if (m_Grab != null)
            {
                m_Grab.selectEntered.AddListener(OnGrabChanged);
                m_Grab.selectExited.AddListener(OnGrabReleased);
            }

            if (sandMoundTransform != null)
                sandMoundTransform.gameObject.SetActive(false);

            if (diegeticSwirlRing != null)
                diegeticSwirlRing.gameObject.SetActive(false);

            if (washLoopAudio != null)
            {
                washLoopAudio.loop = true;
                washLoopAudio.volume = 0f;
            }
        }

        private void OnDestroy()
        {
            if (m_Grab != null)
            {
                m_Grab.selectEntered.RemoveListener(OnGrabChanged);
                m_Grab.selectExited.RemoveListener(OnGrabReleased);
            }
        }

        private void OnEnable()
        {
            if (!s_ActivePans.Contains(this))
                s_ActivePans.Add(this);
            if (m_XROrigin == null)
                m_XROrigin = FindFirstObjectByType<XROrigin>();
            IgnorePlayerBodyCollisions();
            ResetMotionTracking();
            RefreshVisuals();
        }

        private void IgnorePlayerBodyCollisions()
        {
            CharacterController cc = FindFirstObjectByType<CharacterController>();
            if (cc == null) return;
            foreach (var col in GetComponentsInChildren<Collider>(true))
            {
                if (col != null) Physics.IgnoreCollision(cc, col);
            }
        }

        private void OnDisable()
        {
            s_ActivePans.Remove(this);

            // Prevent gold loss or state lock if the pan is pocketed into inventory mid-reveal.
            if (m_State == PanState.GoldRevealed)
            {
                CollectRevealedGoldNow();
            }

            m_IsInWater = false;
            m_PrevInWater = false;
            m_TeleportGraceTimer = 0f;
            StopLoopAudio();
            if (washParticles != null && washParticles.isPlaying)
                washParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void OnGrabChanged(SelectEnterEventArgs _) => ResetMotionTracking();
        private void OnGrabReleased(SelectExitEventArgs _) => ResetMotionTracking();

        public void SetConfig(GoldPanningConfig newConfig)
        {
            config = newConfig;
        }

        public bool TryReceiveDirtPour()
        {
            if (m_State != PanState.Empty)
                return false;

            m_State = PanState.HasSand;
            m_SandProgress = 1.0f;
            m_PourGraceTimer = 0.15f;
            ResetMotionTracking();
            RefreshVisuals();

            if (oneShotAudio != null && pourReceiveClip != null)
                oneShotAudio.PlayOneShot(pourReceiveClip, 0.75f);

            OnDirtPoured?.Invoke();
            return true;
        }

        public void ForceResetForRecovery()
        {
            if (m_ActiveGoldVisual != null)
            {
                Destroy(m_ActiveGoldVisual);
                m_ActiveGoldVisual = null;
            }
            m_State = PanState.Empty;
            m_SandProgress = 0f;
            m_IsInWater = false;
            m_PrevInWater = false;
            m_TeleportGraceTimer = 0f;
            ResetMotionTracking();
            StopLoopAudio();
            RefreshVisuals();
        }

        private void ResetMotionTracking()
        {
            m_HasPrevOrigin = false;
            m_HasPrevSample = false;
            m_SmoothedVel = Vector3.zero;
            m_PrevSmoothedVel = Vector3.zero;
            m_SmoothedAccelVec = Vector3.zero;
            m_HasPrevDir = false;
            m_SignedOmega = 0f;
            m_CircleArcRad = 0f;
            m_ArcSign = 0;
            m_OverspeedTimer = 0f;
            m_JerkTimer = 0f;
            m_TiltTimer = 0f;
            m_LastWashEffectiveness = 0f;
        }

        private void FixedUpdate()
        {
            float fdt = Time.fixedDeltaTime;
            if (fdt <= 0.0001f)
                return;

            if (m_XROrigin == null)
                m_XROrigin = FindFirstObjectByType<XROrigin>();

            bool isHeld = m_Grab != null && m_Grab.isSelected;
            Vector3 originDelta = Vector3.zero;
            if (m_XROrigin != null)
            {
                Vector3 curOriginPos = m_XROrigin.transform.position;
                if (m_HasPrevOrigin)
                {
                    originDelta = curOriginPos - m_PrevOriginPos;
                    if (isHeld && originDelta.sqrMagnitude >= TeleportOriginJumpSqrThreshold)
                    {
                        ResetMotionTracking();
                        m_PrevOriginPos = curOriginPos;
                        m_HasPrevOrigin = true;
                        m_PrevPos = BowlWorldCenter;
                        m_HasPrevSample = true;
                        m_TeleportGraceTimer = 0.25f;
                        return;
                    }
                }
                m_PrevOriginPos = curOriginPos;
                m_HasPrevOrigin = true;
            }

            Vector3 curPos = BowlWorldCenter;
            if (!m_HasPrevSample)
            {
                m_PrevPos = curPos;
                m_SmoothedVel = Vector3.zero;
                m_PrevSmoothedVel = Vector3.zero;
                m_SmoothedAccelVec = Vector3.zero;
                m_HasPrevSample = true;
                return;
            }

            Vector3 panDelta = curPos - m_PrevPos;
            m_PrevPos = curPos;
            if (isHeld && m_XROrigin != null)
                panDelta -= originDelta;

            Vector3 rawVel = panDelta / fdt;

            float velAlpha = 1f - Mathf.Exp(-fdt / 0.08f);
            m_SmoothedVel = Vector3.Lerp(m_SmoothedVel, rawVel, velAlpha);

            Vector3 rawAccelVec = (m_SmoothedVel - m_PrevSmoothedVel) / fdt;
            m_PrevSmoothedVel = m_SmoothedVel;

            float accelAlpha = 1f - Mathf.Exp(-fdt / 0.09f);
            m_SmoothedAccelVec = Vector3.Lerp(m_SmoothedAccelVec, rawAccelVec, accelAlpha);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;

            if (m_WaterSplashCooldown > 0f) m_WaterSplashCooldown -= dt;
            if (m_TeleportGraceTimer > 0f) m_TeleportGraceTimer = Mathf.Max(0f, m_TeleportGraceTimer - dt);

            UpdateWaterOverlap();

            if (m_State == PanState.HasSand)
            {
                if (m_PourGraceTimer > 0f) m_PourGraceTimer -= dt;
                ProcessSandState(dt);
            }
            else if (m_State == PanState.GoldRevealed)
            {
                m_GoldRevealTimer += dt;
                UpdateWashLoopAudio(GetUnderwaterSwishLevel() * 0.35f);
                float delay = config != null ? config.goldRevealCollectDelay : 1.4f;
                if (m_GoldRevealTimer >= delay)
                {
                    CollectRevealedGoldNow();
                }
            }
            else
            {
                UpdateWashLoopAudio(GetUnderwaterSwishLevel() * 0.40f);
                UpdateDiegeticHint(0f, 0f);
            }
        }

        private void UpdateWaterOverlap()
        {
            float grace = config != null ? config.waterSurfaceGraceHeight : 0.06f;
            m_IsInWater = WaterSurfaceVolume.IsPointInWater(BowlWorldCenter, 0.14f, grace, out _);

            if (m_IsInWater && !m_PrevInWater && m_WaterSplashCooldown <= 0f && oneShotAudio != null && waterEnterClip != null)
            {
                float speed = m_SmoothedVel.magnitude;
                bool isHeld = m_Grab != null && m_Grab.isSelected;
                if (speed > 0.02f || isHeld)
                {
                    oneShotAudio.PlayOneShot(waterEnterClip, Mathf.Clamp(0.35f + speed * 0.45f, 0.35f, 0.92f));
                    m_WaterSplashCooldown = 0.18f;
                }
            }
            m_PrevInWater = m_IsInWater;
        }

        private float GetUnderwaterSwishLevel()
        {
            if (!m_IsInWater || !m_HasPrevSample)
                return 0f;

            float speed = m_SmoothedVel.magnitude;
            return Mathf.Clamp01((speed - 0.08f) / 0.45f);
        }

        private void ProcessSandState(float dt)
        {
            Vector3 curPos = BowlWorldCenter;
            float maxSpeed = config != null ? config.maxAllowedSpeed : 1.65f;
            float overspeedGrace = config != null ? config.overspeedGraceTime : 0.10f;
            float maxAccel = config != null ? config.maxAllowedAccel : 14.0f;
            float jerkGrace = config != null ? config.jerkGraceTime : 0.10f;
            float maxTilt = config != null ? config.maxAllowedTiltAngle : 48.0f;
            float tiltGrace = config != null ? config.tiltGraceTime : 0.14f;

            bool inGrace = m_PourGraceTimer > 0f || m_TeleportGraceTimer > 0f;

            // Tilt check can run independently of prior velocity sample
            float tiltAngle = Vector3.Angle(BowlUpNormal, Vector3.up);
            if (!inGrace && tiltAngle > maxTilt)
            {
                m_TiltTimer += dt;
                if (m_TiltTimer >= tiltGrace)
                {
                    TriggerSpill("Tilt", tiltAngle, maxTilt);
                    return;
                }
            }
            else
            {
                m_TiltTimer = Mathf.Max(0f, m_TiltTimer - dt * 2f);
            }

            if (!m_HasPrevSample)
            {
                UpdateDiegeticHint(tiltAngle / Mathf.Max(1f, maxTilt), 0f);
                return;
            }

            float speed3D = m_SmoothedVel.magnitude;
            float accelMag = m_SmoothedAccelVec.magnitude;

            if (!inGrace)
            {
                if (speed3D > maxSpeed)
                {
                    m_OverspeedTimer += dt;
                    if (m_OverspeedTimer >= overspeedGrace)
                    {
                        TriggerSpill("Speed", speed3D, maxSpeed);
                        return;
                    }
                }
                else
                {
                    m_OverspeedTimer = Mathf.Max(0f, m_OverspeedTimer - dt * 2f);
                }

                if (accelMag > maxAccel)
                {
                    m_JerkTimer += dt;
                    if (m_JerkTimer >= jerkGrace)
                    {
                        TriggerSpill("Accel/Jerk", accelMag, maxAccel);
                        return;
                    }
                }
                else
                {
                    m_JerkTimer = Mathf.Max(0f, m_JerkTimer - dt * 2f);
                }
            }

            // Evaluate smooth circular panning effectiveness
            float effectiveness = ComputeCircularEffectiveness(dt, speed3D, accelMag, maxAccel);
            m_LastWashEffectiveness = (m_IsInWater && effectiveness > 0f) ? effectiveness : 0f;

            if (m_IsInWater && effectiveness > 0f)
            {
                float drainRate = config != null ? config.baseSandDrainPerSecond : 0.24f;
                m_SandProgress = Mathf.Max(0f, m_SandProgress - drainRate * effectiveness * dt);
                UpdateSandVisualScale();

                if (m_SandProgress <= 0.001f)
                {
                    RevealGold();
                    return;
                }
            }

            UpdateWashFeedback(m_LastWashEffectiveness);
            UpdateDiegeticHint(tiltAngle / Mathf.Max(1f, maxTilt), m_LastWashEffectiveness);
        }

        private float ComputeCircularEffectiveness(float dt, float speed3D, float accelMag, float maxAccel)
        {
            float minSpeed = config != null ? config.minCircleSpeed : 0.08f;
            float optSpeed = config != null ? config.optimalCircleSpeed : 0.38f;
            float minOmega = config != null ? config.minAngularRateRad : 1.5f;
            float optOmega = config != null ? config.optimalAngularRateRad : 4.5f;

            Vector2 velXZ = new Vector2(m_SmoothedVel.x, m_SmoothedVel.z);
            float horizSpeed = velXZ.magnitude;

            if (horizSpeed < minSpeed)
            {
                m_SignedOmega = Mathf.Lerp(m_SignedOmega, 0f, 1f - Mathf.Exp(-dt / 0.20f));
                m_CircleArcRad = Mathf.Max(0f, m_CircleArcRad - dt * 2f);
                m_HasPrevDir = false;
                return 0f;
            }

            Vector2 curDir = velXZ / horizSpeed;
            if (!m_HasPrevDir)
            {
                m_PrevDirXZ = curDir;
                m_HasPrevDir = true;
                return 0f;
            }

            float stepDeg = Vector2.SignedAngle(m_PrevDirXZ, curDir);
            m_PrevDirXZ = curDir;

            // Linear shake turnarounds cause sudden near-180 direction reversals: discard arc warmup.
            if (Mathf.Abs(stepDeg) > 80f)
            {
                m_CircleArcRad = 0f;
                m_SignedOmega *= 0.25f;
                return 0f;
            }

            float stepRad = stepDeg * Mathf.Deg2Rad;
            float instOmega = Mathf.Clamp(stepRad / dt, -14f, 14f);
            float omegaAlpha = 1f - Mathf.Exp(-dt / 0.28f);
            m_SignedOmega = Mathf.Lerp(m_SignedOmega, instOmega, omegaAlpha);

            int curSign = stepRad > 0.0005f ? 1 : (stepRad < -0.0005f ? -1 : 0);
            if (curSign != 0)
            {
                if (m_ArcSign == 0 || curSign == m_ArcSign)
                {
                    m_ArcSign = curSign;
                    m_CircleArcRad = Mathf.Min(Mathf.PI * 2f, m_CircleArcRad + Mathf.Abs(stepRad));
                }
                else
                {
                    // Reversing direction erodes accumulated arc instead of stalling high-FPS headsets at m_ArcSign == 0
                    m_CircleArcRad = Mathf.Max(0f, m_CircleArcRad - Mathf.Abs(stepRad) * 2.5f);
                    if (m_CircleArcRad <= 0.05f)
                    {
                        m_ArcSign = curSign;
                        m_CircleArcRad = Mathf.Abs(stepRad);
                    }
                }
            }

            // Require ~35 deg continuous turn before filtering engages.
            if (m_CircleArcRad < 0.6f)
                return 0f;

            float absOmega = Mathf.Abs(m_SignedOmega);
            if (absOmega < minOmega)
                return 0f;

            float speedNorm = Mathf.Clamp01((horizSpeed - minSpeed) / Mathf.Max(0.05f, optSpeed - minSpeed));
            float speedFactor = Mathf.Lerp(0.30f, 1.0f, speedNorm);

            float omegaNorm = Mathf.Clamp01((absOmega - minOmega) / Mathf.Max(0.2f, optOmega - minOmega));
            float turnFactor = Mathf.Lerp(0.35f, 1.0f, omegaNorm);

            float smoothness = Mathf.Clamp01(1f - accelMag / Mathf.Max(1f, maxAccel * 0.85f));
            float smoothFactor = Mathf.Lerp(0.45f, 1.0f, smoothness);

            return Mathf.Clamp01(speedFactor * turnFactor * smoothFactor);
        }

        private void TriggerSpill(string reason, float measured, float limit)
        {
            Debug.Log($"[GoldPanController] Sand spilled on '{name}' ({reason}: {measured:F2} > limit {limit:F2}).");
            m_State = PanState.Empty;
            m_SandProgress = 0f;
            ResetMotionTracking();
            StopLoopAudio();
            RefreshVisuals();

            if (spillParticles != null)
                spillParticles.Play();

            if (oneShotAudio != null && spillClip != null)
                oneShotAudio.PlayOneShot(spillClip, 0.85f);

            OnSandSpilled?.Invoke();
        }

        private void RevealGold()
        {
            m_SandProgress = 0f;
            m_GoldRevealTimer = 0f;
            StopLoopAudio();

            if (washParticles != null && washParticles.isPlaying)
                washParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);

            if (sandMoundTransform != null)
                sandMoundTransform.gameObject.SetActive(false);

            UpdateDiegeticHint(0f, 0f);

            if (config != null)
            {
                bool configAllowsGold = true;
                if (config.materialDrops != null && config.materialDrops.Length > 0)
                {
                    configAllowsGold = false;
                    for (int i = 0; i < config.materialDrops.Length; i++)
                    {
                        if (config.materialDrops[i].materialType == PanningMaterialType.Gold && config.materialDrops[i].weight > 0f)
                        {
                            configAllowsGold = true;
                            break;
                        }
                    }
                }
                m_PendingTier = (guaranteeGoldDrop && configAllowsGold) ? config.RollGoldTier() : config.RollPanningDrop();
            }
            else
                m_PendingTier = new GoldRarityTier
                {
                    materialType = PanningMaterialType.Gold,
                    size = GoldRaritySize.S,
                    displayName = "Bongkahan Emas Kecil (S)",
                    weight = 1f,
                    scaleMultiplier = 1f,
                    sparkleColor = Color.yellow
                };

            if (m_PendingTier.IsEmpty)
            {
                m_State = PanState.Empty;
                ResetMotionTracking();
                RefreshVisuals();

                if (oneShotAudio != null)
                {
                    AudioClip clip = emptyRevealClip != null ? emptyRevealClip : spillClip;
                    if (clip != null)
                        oneShotAudio.PlayOneShot(clip, 0.70f);
                }

                var inv = ProspectorJourney.Room.ProspectorInventory.Instance;
                if (inv != null)
                {
                    inv.ShowToast("Zonk! Tidak ada logam di pasir ini.");
                }

                OnEmptyPanRevealed?.Invoke();
                return;
            }

            m_State = PanState.GoldRevealed;
            SpawnRevealedGoldVisual(m_PendingTier);

            if (goldSparkleParticles != null)
            {
                var main = goldSparkleParticles.main;
                main.startColor = m_PendingTier.sparkleColor;
                goldSparkleParticles.Play();
            }

            if (oneShotAudio != null && goldRevealClip != null)
            {
                float vol = m_PendingTier.materialType == PanningMaterialType.Gold ? 0.95f :
                            m_PendingTier.materialType == PanningMaterialType.Silver ? 0.85f : 0.72f;
                oneShotAudio.PlayOneShot(goldRevealClip, vol);
            }

            OnGoldRevealed?.Invoke(m_PendingTier);
        }

        private void SpawnRevealedGoldVisual(GoldRarityTier tier)
        {
            if (m_ActiveGoldVisual != null)
                Destroy(m_ActiveGoldVisual);

            Transform anchor = goldSpawnPoint != null ? goldSpawnPoint : transform;
            m_ActiveGoldVisual = new GameObject($"Revealed_{tier.materialType}_{tier.size}");
            m_ActiveGoldVisual.transform.SetParent(anchor, false);
            m_ActiveGoldVisual.transform.localPosition = Vector3.zero;
            m_ActiveGoldVisual.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            m_ActiveGoldVisual.transform.localScale = Vector3.one * Mathf.Max(0.1f, tier.scaleMultiplier);

            if (tier.mesh != null)
            {
                m_ActiveGoldVisual.AddComponent<MeshFilter>().sharedMesh = tier.mesh;
                var mr = m_ActiveGoldVisual.AddComponent<MeshRenderer>();
                mr.sharedMaterial = tier.material;
            }
        }

        public void CollectRevealedGoldNow()
        {
            if (m_State != PanState.GoldRevealed)
                return;

            Vector3 startPos = m_ActiveGoldVisual != null ? m_ActiveGoldVisual.transform.position : BowlWorldCenter;
            Quaternion startRot = m_ActiveGoldVisual != null ? m_ActiveGoldVisual.transform.rotation : transform.rotation;
            Vector3 startScale = m_ActiveGoldVisual != null ? m_ActiveGoldVisual.transform.lossyScale : Vector3.one;

            if (m_ActiveGoldVisual != null)
            {
                Destroy(m_ActiveGoldVisual);
                m_ActiveGoldVisual = null;
            }

            m_State = PanState.Empty;
            m_SandProgress = 0f;
            m_GoldRevealTimer = 0f;
            ResetMotionTracking();
            RefreshVisuals();

            float flyDur = config != null ? config.goldFlyDuration : 0.65f;
            GoldRarityTier collectedTier = m_PendingTier;
            GoldCollectFlyEffect.SpawnAndFly(collectedTier, startPos, startRot, startScale, flyDur, goldCollectClip);
            OnGoldCollected?.Invoke(collectedTier);
        }

        private void RefreshVisuals()
        {
            UpdateSandVisualScale();
        }

        private void UpdateSandVisualScale()
        {
            if (sandMoundTransform == null) return;

            bool show = m_State == PanState.HasSand && m_SandProgress > 0.001f;
            if (sandMoundTransform.gameObject.activeSelf != show)
                sandMoundTransform.gameObject.SetActive(show);

            if (show)
            {
                float xzScale = Mathf.Lerp(0.40f, 1.0f, m_SandProgress);
                float yScale = Mathf.Lerp(0.06f, 1.0f, m_SandProgress);
                sandMoundTransform.localScale = new Vector3(xzScale, yScale, xzScale);
            }
        }

        private void UpdateWashFeedback(float effectiveness)
        {
            if (washParticles != null)
            {
                if (effectiveness > 0.05f)
                {
                    var emission = washParticles.emission;
                    emission.rateOverTimeMultiplier = Mathf.Lerp(10f, 45f, effectiveness);
                    if (!washParticles.isPlaying)
                        washParticles.Play();
                }
                else if (washParticles.isPlaying)
                {
                    washParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            float audioIntensity = Mathf.Max(effectiveness, GetUnderwaterSwishLevel() * 0.40f);
            UpdateWashLoopAudio(audioIntensity);
        }

        private void UpdateWashLoopAudio(float intensity)
        {
            if (washLoopAudio == null || washLoopAudio.clip == null) return;

            if (intensity > 0.05f)
            {
                if (!washLoopAudio.isPlaying)
                    washLoopAudio.Play();
                washLoopAudio.volume = Mathf.Lerp(washLoopAudio.volume, Mathf.Lerp(0.14f, 0.62f, intensity), Time.deltaTime * 10f);
                washLoopAudio.pitch = Mathf.Lerp(0.85f, 1.25f, intensity);
            }
            else
            {
                washLoopAudio.volume = Mathf.Lerp(washLoopAudio.volume, 0f, Time.deltaTime * 8f);
                if (washLoopAudio.isPlaying && washLoopAudio.volume < 0.01f)
                    washLoopAudio.Pause();
            }
        }

        private void StopLoopAudio()
        {
            if (washLoopAudio != null && washLoopAudio.isPlaying)
            {
                washLoopAudio.volume = 0f;
                washLoopAudio.Stop();
            }
        }

        private void UpdateDiegeticHint(float normalizedTilt, float washEffectiveness)
        {
            if (diegeticSwirlRing == null) return;

            bool show = m_State == PanState.HasSand;
            if (diegeticSwirlRing.gameObject.activeSelf != show)
                diegeticSwirlRing.gameObject.SetActive(show);

            if (!show) return;

            float rotSpeed = washEffectiveness > 0.05f ? Mathf.Lerp(120f, 300f, washEffectiveness) : 75f;
            diegeticSwirlRing.Rotate(Vector3.up, rotSpeed * Time.deltaTime, Space.Self);

            if (diegeticRingRenderer != null)
            {
                Color targetCol;
                if (normalizedTilt > 0.72f)
                {
                    targetCol = new Color(0.95f, 0.28f, 0.15f, 0.75f);
                }
                else if (!m_IsInWater)
                {
                    targetCol = new Color(0.35f, 0.78f, 0.95f, 0.42f);
                }
                else if (washEffectiveness > 0.05f)
                {
                    targetCol = new Color(1.0f, 0.85f, 0.25f, 0.65f);
                }
                else
                {
                    targetCol = new Color(0.95f, 0.90f, 0.60f, 0.45f);
                }

                diegeticRingRenderer.GetPropertyBlock(m_RingPropBlock);
                m_RingPropBlock.SetColor(s_BaseColorId, targetCol);
                m_RingPropBlock.SetColor(s_ColorId, targetCol);
                diegeticRingRenderer.SetPropertyBlock(m_RingPropBlock);
            }
        }
    }
}
