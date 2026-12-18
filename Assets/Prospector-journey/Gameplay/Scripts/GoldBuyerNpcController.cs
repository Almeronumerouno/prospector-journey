using UnityEngine;
using UnityEngine.AI;

namespace ProspectorJourney.Gameplay
{
    public enum GoldBuyerSceneMode
    {
        VillageOutdoor,
        ShopBehindGrille
    }

    /// <summary>
    /// Controls the Gold Buyer NPC across both scenes:
    /// - VillageOutdoor: roams village waypoints, talks when player is near, walks back to his house door, enters shop.
    /// - ShopBehindGrille: automatically active once returned home, strictly confined to roaming behind the brass teller grille.
    /// </summary>
    [DisallowMultipleComponent]
    public class GoldBuyerNpcController : MonoBehaviour
    {
        [Header("Scene Role")]
        [SerializeField] private GoldBuyerSceneMode sceneMode = GoldBuyerSceneMode.VillageOutdoor;

        [Header("Navigation & Waypoints")]
        [SerializeField] private Transform[] roamWaypoints;
        [Tooltip("Titik depan pintu rumah Gold Buyer di Village (hanya dipakai di mode VillageOutdoor).")]
        [SerializeField] private Transform homeDoorPoint;
        [SerializeField] private float walkSpeed = 1.35f;
        [SerializeField] private float turnSpeed = 6.5f;
        [SerializeField] private float arrivalDistance = 0.45f;

        [Header("Roam & Idle Timings")]
        [SerializeField] private float minIdleSeconds = 2.5f;
        [SerializeField] private float maxIdleSeconds = 5.0f;
        [SerializeField] private float villageRoamCycleSeconds = 28f;
        [SerializeField] private float shopStaySeconds = 45f;
        [SerializeField] private int villageStopsBeforeReturnHome = 3;

        [Header("Player Interaction (Talking)")]
        [SerializeField] private float talkTriggerDistance = 2.8f;
        [SerializeField] private float talkExitDistance = 3.5f;
        [SerializeField] private bool allowTalkingWhileReturningHome = false;

        [Header("Behind-Grille Hard Bounds (ShopBehindGrille Mode)")]
        [SerializeField] private Vector2 behindGrilleMinXZ = new Vector2(-2.65f, 2.02f);
        [SerializeField] private Vector2 behindGrilleMaxXZ = new Vector2(2.65f, 2.56f);
        [Tooltip("Arah hadap default saat idle di balik jeruji (menghadap ke jendela pelanggan -Z).")]
        [SerializeField] private Vector3 shopIdleFacingDir = new Vector3(0f, 0f, -1f);

        [Header("Audio (Optional)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip doorEnterClip;

        [Header("Voice Audio (3D Mouth Source)")]
        [SerializeField] private AudioSource voiceAudioSource;
        [SerializeField] private AudioClip[] villageVoiceClips;
        [SerializeField] private float villageVoiceCooldown = 9f;

        private Animator m_Animator;
        private NavMeshAgent m_Agent;
        private Collider m_Collider;
        private GameObject m_VisualRoot;
        private Camera m_MainCam;

        private static readonly int HashIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int HashIsTalking = Animator.StringToHash("IsTalking");

        private int m_CurrentWaypointIdx = -1;
        private int m_CompletedVillageStops = 0;
        private float m_IdleWaitTimer = 0f;
        private bool m_IsWaitingAtPoint = false;
        private bool m_IsTalkingToPlayer = false;
        private bool m_IsPresentInScene = true;
        private Vector3 m_CurrentTargetPos;
        private bool m_HasActiveTarget = false;
        private float m_DoorEnterPauseTimer = -1f;
        private float m_NextVillageVoiceTime = 0f;
        private int m_LastVillageVoiceIdx = -1;

        // Active Counter Service state (when player clicks "Talk / Sell Gold" at counter)
        private bool m_IsSummonedToWindow = false;
        private bool m_ArrivedAtCounterWindow = false;
        private Vector3 m_SummonedWindowPoint;
        private Transform m_SummonedCustomer;
        private float m_TalkGestureUntilTime = -1f;

        public GoldBuyerSceneMode SceneMode => sceneMode;
        public bool IsPresentInScene => m_IsPresentInScene;
        public bool IsTalkingToPlayer => m_IsTalkingToPlayer || (m_IsSummonedToWindow && m_ArrivedAtCounterWindow);
        public bool IsServingAtWindow => m_IsSummonedToWindow && m_ArrivedAtCounterWindow;
        public bool IsSummonedToWindow => m_IsSummonedToWindow;
        public bool IsWalking => m_Animator != null && m_Animator.GetBool(HashIsWalking);
        public AudioSource VoiceAudioSource => voiceAudioSource;
        public bool IsVoicePlaying => voiceAudioSource != null && voiceAudioSource.isPlaying;
        public AudioClip CurrentVoiceClip => voiceAudioSource != null ? voiceAudioSource.clip : null;

        private void Awake()
        {
            m_Animator = GetComponentInChildren<Animator>(true);
            m_Agent = GetComponent<NavMeshAgent>();
            m_Collider = GetComponent<Collider>();

            Transform modelTr = transform.Find("Model");
            m_VisualRoot = modelTr != null ? modelTr.gameObject : null;

            if (m_Animator != null)
            {
                m_Animator.applyRootMotion = false;
            }

            if (m_Agent != null)
            {
                m_Agent.speed = walkSpeed;
                m_Agent.stoppingDistance = Mathf.Min(arrivalDistance * 0.5f, 0.25f);
                m_Agent.updateRotation = true;
            }

            EnsureVoiceAudioSource();
        }

        private void EnsureVoiceAudioSource()
        {
            if (voiceAudioSource == null)
            {
                Transform existing = transform.Find("VoiceOrigin");
                if (existing != null)
                {
                    voiceAudioSource = existing.GetComponent<AudioSource>();
                    if (voiceAudioSource == null) voiceAudioSource = existing.gameObject.AddComponent<AudioSource>();
                }
                else
                {
                    var voiceGo = new GameObject("VoiceOrigin");
                    voiceGo.transform.SetParent(transform, false);
                    voiceGo.transform.localPosition = new Vector3(0f, 1.60f, 0.12f);
                    voiceAudioSource = voiceGo.AddComponent<AudioSource>();
                }
            }

            voiceAudioSource.playOnAwake = false;
            voiceAudioSource.loop = false;
            voiceAudioSource.spatialBlend = 1.0f;
            voiceAudioSource.rolloffMode = AudioRolloffMode.Linear;
            voiceAudioSource.minDistance = 1.5f;
            voiceAudioSource.maxDistance = 13.0f;
            voiceAudioSource.dopplerLevel = 0f;
        }

        private void Start()
        {
            m_MainCam = Camera.main;

            GoldBuyerNpcSchedule.VillageRoamDuration = villageRoamCycleSeconds;
            GoldBuyerNpcSchedule.ShopStayDuration = shopStaySeconds;

            if (sceneMode == GoldBuyerSceneMode.VillageOutdoor)
            {
                GoldBuyerNpcSchedule.NotifyEnteredVillage();
                ApplyPresenceForCurrentState(initialSpawn: true);
            }
            else
            {
                GoldBuyerNpcSchedule.NotifyEnteredShopScene();
                ApplyPresenceForCurrentState(initialSpawn: true);
            }
        }

        private void Update()
        {
            if (ProspectorJourney.UI.PauseMenuController.IsGamePaused) return;
            if (m_MainCam == null) m_MainCam = Camera.main;

            bool isShop = (sceneMode == GoldBuyerSceneMode.ShopBehindGrille);
            GoldBuyerState prevState = GoldBuyerNpcSchedule.CurrentState;
            GoldBuyerNpcSchedule.Tick(Time.deltaTime, isShop);

            // Detect state change (e.g., finished shop stay in Village, or finished walking home in background while player is in Shop)
            if (GoldBuyerNpcSchedule.CurrentState != prevState)
            {
                OnScheduleStateChanged(prevState, GoldBuyerNpcSchedule.CurrentState);
            }

            if (!m_IsPresentInScene) return;

            if (sceneMode == GoldBuyerSceneMode.ShopBehindGrille)
            {
                UpdateShopBehindGrille();
            }
            else
            {
                UpdateVillageOutdoor();
            }
        }

        private void OnScheduleStateChanged(GoldBuyerState from, GoldBuyerState to)
        {
            if (sceneMode == GoldBuyerSceneMode.VillageOutdoor)
            {
                if (to == GoldBuyerState.ReturningHome && m_IsPresentInScene)
                {
                    StartWalkingToHomeDoor();
                }
                else if (to == GoldBuyerState.RoamingVillage && !m_IsPresentInScene)
                {
                    // Re-emerge from his house door into Village!
                    if (homeDoorPoint != null)
                    {
                        TeleportSafely(homeDoorPoint.position, homeDoorPoint.rotation);
                    }
                    m_CompletedVillageStops = 0;
                    m_DoorEnterPauseTimer = -1f;
                    SetPresenceVisible(true);
                    PlayDoorSfx();
                    PickNextRoamWaypoint();
                }
                else if (to == GoldBuyerState.InsideShop && m_IsPresentInScene)
                {
                    SetPresenceVisible(false);
                }
            }
            else // ShopBehindGrille
            {
                if (to == GoldBuyerState.InsideShop && !m_IsPresentInScene)
                {
                    Vector3 spawnPos = ClampToBehindGrille(GetDefaultShopSpawnPosition());
                    TeleportSafely(spawnPos, Quaternion.LookRotation(shopIdleFacingDir.normalized, Vector3.up));
                    SetPresenceVisible(true);
                    PickNextRoamWaypoint();
                }
                else if (to != GoldBuyerState.InsideShop && m_IsPresentInScene)
                {
                    SetPresenceVisible(false);
                }
            }
        }

        private void ApplyPresenceForCurrentState(bool initialSpawn)
        {
            GoldBuyerState state = GoldBuyerNpcSchedule.CurrentState;

            if (sceneMode == GoldBuyerSceneMode.VillageOutdoor)
            {
                bool shouldShow = (state == GoldBuyerState.RoamingVillage || state == GoldBuyerState.ReturningHome);
                SetPresenceVisible(shouldShow);
                if (!shouldShow) return;

                if (initialSpawn && roamWaypoints != null && roamWaypoints.Length > 0 && state == GoldBuyerState.RoamingVillage)
                {
                    TeleportSafely(roamWaypoints[0].position, transform.rotation);
                    m_CurrentWaypointIdx = 0;
                }

                if (state == GoldBuyerState.ReturningHome)
                {
                    StartWalkingToHomeDoor();
                }
                else
                {
                    PickNextRoamWaypoint();
                }
            }
            else // ShopBehindGrille
            {
                bool shouldShow = (state == GoldBuyerState.InsideShop);
                SetPresenceVisible(shouldShow);
                if (!shouldShow) return;

                Vector3 startPos = ClampToBehindGrille(GetDefaultShopSpawnPosition());
                TeleportSafely(startPos, Quaternion.LookRotation(shopIdleFacingDir.normalized, Vector3.up));
                m_IsWaitingAtPoint = true;
                m_IdleWaitTimer = Random.Range(1.5f, 3.0f);
                SetAnimState(walking: false, talking: false);
            }
        }

        private void UpdateVillageOutdoor()
        {
            GoldBuyerState state = GoldBuyerNpcSchedule.CurrentState;

            // Handle brief pause at door before stepping inside house
            if (m_DoorEnterPauseTimer >= 0f)
            {
                m_DoorEnterPauseTimer -= Time.deltaTime;
                SetAnimState(walking: false, talking: false);
                if (homeDoorPoint != null)
                {
                    FaceDirection((homeDoorPoint.position - transform.position));
                }
                if (m_DoorEnterPauseTimer <= 0f)
                {
                    m_DoorEnterPauseTimer = -1f;
                    PlayDoorSfx();
                    SetPresenceVisible(false);
                    GoldBuyerNpcSchedule.MarkEnteredShop();
                }
                return;
            }

            // Check player proximity for Talking (only while roaming unless explicitly allowed during return)
            bool canTalk = (state == GoldBuyerState.RoamingVillage) || allowTalkingWhileReturningHome;
            if (canTalk && UpdatePlayerTalkInteraction())
            {
                return;
            }

            if (state == GoldBuyerState.ReturningHome)
            {
                if (!m_HasActiveTarget)
                {
                    StartWalkingToHomeDoor();
                }

                bool reachedDoor = MoveTowardTarget(m_CurrentTargetPos, arrivalDistance + 0.15f);
                if (reachedDoor)
                {
                    StopMovement();
                    m_HasActiveTarget = false;
                    m_DoorEnterPauseTimer = 0.45f;
                }
                return;
            }

            // RoamingVillage state
            if (m_IsWaitingAtPoint)
            {
                StopMovement();
                SetAnimState(walking: false, talking: false);
                m_IdleWaitTimer -= Time.deltaTime;
                if (m_IdleWaitTimer <= 0f)
                {
                    m_IsWaitingAtPoint = false;
                    if (m_CompletedVillageStops >= villageStopsBeforeReturnHome)
                    {
                        GoldBuyerNpcSchedule.BeginReturningHome();
                        StartWalkingToHomeDoor();
                    }
                    else
                    {
                        PickNextRoamWaypoint();
                    }
                }
                return;
            }

            if (!m_HasActiveTarget)
            {
                PickNextRoamWaypoint();
            }

            if (MoveTowardTarget(m_CurrentTargetPos, arrivalDistance))
            {
                StopMovement();
                m_HasActiveTarget = false;
                m_CompletedVillageStops++;
                m_IsWaitingAtPoint = true;
                m_IdleWaitTimer = Random.Range(minIdleSeconds, maxIdleSeconds);
                SetAnimState(walking: false, talking: false);
            }
        }

        private void UpdateShopBehindGrille()
        {
            // Enforce strict behind-the-grille bounds every frame
            EnforceBehindGrilleBounds();

            // Priority 1: Actively summoned to the teller window for a customer sale!
            if (m_IsSummonedToWindow)
            {
                if (!m_ArrivedAtCounterWindow)
                {
                    bool arrived = MoveTowardTarget(m_SummonedWindowPoint, 0.26f);
                    if (arrived)
                    {
                        StopMovement();
                        m_ArrivedAtCounterWindow = true;
                        m_HasActiveTarget = false;
                        m_TalkGestureUntilTime = Time.time + 1.5f;
                    }
                    else
                    {
                        return;
                    }
                }

                // Arrived right behind the open teller window -> face customer & talk only while speaking/greeting!
                StopMovement();
                Vector3 faceDir = shopIdleFacingDir;
                Transform lookTarget = m_SummonedCustomer != null ? m_SummonedCustomer : (m_MainCam != null ? m_MainCam.transform : null);
                if (lookTarget != null)
                {
                    Vector3 toCust = lookTarget.position - transform.position;
                    toCust.y = 0f;
                    if (toCust.sqrMagnitude > 0.01f) faceDir = toCust.normalized;
                }
                FaceDirection(faceDir);
                SetAnimState(walking: false, talking: ShouldPlayTalkingAnim());
                return;
            }

            // Priority 2: Casual proximity talking if player stands very close to window
            if (UpdatePlayerTalkInteraction())
            {
                return;
            }

            if (m_IsWaitingAtPoint)
            {
                StopMovement();
                SetAnimState(walking: false, talking: false);
                // Face out toward the customer lobby / teller window while idle behind the bars
                FaceDirection(shopIdleFacingDir);

                m_IdleWaitTimer -= Time.deltaTime;
                if (m_IdleWaitTimer <= 0f)
                {
                    m_IsWaitingAtPoint = false;
                    PickNextRoamWaypoint();
                }
                return;
            }

            if (!m_HasActiveTarget)
            {
                PickNextRoamWaypoint();
            }

            if (MoveTowardTarget(m_CurrentTargetPos, arrivalDistance))
            {
                StopMovement();
                m_HasActiveTarget = false;
                m_IsWaitingAtPoint = true;
                m_IdleWaitTimer = Random.Range(minIdleSeconds, maxIdleSeconds);
                SetAnimState(walking: false, talking: false);
            }
        }

        private bool UpdatePlayerTalkInteraction()
        {
            if (m_MainCam == null) return false;

            Vector3 toPlayer = m_MainCam.transform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            if (!m_IsTalkingToPlayer && dist <= talkTriggerDistance)
            {
                m_IsTalkingToPlayer = true;
                m_TalkGestureUntilTime = Time.time + 1.5f;
                if (sceneMode == GoldBuyerSceneMode.VillageOutdoor)
                {
                    PlayRandomVillageVoice();
                }
            }
            else if (m_IsTalkingToPlayer && dist > talkExitDistance)
            {
                m_IsTalkingToPlayer = false;
                m_TalkGestureUntilTime = -1f;
            }

            if (m_IsTalkingToPlayer)
            {
                StopMovement();
                FaceDirection(toPlayer);
                SetAnimState(walking: false, talking: ShouldPlayTalkingAnim());
                return true;
            }

            return false;
        }

        private void StartWalkingToHomeDoor()
        {
            if (homeDoorPoint == null)
            {
                Debug.LogWarning("[GoldBuyerNpcController] homeDoorPoint belum di-assign, langsung masuk ke shop.");
                SetPresenceVisible(false);
                GoldBuyerNpcSchedule.MarkEnteredShop();
                return;
            }

            m_IsWaitingAtPoint = false;
            m_IsTalkingToPlayer = false;
            m_CurrentTargetPos = homeDoorPoint.position;
            m_HasActiveTarget = true;
            SetAgentDestination(m_CurrentTargetPos);
        }

        private void PickNextRoamWaypoint()
        {
            if (roamWaypoints != null && roamWaypoints.Length > 0)
            {
                int nextIdx = 0;
                if (roamWaypoints.Length > 1)
                {
                    // Pick a different waypoint than the current one
                    for (int tries = 0; tries < 6; tries++)
                    {
                        nextIdx = Random.Range(0, roamWaypoints.Length);
                        if (nextIdx != m_CurrentWaypointIdx) break;
                    }
                }

                m_CurrentWaypointIdx = nextIdx;
                Vector3 wp = roamWaypoints[nextIdx].position;
                if (sceneMode == GoldBuyerSceneMode.ShopBehindGrille)
                {
                    wp = ClampToBehindGrille(wp);
                }

                m_CurrentTargetPos = wp;
                m_HasActiveTarget = true;
                SetAgentDestination(m_CurrentTargetPos);
            }
            else if (sceneMode == GoldBuyerSceneMode.ShopBehindGrille)
            {
                // Fallback random point strictly inside the behind-grille corridor
                float rx = Random.Range(behindGrilleMinXZ.x, behindGrilleMaxXZ.x);
                float rz = Random.Range(behindGrilleMinXZ.y, behindGrilleMaxXZ.y);
                m_CurrentTargetPos = new Vector3(rx, transform.position.y, rz);
                m_HasActiveTarget = true;
                SetAgentDestination(m_CurrentTargetPos);
            }
        }

        private bool MoveTowardTarget(Vector3 targetPos, float stopDist)
        {
            if (sceneMode == GoldBuyerSceneMode.ShopBehindGrille)
            {
                targetPos = ClampToBehindGrille(targetPos);
            }

            Vector3 flatDelta = targetPos - transform.position;
            flatDelta.y = 0f;
            if (flatDelta.magnitude <= stopDist)
            {
                return true;
            }

            if (IsAgentReady())
            {
                if (m_Agent.isStopped) m_Agent.isStopped = false;
                if (!m_Agent.hasPath || Vector3.Distance(m_Agent.destination, targetPos) > 0.35f)
                {
                    SetAgentDestination(targetPos);
                }

                // Check NavMesh arrival or unreachable partial path end
                if (!m_Agent.pathPending && m_Agent.remainingDistance <= Mathf.Max(stopDist, m_Agent.stoppingDistance + 0.08f))
                {
                    return true;
                }

                SetAnimState(walking: m_Agent.velocity.sqrMagnitude > 0.02f || !m_Agent.pathPending, talking: false);
                return false;
            }

            // Ground-raycast direct steering fallback if NavMesh isn't underneath
            Vector3 moveDir = flatDelta.normalized;
            FaceDirection(moveDir);
            Vector3 nextPos = transform.position + moveDir * (walkSpeed * Time.deltaTime);

            if (sceneMode == GoldBuyerSceneMode.ShopBehindGrille)
            {
                nextPos = ClampToBehindGrille(nextPos);
            }

            if (Physics.Raycast(nextPos + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                nextPos.y = hit.point.y;
            }

            transform.position = nextPos;
            SetAnimState(walking: true, talking: false);
            return false;
        }

        private void SetAgentDestination(Vector3 targetPos)
        {
            if (!IsAgentReady()) return;

            if (NavMesh.SamplePosition(targetPos, out NavMeshHit navHit, 2.0f, NavMesh.AllAreas))
            {
                Vector3 dest = navHit.position;
                if (sceneMode == GoldBuyerSceneMode.ShopBehindGrille)
                {
                    dest = ClampToBehindGrille(dest);
                }
                m_Agent.isStopped = false;
                m_Agent.SetDestination(dest);
            }
            else
            {
                m_Agent.isStopped = false;
                m_Agent.SetDestination(targetPos);
            }
        }

        private void StopMovement()
        {
            if (IsAgentReady())
            {
                m_Agent.isStopped = true;
                m_Agent.velocity = Vector3.zero;
            }
        }

        private bool IsAgentReady()
        {
            return m_Agent != null && m_Agent.enabled && m_Agent.isOnNavMesh;
        }

        private void TeleportSafely(Vector3 worldPos, Quaternion rot)
        {
            if (sceneMode == GoldBuyerSceneMode.ShopBehindGrille)
            {
                worldPos = ClampToBehindGrille(worldPos);
            }

            if (m_Agent != null && m_Agent.enabled)
            {
                if (NavMesh.SamplePosition(worldPos, out NavMeshHit hit, 2.0f, NavMesh.AllAreas))
                {
                    Vector3 p = hit.position;
                    if (sceneMode == GoldBuyerSceneMode.ShopBehindGrille) p = ClampToBehindGrille(p);
                    m_Agent.Warp(p);
                    transform.rotation = rot;
                    return;
                }
            }

            transform.position = worldPos;
            transform.rotation = rot;
        }

        private void EnforceBehindGrilleBounds()
        {
            Vector3 pos = transform.position;
            Vector3 clamped = ClampToBehindGrille(pos);
            if ((pos - clamped).sqrMagnitude > 0.0001f)
            {
                if (IsAgentReady())
                    m_Agent.Warp(clamped);
                else
                    transform.position = clamped;
            }
        }

        private Vector3 ClampToBehindGrille(Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, behindGrilleMinXZ.x, behindGrilleMaxXZ.x);
            pos.z = Mathf.Clamp(pos.z, behindGrilleMinXZ.y, behindGrilleMaxXZ.y);
            return pos;
        }

        private Vector3 GetDefaultShopSpawnPosition()
        {
            if (roamWaypoints != null && roamWaypoints.Length > 0 && roamWaypoints[0] != null)
                return roamWaypoints[0].position;
            return new Vector3(0f, 0f, 2.22f);
        }

        private void FaceDirection(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
        }

        private bool ShouldPlayTalkingAnim()
        {
            return IsVoicePlaying || Time.time < m_TalkGestureUntilTime;
        }

        private void SetAnimState(bool walking, bool talking)
        {
            if (m_Animator == null) return;
            m_Animator.SetBool(HashIsWalking, walking);
            m_Animator.SetBool(HashIsTalking, talking);
        }

        private void SetPresenceVisible(bool visible)
        {
            m_IsPresentInScene = visible;
            if (m_VisualRoot != null) m_VisualRoot.SetActive(visible);
            if (m_Collider != null) m_Collider.enabled = visible;
            if (m_Agent != null) m_Agent.enabled = visible;
            if (!visible)
            {
                StopVoice(hideSubtitle: true);
                m_IsTalkingToPlayer = false;
                m_HasActiveTarget = false;
                m_IsSummonedToWindow = false;
                m_ArrivedAtCounterWindow = false;
                m_TalkGestureUntilTime = -1f;
            }
        }

        /// <summary>
        /// Summons the shopkeeper behind the brass grille directly to the center teller window to greet and serve the player.
        /// </summary>
        public void SummonToCounterWindow(Transform customerHead, Vector3 windowPoint)
        {
            if (sceneMode != GoldBuyerSceneMode.ShopBehindGrille || !m_IsPresentInScene) return;

            m_IsSummonedToWindow = true;
            m_SummonedCustomer = customerHead;
            m_SummonedWindowPoint = ClampToBehindGrille(windowPoint);
            m_IsWaitingAtPoint = false;
            m_HasActiveTarget = true;

            Vector3 flatDelta = m_SummonedWindowPoint - transform.position;
            flatDelta.y = 0f;
            if (flatDelta.magnitude <= 0.30f)
            {
                m_ArrivedAtCounterWindow = true;
                m_TalkGestureUntilTime = Time.time + 1.5f;
                StopMovement();
                SetAnimState(walking: false, talking: ShouldPlayTalkingAnim());
            }
            else
            {
                m_ArrivedAtCounterWindow = false;
                m_CurrentTargetPos = m_SummonedWindowPoint;
                SetAgentDestination(m_CurrentTargetPos);
            }
        }

        /// <summary>
        /// Releases the shopkeeper from the teller window so he resumes patrolling behind the counter.
        /// </summary>
        public void ReleaseFromCounterWindow()
        {
            if (!m_IsSummonedToWindow) return;
            m_IsSummonedToWindow = false;
            m_ArrivedAtCounterWindow = false;
            m_SummonedCustomer = null;
            m_IsTalkingToPlayer = false;
            m_HasActiveTarget = false;
            m_IsWaitingAtPoint = true;
            m_IdleWaitTimer = Random.Range(1.5f, 3.0f);
            m_TalkGestureUntilTime = -1f;
            SetAnimState(walking: false, talking: false);
        }

        private void PlayDoorSfx()
        {
            if (audioSource != null && doorEnterClip != null)
            {
                audioSource.PlayOneShot(doorEnterClip);
            }
        }

        /// <summary>
        /// Plays a single 3D-spatialized voice line from the NPC's mouth, stopping any previous line so dialogue never overlaps,
        /// and optionally displays a film-style bottom-center subtitle synced to clip duration.
        /// </summary>
        public bool PlayVoiceClip(AudioClip clip, string subtitleText = null, float volume = 1f)
        {
            if (clip == null || !m_IsPresentInScene) return false;
            if (voiceAudioSource == null) EnsureVoiceAudioSource();
            if (voiceAudioSource == null) return false;

            voiceAudioSource.Stop();
            voiceAudioSource.clip = clip;
            voiceAudioSource.volume = Mathf.Clamp01(volume);
            voiceAudioSource.pitch = 1f;
            voiceAudioSource.Play();

            if (!string.IsNullOrWhiteSpace(subtitleText))
            {
                CinematicSubtitleHUD.Show("Gold Buyer", subtitleText, clip.length + 0.45f);
            }
            return true;
        }

        public void StopVoice(bool hideSubtitle = false)
        {
            m_TalkGestureUntilTime = -1f;
            if (voiceAudioSource != null && voiceAudioSource.isPlaying)
            {
                voiceAudioSource.Stop();
            }
            if (hideSubtitle)
            {
                CinematicSubtitleHUD.Hide();
            }
        }

        /// <summary>
        /// Plays a non-repeating random village small-talk voice clip if cooldown has elapsed.
        /// </summary>
        public bool PlayRandomVillageVoice(bool ignoreCooldown = false)
        {
            if (villageVoiceClips == null || villageVoiceClips.Length == 0 || !m_IsPresentInScene) return false;
            if (!ignoreCooldown && (Time.time < m_NextVillageVoiceTime || IsVoicePlaying)) return false;

            int idx = 0;
            if (villageVoiceClips.Length > 1)
            {
                for (int tries = 0; tries < 6; tries++)
                {
                    idx = Random.Range(0, villageVoiceClips.Length);
                    if (idx != m_LastVillageVoiceIdx && villageVoiceClips[idx] != null) break;
                }
            }

            AudioClip chosen = villageVoiceClips[idx];
            if (chosen == null) return false;

            m_LastVillageVoiceIdx = idx;
            string subtitle = ResolveVillageSubtitle(chosen.name, idx);
            bool played = PlayVoiceClip(chosen, subtitle);
            if (played)
            {
                m_NextVillageVoiceTime = Time.time + Mathf.Max(villageVoiceCooldown, chosen.length + 2.5f);
            }
            return played;
        }

        private static string ResolveVillageSubtitle(string clipName, int fallbackIdx)
        {
            string lower = (clipName ?? string.Empty).ToLowerInvariant();
            if (lower.Contains("village_02"))
                return "Lovely day in the village, isn't it?";
            if (lower.Contains("village_03"))
                return "If your bag's getting heavy with gold, you know where to find me.";
            if (lower.Contains("village_04"))
                return "Bring your finds to my shop anytime.";
            if (lower.Contains("village_01"))
                return "Hey there, prospector. Had any luck by the river?";

            switch (fallbackIdx)
            {
                case 1: return "Lovely day in the village, isn't it?";
                case 2: return "If your bag's getting heavy with gold, you know where to find me.";
                case 3: return "Bring your finds to my shop anytime.";
                default: return "Hey there, prospector. Had any luck by the river?";
            }
        }

        /// <summary>
        /// Public helper for debugging/testing or quest triggers: sends the Village NPC straight home now.
        /// </summary>
        public void SendHomeNow()
        {
            if (sceneMode != GoldBuyerSceneMode.VillageOutdoor || !m_IsPresentInScene) return;
            GoldBuyerNpcSchedule.BeginReturningHome();
            StartWalkingToHomeDoor();
        }
    }
}
