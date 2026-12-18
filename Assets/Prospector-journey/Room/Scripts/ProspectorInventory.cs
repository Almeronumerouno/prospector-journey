using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ProspectorJourney.Room
{
    [System.Serializable]
    public class InventorySlotData
    {
        public bool isOccupied;
        public string itemName;
        public string itemDisplayName;
        public GameObject itemGameObject;
        public XRGrabInteractable grabInteractable;
    }

    public class ProspectorInventory : MonoBehaviour
    {
        public static ProspectorInventory Instance { get; private set; }

        [Header("Inventory Setup")]
        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private int maxSlots = 4;
        [SerializeField] private Transform storedItemsContainer;

        [Header("VR Lazy Follow Settings (Floating Logic like MainMenu)")]
        [Tooltip("Enable smooth VR follow that stays at eye height and respects horizontal gaze.")]
        [SerializeField] private bool enableLazyFollow = true;
        [Tooltip("Reference to the VR camera. Defaults to Camera.main.")]
        [SerializeField] private Transform targetCamera;
        [Tooltip("Distance from the camera in meters.")]
        [SerializeField] private float followDistance = 0.85f;
        [Tooltip("Height offset relative to camera eye level.")]
        [SerializeField] private float heightOffset = -0.12f;
        [Tooltip("Horizontal angle deadzone in degrees before menu catches up.")]
        [SerializeField] private float deadzoneAngle = 18f;
        [Tooltip("Angle at which catch-up concludes.")]
        [SerializeField] private float catchUpThreshold = 2.0f;
        [Tooltip("Horizontal smoothing speed.")]
        [SerializeField] private float followSpeed = 4.0f;
        [Tooltip("Vertical height smoothing speed.")]
        [SerializeField] private float heightSpeed = 3.5f;

        [Header("Pitch Tilt Settings")]
        [Tooltip("Allow gentle pitch tilt towards camera without flying into ceiling/floor.")]
        [SerializeField] private bool enableSubtlePitch = true;
        [Tooltip("Max pitch angle in degrees (strictly clamped so menu never flips flat).")]
        [SerializeField] private float maxPitchAngle = 12f;

        public bool IsMenuMoving { get; private set; }

        private Vector3 currentHorizontalFacing = Vector3.forward;
        private bool isCatchingUp = false;
        private Vector3 lastPosition;

        [Header("XR Interactors")]
        [SerializeField] private XRInteractionManager interactionManager;
        [SerializeField] private NearFarInteractor rightNearFar;
        [SerializeField] private NearFarInteractor leftNearFar;

        [Header("UI References")]
        [SerializeField] private Button[] slotButtons;
        [SerializeField] private TextMeshProUGUI[] slotNameTexts;
        [SerializeField] private TextMeshProUGUI[] slotActionTexts;
        [SerializeField] private Image[] slotBackgrounds;
        [SerializeField] private Button storeHeldButton;
        [SerializeField] private TextMeshProUGUI storeHeldButtonText;
        [SerializeField] private Button closeButton;
        [SerializeField] private TextMeshProUGUI statusText;

        [Header("Toast Notification (Direct Store Feedback)")]
        [SerializeField] private GameObject toastPanel;
        [SerializeField] private TextMeshProUGUI toastText;

        [Header("Thematic Colors")]
        [SerializeField] private Color emptySlotBg = new Color(0.12f, 0.08f, 0.05f, 0.95f);     // Dark aged parchment/leather
        [SerializeField] private Color occupiedSlotBg = new Color(0.24f, 0.15f, 0.09f, 0.95f);  // Warm rustic leather
        [SerializeField] private Color goldAccentColor = new Color(0.85f, 0.65f, 0.25f, 1.0f);  // Burnished gold
        [SerializeField] private Color emptyTextColor = new Color(0.55f, 0.50f, 0.45f, 0.7f);   // Muted stone gray

        [Header("Audio SFX")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip closeClip;
        [SerializeField] private AudioClip storeClip;
        [SerializeField] private AudioClip retrieveClip;
        [SerializeField] private AudioClip errorClip;
        [SerializeField] private AudioClip hoverClip;
        [SerializeField] private AudioClip clickClip;

        private InventorySlotData[] m_Slots;
        private Camera m_MainCamera;
        private bool m_IsOpen = false;
        private struct MaterialVisualCache
        {
            public Mesh mesh;
            public Material material;
            public float scale;
        }

        private const string GOLD_STACK_ITEM_NAME = "Gold_Nugget_Stack";
        private int m_GoldCountS;
        private int m_GoldCountM;
        private int m_GoldCountL;
        private int m_GoldCountXL;
        private int m_SilverCount;
        private int m_NickelCount;
        private int m_CopperCount;
        private readonly Dictionary<string, MaterialVisualCache> m_MaterialVisuals = new Dictionary<string, MaterialVisualCache>(StringComparer.OrdinalIgnoreCase);

        // Session-level mined metal & currency state shared across gameplay scenes (e.g., Village <-> Cabin Room <-> GoldBuyerRoom); skipped in Tutorial scenes.
        private static int s_SessionGoldS;
        private static int s_SessionGoldM;
        private static int s_SessionGoldL;
        private static int s_SessionGoldXL;
        private static int s_SessionSilver;
        private static int s_SessionNickel;
        private static int s_SessionCopper;
        private static int s_SessionMoney;
        private static Mesh s_SessionNuggetMesh;
        private static Material s_SessionNuggetMaterial;
        private static float s_SessionNuggetScale = 0.45f;
        private static readonly Dictionary<string, MaterialVisualCache> s_SessionMaterialVisuals = new Dictionary<string, MaterialVisualCache>(StringComparer.OrdinalIgnoreCase);

        public event Action<int> OnMoneyChanged;
        public event Action OnInventoryUpdated;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSessionGold()
        {
            s_SessionGoldS = 0;
            s_SessionGoldM = 0;
            s_SessionGoldL = 0;
            s_SessionGoldXL = 0;
            s_SessionSilver = 0;
            s_SessionNickel = 0;
            s_SessionCopper = 0;
            s_SessionMoney = 0;
            s_SessionNuggetMesh = null;
            s_SessionNuggetMaterial = null;
            s_SessionNuggetScale = 0.45f;
            s_SessionMaterialVisuals.Clear();
        }

        private static bool ShouldPersistGoldInCurrentScene()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (string.IsNullOrEmpty(sceneName)) return true;
            if (sceneName.IndexOf("Tutorial", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (sceneName.Equals("Room scene", StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        public int GoldCountS => m_GoldCountS;
        public int GoldCountM => m_GoldCountM;
        public int GoldCountL => m_GoldCountL;
        public int GoldCountXL => m_GoldCountXL;
        public int SilverCount => m_SilverCount;
        public int NickelCount => m_NickelCount;
        public int CopperCount => m_CopperCount;
        public int Money => s_SessionMoney;
        public static int SessionMoney => s_SessionMoney;
        public int TotalGoldCollected => m_GoldCountS + m_GoldCountM + m_GoldCountL + m_GoldCountXL;
        public int TotalMaterialsCollected => TotalGoldCollected + m_SilverCount + m_NickelCount + m_CopperCount;

        public int GetTierCount(string tierKey)
        {
            if (string.IsNullOrEmpty(tierKey)) return 0;
            switch (tierKey.Trim().ToUpperInvariant())
            {
                case "GOLD_XL": return m_GoldCountXL;
                case "GOLD_L":  return m_GoldCountL;
                case "GOLD_M":  return m_GoldCountM;
                case "GOLD_S":  return m_GoldCountS;
                case "SILVER":  return m_SilverCount;
                case "NICKEL":  return m_NickelCount;
                case "COPPER":  return m_CopperCount;
                default:        return 0;
            }
        }

        public void AddMoney(int amount)
        {
            if (amount <= 0) return;
            s_SessionMoney += amount;
            OnMoneyChanged?.Invoke(s_SessionMoney);
            SetStatus($"Saldo: ${s_SessionMoney:N0} | Total Logam: {TotalMaterialsCollected}");
        }

        /// <summary>
        /// Sells all owned units of a specific ore/gold tier (GOLD_XL, GOLD_L, GOLD_M, GOLD_S, SILVER, NICKEL, COPPER).
        /// Returns total payout added to player cash balance.
        /// </summary>
        public int SellMaterialTier(string tierKey, int unitPrice, out int soldCount)
        {
            soldCount = 0;
            if (string.IsNullOrEmpty(tierKey) || unitPrice <= 0) return 0;

            string key = tierKey.Trim().ToUpperInvariant();
            switch (key)
            {
                case "GOLD_XL": soldCount = m_GoldCountXL; m_GoldCountXL = 0; break;
                case "GOLD_L":  soldCount = m_GoldCountL;  m_GoldCountL  = 0; break;
                case "GOLD_M":  soldCount = m_GoldCountM;  m_GoldCountM  = 0; break;
                case "GOLD_S":  soldCount = m_GoldCountS;  m_GoldCountS  = 0; break;
                case "SILVER":  soldCount = m_SilverCount; m_SilverCount = 0; break;
                case "NICKEL":  soldCount = m_NickelCount; m_NickelCount = 0; break;
                case "COPPER":  soldCount = m_CopperCount; m_CopperCount = 0; break;
                default: return 0;
            }

            if (soldCount <= 0) return 0;

            int payout = soldCount * unitPrice;
            RefreshGoldStackSlotAfterSale();
            SyncSessionGold();
            AddMoney(payout);
            UpdateUI();
            OnInventoryUpdated?.Invoke();
            return payout;
        }

        private void RefreshGoldStackSlotAfterSale()
        {
            int slotIndex = FindGoldStackSlotIndex();
            if (slotIndex < 0) return;

            if (TotalMaterialsCollected > 0)
            {
                m_Slots[slotIndex].itemDisplayName = BuildMaterialSlotLabel();
            }
            else
            {
                if (m_Slots[slotIndex].itemGameObject != null)
                {
                    Destroy(m_Slots[slotIndex].itemGameObject);
                }
                m_Slots[slotIndex].isOccupied = false;
                m_Slots[slotIndex].itemGameObject = null;
                m_Slots[slotIndex].grabInteractable = null;
                m_Slots[slotIndex].itemName = "";
                m_Slots[slotIndex].itemDisplayName = "";
            }
        }

        public int GetMaterialCount(string materialKey)
        {
            if (string.IsNullOrEmpty(materialKey)) return 0;
            switch (materialKey.Trim().ToUpperInvariant())
            {
                case "GOLD": return TotalGoldCollected;
                case "SILVER": return m_SilverCount;
                case "NICKEL": return m_NickelCount;
                case "COPPER": return m_CopperCount;
                default: return 0;
            }
        }

        public bool IsOpen => m_IsOpen;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else if (Instance != this) { Destroy(gameObject); return; }

            if (interactionManager == null)
                interactionManager = FindFirstObjectByType<XRInteractionManager>();

            if (storedItemsContainer == null)
            {
                var existing = transform.Find("[Stored_Items_Container]") ?? transform.Find("Stored_Items_Container");
                if (existing != null)
                {
                    storedItemsContainer = existing;
                }
                else
                {
                    var containerGo = new GameObject("[Stored_Items_Container]");
                    containerGo.transform.SetParent(transform);
                    containerGo.SetActive(false);
                    storedItemsContainer = containerGo.transform;
                }
            }

            if (toastPanel == null)
            {
                var tp = transform.Find("ToastNotification") ?? transform.Find("ToastPanel");
                if (tp == null)
                {
                    var toastGo = GameObject.Find("ToastNotification");
                    if (toastGo != null) tp = toastGo.transform;
                }
                if (tp != null)
                {
                    toastPanel = tp.gameObject;
                    if (toastText == null)
                        toastText = toastPanel.GetComponentInChildren<TextMeshProUGUI>(true);
                }
            }

            m_MainCamera = Camera.main;
            InitializeSlots();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public Transform StoredItemsContainer => storedItemsContainer;
        public InventorySlotData[] Slots => m_Slots;

        private void Start()
        {
            if (targetCamera == null)
            {
                var cam = Camera.main;
                if (cam != null) targetCamera = cam.transform;
            }

            FindInteractors();
            SetupUIEvents();
            InitializePreStoredItems();
            RestoreSessionGoldIfNeeded();
            UpdateUI();

            // Start closed
            if (inventoryPanel != null)
            {
                inventoryPanel.SetActive(false);
            }
            m_IsOpen = false;
        }

        public void InitializePreStoredItems()
        {
            if (storedItemsContainer == null)
            {
                var existing = transform.Find("[Stored_Items_Container]") ?? transform.Find("Stored_Items_Container");
                if (existing != null)
                {
                    storedItemsContainer = existing;
                }
            }

            if (storedItemsContainer == null || m_Slots == null) return;

            int slotIdx = 0;
            int childCount = storedItemsContainer.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = storedItemsContainer.GetChild(i);
                if (child == null) continue;

                // Check if already registered in any slot
                bool alreadyRegistered = false;
                for (int s = 0; s < maxSlots; s++)
                {
                    if (m_Slots[s] != null && m_Slots[s].isOccupied && m_Slots[s].itemGameObject == child.gameObject)
                    {
                        alreadyRegistered = true;
                        break;
                    }
                }
                if (alreadyRegistered) continue;

                // Find next free slot
                while (slotIdx < maxSlots && m_Slots[slotIdx].isOccupied)
                {
                    slotIdx++;
                }
                if (slotIdx >= maxSlots) break;

                GameObject itemGo = child.gameObject;
                itemGo.SetActive(false);

                var grab = itemGo.GetComponent<XRGrabInteractable>() ?? itemGo.GetComponentInChildren<XRGrabInteractable>(true);
                var rb = itemGo.GetComponent<Rigidbody>() ?? itemGo.GetComponentInChildren<Rigidbody>(true);
                if (rb != null)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = true;
                }

                m_Slots[slotIdx].isOccupied = true;
                m_Slots[slotIdx].itemName = itemGo.name;
                m_Slots[slotIdx].itemDisplayName = FormatDisplayName(itemGo.name);
                m_Slots[slotIdx].itemGameObject = itemGo;
                m_Slots[slotIdx].grabInteractable = grab;

                slotIdx++;
            }

            UpdateUI();
        }

        private void InitializeSlots()
        {
            m_Slots = new InventorySlotData[maxSlots];
            for (int i = 0; i < maxSlots; i++)
            {
                m_Slots[i] = new InventorySlotData();
            }
        }

        public void FindInteractors()
        {
            if (rightNearFar == null)
            {
                var rc = GameObject.Find("Right Controller");
                if (rc != null) rightNearFar = rc.GetComponentInChildren<NearFarInteractor>(true);
            }
            if (leftNearFar == null)
            {
                var lc = GameObject.Find("Left Controller");
                if (lc != null) leftNearFar = lc.GetComponentInChildren<NearFarInteractor>(true);
            }
        }

        private void SetupUIEvents()
        {
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(CloseInventory);
            }

            if (storeHeldButton != null)
            {
                storeHeldButton.onClick.AddListener(() => StoreHeldItem());
            }

            if (slotButtons != null)
            {
                for (int i = 0; i < slotButtons.Length; i++)
                {
                    int index = i;
                    slotButtons[i].onClick.AddListener(() => OnSlotClicked(index));
                }
            }
        }

        private bool m_PrevLeftSecondary = false;
        private bool m_PrevRightSecondary = false;
        private bool m_PrevLeftPrimary = false;
        private bool m_PrevRightPrimary = false;
        private Coroutine m_ToastCoroutine;

        private DoorSceneTransition[] m_CachedDoors;
        private ProspectorJourney.Gameplay.GoldBuyerShopCounterUI m_CachedShopCounter;
        private int m_CachedContextSceneHandle = -1;

        private void RefreshSceneContextCacheIfNeeded()
        {
            int activeHandle = SceneManager.GetActiveScene().handle;
            if (m_CachedContextSceneHandle != activeHandle || m_CachedDoors == null)
            {
                m_CachedContextSceneHandle = activeHandle;
                m_CachedDoors = FindObjectsByType<DoorSceneTransition>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                m_CachedShopCounter = FindFirstObjectByType<ProspectorJourney.Gameplay.GoldBuyerShopCounterUI>(FindObjectsInactive.Exclude);
            }
        }

        private bool IsPlayerNearDoor()
        {
            RefreshSceneContextCacheIfNeeded();
            if (m_CachedDoors != null)
            {
                for (int i = 0; i < m_CachedDoors.Length; i++)
                {
                    if (m_CachedDoors[i] != null && m_CachedDoors[i].isActiveAndEnabled && m_CachedDoors[i].IsPlayerNearby)
                        return true;
                }
            }
            return false;
        }

        private bool IsShopCounterBlockingPrimary()
        {
            RefreshSceneContextCacheIfNeeded();
            return m_CachedShopCounter != null && m_CachedShopCounter.isActiveAndEnabled
                && (m_CachedShopCounter.IsPromptVisible || m_CachedShopCounter.IsTradeOpen);
        }

        private bool IsTradeLedgerOpen()
        {
            RefreshSceneContextCacheIfNeeded();
            return m_CachedShopCounter != null && m_CachedShopCounter.isActiveAndEnabled && m_CachedShopCounter.IsTradeOpen;
        }

        public void PlayErrorSound()
        {
            PlaySound(errorClip);
        }

        private void CheckVRInput()
        {
            bool blockPrimaryQuickStore = IsPlayerNearDoor() || IsShopCounterBlockingPrimary();
            bool tradeOpen = IsTradeLedgerOpen();

            // Left Controller (X = Primary, Y = Secondary)
            var leftDevice = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.LeftHand);
            if (leftDevice.isValid)
            {
                if (leftDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool leftPri))
                {
                    if (leftPri && !m_PrevLeftPrimary && !blockPrimaryQuickStore) QuickStoreHeldItem(leftNearFar);
                    m_PrevLeftPrimary = leftPri;
                }

                if (leftDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool leftSec))
                {
                    if (leftSec && !m_PrevLeftSecondary && !tradeOpen)
                    {
                        if (IsHandHolding(leftNearFar)) QuickStoreHeldItem(leftNearFar);
                        else ToggleInventory();
                    }
                    m_PrevLeftSecondary = leftSec;
                }
            }

            // Right Controller (A = Primary, B = Secondary)
            var rightDevice = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.RightHand);
            if (rightDevice.isValid)
            {
                if (rightDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool rightPri))
                {
                    if (rightPri && !m_PrevRightPrimary && !blockPrimaryQuickStore) QuickStoreHeldItem(rightNearFar);
                    m_PrevRightPrimary = rightPri;
                }

                if (rightDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool rightSec))
                {
                    if (rightSec && !m_PrevRightSecondary && !tradeOpen)
                    {
                        if (IsHandHolding(rightNearFar)) QuickStoreHeldItem(rightNearFar);
                        else ToggleInventory();
                    }
                    m_PrevRightSecondary = rightSec;
                }
            }
        }

        private void Update()
        {
            if (ProspectorJourney.UI.PauseMenuController.IsGamePaused)
            {
                return;
            }

            bool tradeOpen = IsTradeLedgerOpen();
            var kb = Keyboard.current;
            if (kb != null && !tradeOpen)
            {
                // One-button direct store without opening inventory!
                // 'C' or 'X' immediately sends the held tool straight into the bag
                if (kb.cKey.wasPressedThisFrame || kb.xKey.wasPressedThisFrame)
                {
                    QuickStoreHeldItem();
                }

                // 'B' (Bag) or 'Tab' toggles the satchel UI (avoid 'I' which conflicts with XR Simulator teleport/thumbstick)
                if (kb.bKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
                {
                    ToggleInventory();
                }
            }

            CheckVRInput();

            // Update store button label dynamically while open
            if (m_IsOpen)
            {
                UpdateStoreButtonState();
            }
        }

        public bool IsHandHolding(NearFarInteractor interactor)
        {
            if (interactor == null) return false;
            if (interactor.hasSelection)
            {
                foreach (var sel in interactor.interactablesSelected)
                {
                    if (sel is XRGrabInteractable) return true;
                }
            }
            return false;
        }

        public bool QuickStoreHeldItem(NearFarInteractor preferredHand = null)
        {
            FindInteractors();
            XRGrabInteractable grabToStore = null;

            if (preferredHand != null && preferredHand.hasSelection)
            {
                foreach (var sel in preferredHand.interactablesSelected)
                {
                    if (sel is XRGrabInteractable grab)
                    {
                        grabToStore = grab;
                        break;
                    }
                }
            }

            if (grabToStore == null)
            {
                grabToStore = GetHeldInteractable(out _);
            }

            if (grabToStore == null)
            {
                PlaySound(errorClip);
                ShowToast("Tidak ada alat yang sedang dipegang!");
                return false;
            }

            bool isNugget = IsStackableNugget(grabToStore.gameObject);
            int targetSlot = GetFirstEmptySlot();
            if (targetSlot == -1)
            {
                if (isNugget)
                {
                    int existingGoldSlot = FindGoldStackSlotIndex();
                    targetSlot = existingGoldSlot >= 0 ? existingGoldSlot : 0;
                }
                else
                {
                    PlaySound(errorClip);
                    ShowToast("Tas Penuh! Kosongkan slot dulu.");
                    return false;
                }
            }

            string cleanName = FormatDisplayName(grabToStore.gameObject.name);
            bool success = StoreItemInternal(grabToStore, targetSlot);
            if (success && !isNugget)
            {
                ShowToast($"[+] {cleanName} masuk ke Tas");
            }
            return success;
        }

        public void ShowToast(string message)
        {
            if (toastPanel != null && toastText != null)
            {
                EnsureToastLayoutFit();
                if (m_ToastCoroutine != null) StopCoroutine(m_ToastCoroutine);
                m_ToastCoroutine = StartCoroutine(ToastRoutine(message));
            }
            else
            {
                SetStatus(message);
            }
        }

        private void EnsureToastLayoutFit()
        {
            if (toastPanel != null)
            {
                var panelRt = toastPanel.GetComponent<RectTransform>();
                if (panelRt != null && panelRt.sizeDelta.x < 640f)
                {
                    panelRt.sizeDelta = new Vector2(640f, Mathf.Max(panelRt.sizeDelta.y, 72f));
                }
            }

            if (toastText != null)
            {
                var txtRt = toastText.rectTransform;
                if (txtRt != null && txtRt.anchorMin == txtRt.anchorMax && txtRt.sizeDelta.x < 600f)
                {
                    txtRt.sizeDelta = new Vector2(600f, Mathf.Max(txtRt.sizeDelta.y, 56f));
                }
                toastText.enableAutoSizing = true;
                if (toastText.fontSizeMax < 22f) toastText.fontSizeMax = 26f;
                toastText.fontSizeMin = 15f;
                toastText.textWrappingMode = TextWrappingModes.Normal;
            }
        }

        private IEnumerator ToastRoutine(string message)
        {
            if (m_MainCamera == null) m_MainCamera = Camera.main;
            if (m_MainCamera != null)
            {
                Vector3 fwd = m_MainCamera.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();

                if (m_IsOpen && inventoryPanel != null && inventoryPanel.activeInHierarchy)
                {
                    // Place toast cleanly above the open inventory panel so it never covers slots 1-2
                    toastPanel.transform.position = inventoryPanel.transform.position + Vector3.up * 0.36f - fwd * 0.03f;
                    toastPanel.transform.rotation = Quaternion.LookRotation(fwd);
                }
                else
                {
                    float toastDist = ComputeObstacleClampedDistance(m_MainCamera.transform.position, fwd, 0.78f);
                    toastPanel.transform.position = m_MainCamera.transform.position + fwd * toastDist + Vector3.up * -0.14f;
                    toastPanel.transform.rotation = Quaternion.LookRotation(fwd);
                }
            }

            toastText.text = message;
            toastPanel.SetActive(true);
            yield return new WaitForSecondsRealtime(1.8f);
            toastPanel.SetActive(false);
            m_ToastCoroutine = null;
        }

        public void ToggleInventory()
        {
            if (m_IsOpen) CloseInventory();
            else OpenInventory();
        }

        private float ComputeObstacleClampedDistance(Vector3 camPos, Vector3 horizontalDir, float desiredDist)
        {
            int obstacleMask = ~LayerMask.GetMask("UI", "Ignore Raycast");
            Transform rigRoot = targetCamera != null ? targetCamera.root : (m_MainCamera != null ? m_MainCamera.transform.root : null);
            RaycastHit[] hits = Physics.SphereCastAll(camPos, 0.14f, horizontalDir, desiredDist, obstacleMask, QueryTriggerInteraction.Ignore);
            float nearestHit = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;
                if (rigRoot != null && h.collider.transform.IsChildOf(rigRoot)) continue;
                var heldGrab = h.collider.GetComponentInParent<XRGrabInteractable>();
                if (heldGrab != null && heldGrab.isSelected) continue;
                if (h.distance > 0.05f && h.distance < nearestHit)
                    nearestHit = h.distance;
            }

            if (nearestHit < float.MaxValue)
            {
                return Mathf.Clamp(nearestHit - 0.14f, 0.48f, desiredDist);
            }
            return desiredDist;
        }

        private float ComputeTargetHeightY(Vector3 camPos, float effectiveDist)
        {
            float baseOffset = Mathf.Max(heightOffset, -0.06f);
            float pitchFollow = 0f;
            if (targetCamera != null)
            {
                pitchFollow = Mathf.Clamp(targetCamera.forward.y * effectiveDist * 0.55f, -0.32f, 0.14f);
            }
            return camPos.y + baseOffset + pitchFollow;
        }

        public void SnapToFront()
        {
            if (targetCamera == null)
            {
                var cam = Camera.main;
                if (cam != null) targetCamera = cam.transform;
            }

            if (targetCamera == null || inventoryPanel == null) return;

            Vector3 camFwd = targetCamera.forward;
            camFwd.y = 0f;
            currentHorizontalFacing = camFwd.sqrMagnitude > 0.001f ? camFwd.normalized : Vector3.forward;

            float effectiveDist = ComputeObstacleClampedDistance(targetCamera.position, currentHorizontalFacing, followDistance);
            Vector3 snapPos = targetCamera.position + currentHorizontalFacing * effectiveDist;
            snapPos.y = ComputeTargetHeightY(targetCamera.position, effectiveDist);
            inventoryPanel.transform.position = snapPos;
            inventoryPanel.transform.rotation = ComputeTargetRotation(snapPos, currentHorizontalFacing);
            lastPosition = snapPos;
            isCatchingUp = false;
            IsMenuMoving = false;
        }

        public void OpenInventory()
        {
            if (targetCamera == null)
            {
                var cam = Camera.main;
                if (cam != null) targetCamera = cam.transform;
            }

            if (inventoryPanel != null)
            {
                var canvas = inventoryPanel.GetComponent<Canvas>();
                if (canvas != null && canvas.worldCamera == null && Camera.main != null)
                {
                    canvas.worldCamera = Camera.main;
                }

                SnapToFront();
                inventoryPanel.SetActive(true);
            }

            m_IsOpen = true;
            PlaySound(openClip);
            UpdateUI();
        }

        public void CloseInventory()
        {
            if (inventoryPanel != null)
            {
                inventoryPanel.SetActive(false);
            }
            m_IsOpen = false;
            IsMenuMoving = false;
            PlaySound(closeClip);
        }

        private void LateUpdate()
        {
            if (!m_IsOpen || !enableLazyFollow || inventoryPanel == null)
            {
                IsMenuMoving = false;
                return;
            }

            if (targetCamera == null)
            {
                var cam = Camera.main;
                if (cam != null) targetCamera = cam.transform;
                else return;
            }

            Vector3 camPos = targetCamera.position;
            Vector3 camFwd = targetCamera.forward;
            camFwd.y = 0f;

            if (camFwd.sqrMagnitude < 0.001f) return;
            camFwd.Normalize();

            // Calculate horizontal angle between current menu facing and camera forward
            float angle = Vector3.Angle(currentHorizontalFacing, camFwd);

            if (!isCatchingUp && angle > deadzoneAngle)
            {
                isCatchingUp = true;
            }
            else if (isCatchingUp && angle < catchUpThreshold)
            {
                isCatchingUp = false;
            }

            if (isCatchingUp)
            {
                currentHorizontalFacing = Vector3.Slerp(currentHorizontalFacing, camFwd, followSpeed * Time.deltaTime).normalized;
            }

            // Target position: along horizontal direction with obstacle avoidance clamp and gaze-aware vertical height
            float effectiveDist = ComputeObstacleClampedDistance(camPos, currentHorizontalFacing, followDistance);
            Vector3 targetPos = camPos + currentHorizontalFacing * effectiveDist;
            float desiredY = ComputeTargetHeightY(camPos, effectiveDist);
            float newY = Mathf.Lerp(inventoryPanel.transform.position.y, desiredY, heightSpeed * Time.deltaTime);
            targetPos.y = newY;

            inventoryPanel.transform.position = Vector3.Lerp(inventoryPanel.transform.position, targetPos, followSpeed * Time.deltaTime);

            // Target rotation
            Quaternion targetRot = ComputeTargetRotation(inventoryPanel.transform.position, currentHorizontalFacing);
            inventoryPanel.transform.rotation = Quaternion.Slerp(inventoryPanel.transform.rotation, targetRot, followSpeed * Time.deltaTime);

            // Determine if the menu is considered in motion
            float moveDelta = (inventoryPanel.transform.position - lastPosition).sqrMagnitude;
            lastPosition = inventoryPanel.transform.position;
            IsMenuMoving = isCatchingUp || (moveDelta > 0.0001f);
        }

        private Quaternion ComputeTargetRotation(Vector3 menuPos, Vector3 forwardDir)
        {
            if (!enableSubtlePitch || targetCamera == null)
            {
                return Quaternion.LookRotation(forwardDir, Vector3.up);
            }

            Vector3 toCamera = targetCamera.position - menuPos;
            if (toCamera.sqrMagnitude < 0.001f)
            {
                return Quaternion.LookRotation(forwardDir, Vector3.up);
            }

            // Canvas forward points away from camera so front face is visible
            Vector3 desiredFwd = -toCamera.normalized;
            float pitch = Mathf.Asin(Mathf.Clamp(desiredFwd.y, -1f, 1f)) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(pitch, -maxPitchAngle, maxPitchAngle);

            Vector3 horizontalDir = forwardDir.normalized;
            Quaternion yawRot = Quaternion.LookRotation(horizontalDir, Vector3.up);
            Quaternion pitchRot = Quaternion.Euler(pitch, 0f, 0f);

            return yawRot * pitchRot;
        }

        public void PlayHoverSound()
        {
            if (IsMenuMoving) return;
            if (audioSource != null && hoverClip != null)
            {
                audioSource.PlayOneShot(hoverClip, 0.4f);
            }
        }

        private float lastClickSoundTime = -1f;

        public void PlayClickSound()
        {
            if (Time.unscaledTime - lastClickSoundTime < 0.08f)
            {
                return;
            }
            lastClickSoundTime = Time.unscaledTime;

            if (audioSource != null && clickClip != null)
            {
                audioSource.PlayOneShot(clickClip, 0.8f);
            }
        }

        private void OnDisable()
        {
            IsMenuMoving = false;
        }

        private void OnSlotClicked(int index)
        {
            if (index < 0 || index >= maxSlots) return;

            if (m_Slots[index].isOccupied)
            {
                // Retrieve item
                RetrieveItem(index);
            }
            else
            {
                // Slot is empty -> Try to store held item into this slot
                StoreHeldItem(index);
            }
        }

        private XRGrabInteractable GetHeldInteractable(out NearFarInteractor holdingInteractor)
        {
            FindInteractors();
            holdingInteractor = null;

            // Check Right Hand first
            if (rightNearFar != null && rightNearFar.hasSelection)
            {
                foreach (var sel in rightNearFar.interactablesSelected)
                {
                    if (sel is XRGrabInteractable grab)
                    {
                        holdingInteractor = rightNearFar;
                        return grab;
                    }
                }
            }

            // Check Left Hand
            if (leftNearFar != null && leftNearFar.hasSelection)
            {
                foreach (var sel in leftNearFar.interactablesSelected)
                {
                    if (sel is XRGrabInteractable grab)
                    {
                        holdingInteractor = leftNearFar;
                        return grab;
                    }
                }
            }

            return null;
        }

        private void UpdateStoreButtonState()
        {
            if (storeHeldButton == null || storeHeldButtonText == null) return;

            var held = GetHeldInteractable(out var interactor);
            if (held != null)
            {
                string handName = interactor == rightNearFar ? "Kanan" : "Kiri";
                string cleanName = FormatDisplayName(held.gameObject.name);
                storeHeldButtonText.text = $"Simpan {cleanName} ({handName})";
                storeHeldButton.interactable = HasEmptySlot() || IsStackableNugget(held.gameObject);
            }
            else
            {
                storeHeldButtonText.text = "Tangan Kosong (Pegang alat dulu)";
                storeHeldButton.interactable = false;
            }
        }

        public bool HasEmptySlot()
        {
            for (int i = 0; i < maxSlots; i++)
            {
                if (!m_Slots[i].isOccupied) return true;
            }
            return false;
        }

        public bool HasItemInBagOrHand(string keyword)
        {
            if (string.IsNullOrEmpty(keyword)) return false;

            if (m_Slots != null)
            {
                for (int i = 0; i < m_Slots.Length; i++)
                {
                    if (m_Slots[i] != null && m_Slots[i].isOccupied)
                    {
                        if (!string.IsNullOrEmpty(m_Slots[i].itemName) && m_Slots[i].itemName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                            return true;
                        if (!string.IsNullOrEmpty(m_Slots[i].itemDisplayName) && m_Slots[i].itemDisplayName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                            return true;
                    }
                }
            }

            FindInteractors();
            if (rightNearFar != null && rightNearFar.hasSelection)
            {
                foreach (var sel in rightNearFar.interactablesSelected)
                {
                    if (sel is Component comp)
                    {
                        if (comp.gameObject.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                        if (comp.transform.root != null && comp.transform.root.gameObject.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    }
                }
            }

            if (leftNearFar != null && leftNearFar.hasSelection)
            {
                foreach (var sel in leftNearFar.interactablesSelected)
                {
                    if (sel is Component comp)
                    {
                        if (comp.gameObject.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                        if (comp.transform.root != null && comp.transform.root.gameObject.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    }
                }
            }

            return false;
        }

        private int GetFirstEmptySlot()
        {
            for (int i = 0; i < maxSlots; i++)
            {
                if (!m_Slots[i].isOccupied) return i;
            }
            return -1;
        }

        private static bool IsStackableNugget(GameObject go)
        {
            if (go == null) return false;
            string n = go.name;
            if (string.IsNullOrEmpty(n)) return false;
            if (n.IndexOf("Gold_Bar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Gold_Pouch", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }
            return n.StartsWith("Gold_Nugget", StringComparison.OrdinalIgnoreCase) ||
                   n.StartsWith("Ore_Nugget", StringComparison.OrdinalIgnoreCase);
        }

        private static string ParseGoldTierFromName(string goName)
        {
            if (string.IsNullOrEmpty(goName)) return "S";
            if (goName.EndsWith("_XL", StringComparison.OrdinalIgnoreCase) || goName.IndexOf("_XL", StringComparison.OrdinalIgnoreCase) >= 0) return "XL";
            if (goName.EndsWith("_L", StringComparison.OrdinalIgnoreCase) || goName.IndexOf("_Large", StringComparison.OrdinalIgnoreCase) >= 0) return "L";
            if (goName.EndsWith("_M", StringComparison.OrdinalIgnoreCase) || goName.IndexOf("_Medium", StringComparison.OrdinalIgnoreCase) >= 0) return "M";
            return "S";
        }

        public bool StoreHeldItem(int targetSlot = -1)
        {
            var grab = GetHeldInteractable(out var interactor);
            if (grab == null)
            {
                SetStatus("Tidak ada alat yang sedang dipegang!");
                PlaySound(errorClip);
                return false;
            }

            int slotIndex = targetSlot;
            if (slotIndex < 0 || slotIndex >= maxSlots || m_Slots[slotIndex].isOccupied)
            {
                slotIndex = GetFirstEmptySlot();
            }

            if (slotIndex == -1)
            {
                if (IsStackableNugget(grab.gameObject))
                {
                    int existingGoldSlot = FindGoldStackSlotIndex();
                    slotIndex = existingGoldSlot >= 0 ? existingGoldSlot : 0;
                }
                else
                {
                    SetStatus("Tas Penuh! Kosongkan slot terlebih dahulu.");
                    PlaySound(errorClip);
                    return false;
                }
            }

            return StoreItemInternal(grab, slotIndex);
        }

        public bool StoreItemDirect(XRGrabInteractable grab)
        {
            if (grab == null) return false;
            int emptySlot = GetFirstEmptySlot();
            if (emptySlot == -1)
            {
                if (IsStackableNugget(grab.gameObject))
                {
                    int existingGoldSlot = FindGoldStackSlotIndex();
                    emptySlot = existingGoldSlot >= 0 ? existingGoldSlot : 0;
                }
                else
                {
                    SetStatus("Tas Penuh!");
                    PlaySound(errorClip);
                    return false;
                }
            }
            return StoreItemInternal(grab, emptySlot);
        }

        private bool StoreItemInternal(XRGrabInteractable grab, int slotIndex)
        {
            if (grab == null) return false;

            // Merge popped stack nuggets (gold or other metals) back into ore stack counts & session state,
            // even if the last nugget was popped (FindGoldStackSlotIndex() == -1) or all 4 tool slots are occupied.
            GameObject candidateGo = grab.gameObject;
            if (IsStackableNugget(candidateGo))
            {
                string matKey = "Gold";
                string tierKey = "S";
                if (candidateGo.name.IndexOf("Copper", StringComparison.OrdinalIgnoreCase) >= 0) matKey = "Copper";
                else if (candidateGo.name.IndexOf("Nickel", StringComparison.OrdinalIgnoreCase) >= 0) matKey = "Nickel";
                else if (candidateGo.name.IndexOf("Silver", StringComparison.OrdinalIgnoreCase) >= 0) matKey = "Silver";
                else
                {
                    tierKey = ParseGoldTierFromName(candidateGo.name);
                }

                string visualKey = matKey == "Gold" ? $"Gold_{tierKey}" : matKey;
                Mesh fallbackMesh = null;
                Material fallbackMat = null;
                float fallbackScale = 1f;
                if (!m_MaterialVisuals.ContainsKey(visualKey))
                {
                    var mf = candidateGo.GetComponent<MeshFilter>() ?? candidateGo.GetComponentInChildren<MeshFilter>(true);
                    var mr = candidateGo.GetComponent<MeshRenderer>() ?? candidateGo.GetComponentInChildren<MeshRenderer>(true);
                    fallbackMesh = mf != null ? mf.sharedMesh : null;
                    fallbackMat = mr != null ? mr.sharedMaterial : null;
                    fallbackScale = Mathf.Max(0.1f, candidateGo.transform.localScale.x);
                }

                ForceDetachFromInteractors(grab);
                Destroy(candidateGo);
                AddCollectedMaterial(matKey, tierKey, FormatDisplayName(candidateGo.name), fallbackMesh, fallbackMat, fallbackScale);
                return true;
            }

            if (slotIndex < 0 || slotIndex >= maxSlots) return false;

            // 1. Force drop from all interactors currently selecting it
            ForceDetachFromInteractors(grab);

            // 2. Parent to storage container and deactivate physics
            GameObject itemGo = grab.gameObject;
            var rb = itemGo.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }

            itemGo.transform.SetParent(storedItemsContainer);
            itemGo.SetActive(false);

            // 3. Register to slot
            m_Slots[slotIndex].isOccupied = true;
            m_Slots[slotIndex].itemName = itemGo.name;
            m_Slots[slotIndex].itemDisplayName = FormatDisplayName(itemGo.name);
            m_Slots[slotIndex].itemGameObject = itemGo;
            m_Slots[slotIndex].grabInteractable = grab;

            PlaySound(storeClip);
            SetStatus($"Berhasil menyimpan {m_Slots[slotIndex].itemDisplayName} ke Tas.");
            UpdateUI();
            return true;
        }

        private void ForceDetachFromInteractors(XRGrabInteractable grab)
        {
            if (interactionManager != null && grab != null && grab.interactorsSelecting.Count > 0)
            {
                var interactorsCopy = new List<IXRSelectInteractor>(grab.interactorsSelecting);
                foreach (var inter in interactorsCopy)
                {
                    interactionManager.SelectExit(inter, (IXRSelectInteractable)grab);
                }
            }
        }

        private int FindGoldStackSlotIndex()
        {
            if (m_Slots == null) return -1;
            for (int i = 0; i < m_Slots.Length; i++)
            {
                if (m_Slots[i] != null && m_Slots[i].isOccupied && m_Slots[i].itemName == GOLD_STACK_ITEM_NAME)
                    return i;
            }
            return -1;
        }

        private string BuildGoldBreakdownText()
        {
            var parts = new List<string>(4);
            if (m_GoldCountS > 0) parts.Add($"S:{m_GoldCountS}");
            if (m_GoldCountM > 0) parts.Add($"M:{m_GoldCountM}");
            if (m_GoldCountL > 0) parts.Add($"L:{m_GoldCountL}");
            if (m_GoldCountXL > 0) parts.Add($"XL:{m_GoldCountXL}");
            return parts.Count > 0 ? string.Join(" ", parts) : "0";
        }

        private string BuildMaterialSlotLabel()
        {
            int gold = TotalGoldCollected;
            int total = TotalMaterialsCollected;
            if (total <= 0) return "";

            int distinctTypes = (gold > 0 ? 1 : 0) + (m_SilverCount > 0 ? 1 : 0) + (m_NickelCount > 0 ? 1 : 0) + (m_CopperCount > 0 ? 1 : 0);
            if (distinctTypes == 1)
            {
                if (gold > 0) return $"Emas x{gold} ({BuildGoldBreakdownText()})";
                if (m_SilverCount > 0) return $"Perak x{m_SilverCount}";
                if (m_NickelCount > 0) return $"Nikel x{m_NickelCount}";
                return $"Tembaga x{m_CopperCount}";
            }

            var parts = new List<string>(4);
            if (gold > 0) parts.Add($"Au:{gold}");
            if (m_SilverCount > 0) parts.Add($"Ag:{m_SilverCount}");
            if (m_NickelCount > 0) parts.Add($"Ni:{m_NickelCount}");
            if (m_CopperCount > 0) parts.Add($"Cu:{m_CopperCount}");
            return $"Logam x{total} ({string.Join(" ", parts)})";
        }

        private void CacheMaterialVisual(string visualKey, Mesh mesh, Material mat, float scaleMultiplier)
        {
            if (string.IsNullOrEmpty(visualKey) || (mesh == null && mat == null)) return;
            m_MaterialVisuals.TryGetValue(visualKey, out var existing);
            if (mesh != null) existing.mesh = mesh;
            if (mat != null) existing.material = mat;
            if (scaleMultiplier > 0f) existing.scale = Mathf.Max(0.1f, scaleMultiplier);
            else if (existing.scale <= 0f) existing.scale = 1f;
            m_MaterialVisuals[visualKey] = existing;
        }

        public bool AddCollectedGold(string tierSizeKey, string displayName, Mesh nuggetMesh, Material nuggetMaterial, float scaleMultiplier)
        {
            return AddCollectedMaterial("Gold", tierSizeKey, displayName, nuggetMesh, nuggetMaterial, scaleMultiplier);
        }

        public bool AddCollectedMaterial(string materialKey, string tierSizeKey, string displayName, Mesh nuggetMesh, Material nuggetMaterial, float scaleMultiplier)
        {
            string matKey = string.IsNullOrEmpty(materialKey) ? "Gold" : materialKey.Trim();
            string matUpper = matKey.ToUpperInvariant();
            string sizeKey = string.IsNullOrEmpty(tierSizeKey) ? "S" : tierSizeKey.Trim().ToUpperInvariant();
            string sampleGoName;
            string defaultLabel;
            string visualKey;

            if (matUpper == "COPPER")
            {
                m_CopperCount++;
                matKey = "Copper";
                visualKey = "Copper";
                sampleGoName = "Ore_Nugget_Copper";
                defaultLabel = "Bongkahan Tembaga (Copper)";
            }
            else if (matUpper == "NICKEL")
            {
                m_NickelCount++;
                matKey = "Nickel";
                visualKey = "Nickel";
                sampleGoName = "Ore_Nugget_Nickel";
                defaultLabel = "Bongkahan Nikel (Nickel)";
            }
            else if (matUpper == "SILVER")
            {
                m_SilverCount++;
                matKey = "Silver";
                visualKey = "Silver";
                sampleGoName = "Ore_Nugget_Silver";
                defaultLabel = "Bongkahan Perak (Silver)";
            }
            else
            {
                matKey = "Gold";
                if (sizeKey == "XL") m_GoldCountXL++;
                else if (sizeKey == "L") m_GoldCountL++;
                else if (sizeKey == "M") m_GoldCountM++;
                else { sizeKey = "S"; m_GoldCountS++; }
                visualKey = $"Gold_{sizeKey}";
                sampleGoName = $"Gold_Nugget_{sizeKey}";
                defaultLabel = $"Bongkahan Emas ({sizeKey})";
            }

            CacheMaterialVisual(visualKey, nuggetMesh, nuggetMaterial, scaleMultiplier);

            int total = TotalMaterialsCollected;
            string slotLabel = BuildMaterialSlotLabel();

            int slotIndex = FindGoldStackSlotIndex();
            if (slotIndex == -1)
            {
                slotIndex = GetFirstEmptySlot();
            }

            if (slotIndex >= 0)
            {
                if (m_Slots[slotIndex].itemGameObject == null && nuggetMesh != null)
                {
                    GameObject sampleGo = CreateGrabbableGoldNugget(sampleGoName, nuggetMesh, nuggetMaterial, scaleMultiplier);
                    sampleGo.transform.SetParent(storedItemsContainer, false);
                    sampleGo.SetActive(false);
                    m_Slots[slotIndex].itemGameObject = sampleGo;
                    m_Slots[slotIndex].grabInteractable = sampleGo.GetComponent<XRGrabInteractable>();
                }

                m_Slots[slotIndex].isOccupied = true;
                m_Slots[slotIndex].itemName = GOLD_STACK_ITEM_NAME;
                m_Slots[slotIndex].itemDisplayName = slotLabel;
            }

            PlaySound(storeClip);
            SyncSessionGold(visualKey, nuggetMesh, nuggetMaterial, scaleMultiplier);
            string toastTitle = string.IsNullOrEmpty(displayName) ? defaultLabel : displayName;
            if (slotIndex >= 0)
            {
                SetStatus($"{toastTitle} tersimpan! Total Logam:\u00A0{total}");
                ShowToast($"[+] {toastTitle} -> Tas (Total:\u00A0{total})");
            }
            else
            {
                SetStatus($"{toastTitle} masuk kantong! (4 slot alat penuh, Total Logam:\u00A0{total})");
                ShowToast($"[+] {toastTitle} -> Kantong (Slot penuh, Total:\u00A0{total})");
            }
            UpdateUI();
            OnInventoryUpdated?.Invoke();
            return true;
        }

        private void SyncSessionGold(string visualKey = null, Mesh nuggetMesh = null, Material nuggetMaterial = null, float scaleMultiplier = 0f)
        {
            if (!ShouldPersistGoldInCurrentScene()) return;

            s_SessionGoldS = m_GoldCountS;
            s_SessionGoldM = m_GoldCountM;
            s_SessionGoldL = m_GoldCountL;
            s_SessionGoldXL = m_GoldCountXL;
            s_SessionSilver = m_SilverCount;
            s_SessionNickel = m_NickelCount;
            s_SessionCopper = m_CopperCount;
            if (nuggetMesh != null) s_SessionNuggetMesh = nuggetMesh;
            if (nuggetMaterial != null) s_SessionNuggetMaterial = nuggetMaterial;
            if (scaleMultiplier > 0f) s_SessionNuggetScale = Mathf.Max(0.1f, scaleMultiplier);
            if (!string.IsNullOrEmpty(visualKey) && m_MaterialVisuals.TryGetValue(visualKey, out var cached))
            {
                s_SessionMaterialVisuals[visualKey] = cached;
            }
        }

        private void RestoreSessionGoldIfNeeded()
        {
            if (!ShouldPersistGoldInCurrentScene()) return;

            int sessionTotal = s_SessionGoldS + s_SessionGoldM + s_SessionGoldL + s_SessionGoldXL
                             + s_SessionSilver + s_SessionNickel + s_SessionCopper;
            if (sessionTotal <= 0 || TotalMaterialsCollected > 0 || m_Slots == null) return;

            m_GoldCountS = s_SessionGoldS;
            m_GoldCountM = s_SessionGoldM;
            m_GoldCountL = s_SessionGoldL;
            m_GoldCountXL = s_SessionGoldXL;
            m_SilverCount = s_SessionSilver;
            m_NickelCount = s_SessionNickel;
            m_CopperCount = s_SessionCopper;

            foreach (var kv in s_SessionMaterialVisuals)
            {
                m_MaterialVisuals[kv.Key] = kv.Value;
            }

            int slotIndex = FindGoldStackSlotIndex();
            if (slotIndex == -1) slotIndex = GetFirstEmptySlot();
            if (slotIndex < 0)
            {
                OnInventoryUpdated?.Invoke();
                return;
            }

            string restoredGoName;
            string restoredVisualKey;
            if (m_GoldCountS > 0) { restoredGoName = "Gold_Nugget_S"; restoredVisualKey = "Gold_S"; }
            else if (m_GoldCountM > 0) { restoredGoName = "Gold_Nugget_M"; restoredVisualKey = "Gold_M"; }
            else if (m_GoldCountL > 0) { restoredGoName = "Gold_Nugget_L"; restoredVisualKey = "Gold_L"; }
            else if (m_GoldCountXL > 0) { restoredGoName = "Gold_Nugget_XL"; restoredVisualKey = "Gold_XL"; }
            else if (m_SilverCount > 0) { restoredGoName = "Ore_Nugget_Silver"; restoredVisualKey = "Silver"; }
            else if (m_NickelCount > 0) { restoredGoName = "Ore_Nugget_Nickel"; restoredVisualKey = "Nickel"; }
            else { restoredGoName = "Ore_Nugget_Copper"; restoredVisualKey = "Copper"; }

            Mesh mesh = s_SessionNuggetMesh;
            Material mat = s_SessionNuggetMaterial;
            float scale = s_SessionNuggetScale;
            if (m_MaterialVisuals.TryGetValue(restoredVisualKey, out var cachedVis) && cachedVis.mesh != null)
            {
                mesh = cachedVis.mesh;
                mat = cachedVis.material;
                scale = cachedVis.scale;
            }

            if (mesh == null)
            {
                GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                mesh = tmp.GetComponent<MeshFilter>()?.sharedMesh;
                Destroy(tmp);
                scale = 0.06f;
            }
            if (mat == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (sh != null)
                {
                    mat = new Material(sh);
                    mat.color = new Color(0.95f, 0.76f, 0.22f, 1f);
                }
            }

            if (m_Slots[slotIndex].itemGameObject == null && mesh != null)
            {
                GameObject sampleGo = CreateGrabbableGoldNugget(restoredGoName, mesh, mat, scale);
                sampleGo.transform.SetParent(storedItemsContainer, false);
                sampleGo.SetActive(false);
                m_Slots[slotIndex].itemGameObject = sampleGo;
                m_Slots[slotIndex].grabInteractable = sampleGo.GetComponent<XRGrabInteractable>();
            }

            m_Slots[slotIndex].isOccupied = true;
            m_Slots[slotIndex].itemName = GOLD_STACK_ITEM_NAME;
            m_Slots[slotIndex].itemDisplayName = BuildMaterialSlotLabel();
            OnInventoryUpdated?.Invoke();
        }

        private GameObject CreateGrabbableGoldNugget(string goName, Mesh mesh, Material mat, float scaleMultiplier)
        {
            GameObject go = new GameObject(goName);
            go.transform.localScale = Vector3.one * Mathf.Max(0.1f, scaleMultiplier);

            if (mesh != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                mc.convex = true;

                CharacterController cc = FindFirstObjectByType<CharacterController>();
                if (cc != null) Physics.IgnoreCollision(cc, mc);
            }

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            go.AddComponent<XRGrabInteractable>();
            go.AddComponent<XRRestingProp>();
            return go;
        }

        public bool RetrieveItem(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= maxSlots) return false;
            if (!m_Slots[slotIndex].isOccupied) return false;

            var slot = m_Slots[slotIndex];
            bool isGoldStack = slot.itemName == GOLD_STACK_ITEM_NAME;
            bool keepStackAfterPop = isGoldStack && TotalMaterialsCollected > 1;

            GameObject itemGo = slot.itemGameObject;
            XRGrabInteractable grab = slot.grabInteractable;

            string poppedMaterialKey = "Gold";
            string poppedSizeKey = "S";
            string poppedLabel = "1x Bongkahan Emas";
            if (isGoldStack)
            {
                if (m_GoldCountS > 0) { poppedMaterialKey = "Gold"; poppedSizeKey = "S"; poppedLabel = "1x Bongkahan Emas (S)"; }
                else if (m_GoldCountM > 0) { poppedMaterialKey = "Gold"; poppedSizeKey = "M"; poppedLabel = "1x Bongkahan Emas (M)"; }
                else if (m_GoldCountL > 0) { poppedMaterialKey = "Gold"; poppedSizeKey = "L"; poppedLabel = "1x Bongkahan Emas (L)"; }
                else if (m_GoldCountXL > 0) { poppedMaterialKey = "Gold"; poppedSizeKey = "XL"; poppedLabel = "1x Bongkahan Emas (XL)"; }
                else if (m_SilverCount > 0) { poppedMaterialKey = "Silver"; poppedLabel = "1x Bongkahan Perak"; }
                else if (m_NickelCount > 0) { poppedMaterialKey = "Nickel"; poppedLabel = "1x Bongkahan Nikel"; }
                else if (m_CopperCount > 0) { poppedMaterialKey = "Copper"; poppedLabel = "1x Bongkahan Tembaga"; }
            }

            if (itemGo == null)
            {
                slot.isOccupied = false;
                UpdateUI();
                return false;
            }

            string poppedVisualKey = isGoldStack
                ? (poppedMaterialKey == "Gold" ? $"Gold_{poppedSizeKey}" : poppedMaterialKey)
                : "";
            string poppedGoName = isGoldStack
                ? (poppedMaterialKey == "Gold" ? $"Gold_Nugget_{poppedSizeKey}" : $"Ore_Nugget_{poppedMaterialKey}")
                : "";

            MaterialVisualCache cachedVis = default;
            bool hasCachedVis = false;
            if (isGoldStack)
            {
                hasCachedVis = (m_MaterialVisuals.TryGetValue(poppedVisualKey, out cachedVis) && cachedVis.mesh != null)
                    || (poppedMaterialKey == "Gold" && m_MaterialVisuals.TryGetValue("Gold", out cachedVis) && cachedVis.mesh != null);
            }

            if (isGoldStack && hasCachedVis)
            {
                if (!keepStackAfterPop && slot.itemGameObject != null)
                {
                    Destroy(slot.itemGameObject);
                }
                itemGo = CreateGrabbableGoldNugget(poppedGoName, cachedVis.mesh, cachedVis.material, cachedVis.scale);
                grab = itemGo.GetComponent<XRGrabInteractable>();
            }
            else if (keepStackAfterPop)
            {
                itemGo = Instantiate(itemGo);
                itemGo.name = isGoldStack ? poppedGoName : slot.itemGameObject.name;
                grab = itemGo.GetComponent<XRGrabInteractable>() ?? itemGo.GetComponentInChildren<XRGrabInteractable>(true);
            }
            else
            {
                if (isGoldStack) itemGo.name = poppedGoName;
                if (grab == null)
                {
                    grab = itemGo.GetComponent<XRGrabInteractable>() ?? itemGo.GetComponentInChildren<XRGrabInteractable>(true);
                    slot.grabInteractable = grab;
                }
            }

            // 1. Resolve spawn pose near player's free hand or inventory panel BEFORE activating item
            FindInteractors();
            NearFarInteractor targetHand = null;
            if (rightNearFar != null && !rightNearFar.hasSelection) targetHand = rightNearFar;
            else if (leftNearFar != null && !leftNearFar.hasSelection) targetHand = leftNearFar;

            Vector3 spawnPos;
            Quaternion spawnRot;

            if (targetHand != null && targetHand.transform.parent != null)
            {
                spawnPos = targetHand.transform.parent.position + targetHand.transform.parent.forward * 0.10f;
                spawnRot = targetHand.transform.parent.rotation;
            }
            else if (inventoryPanel != null)
            {
                spawnPos = inventoryPanel.transform.position + inventoryPanel.transform.forward * -0.25f + Vector3.up * 0.05f;
                spawnRot = inventoryPanel.transform.rotation;
            }
            else if (targetCamera != null)
            {
                spawnPos = targetCamera.position + targetCamera.forward * 0.5f;
                spawnRot = targetCamera.rotation;
            }
            else
            {
                spawnPos = transform.position + transform.forward * 0.5f;
                spawnRot = transform.rotation;
            }

            // 2. Position BEFORE activating so Awake/OnEnable and physics colliders never see container origin (0,0,0)
            itemGo.transform.SetParent(null);
            itemGo.transform.SetPositionAndRotation(spawnPos, spawnRot);
            itemGo.SetActive(true);

            // Prevent retrieved tools/items from snagging on the player's CharacterController body capsule
            CharacterController playerCc = FindFirstObjectByType<CharacterController>();
            if (playerCc != null)
            {
                foreach (var col in itemGo.GetComponentsInChildren<Collider>(true))
                {
                    if (col != null) Physics.IgnoreCollision(playerCc, col);
                }
            }

            var rb = itemGo.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.constraints = RigidbodyConstraints.None;
                rb.position = spawnPos;
                rb.rotation = spawnRot;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();

            // 3. Auto-grab directly into hand (force Near attach so active far-ray does not lock item meters away)
            if (grab != null && targetHand != null && interactionManager != null)
            {
                var prevFarMode = targetHand.farAttachMode;
                targetHand.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractorFarAttachMode.Near;
                targetHand.interactionAttachController?.ResetOffset();
                interactionManager.SelectEnter((IXRSelectInteractor)targetHand, (IXRSelectInteractable)grab);
                targetHand.interactionAttachController?.ResetOffset();
                targetHand.farAttachMode = prevFarMode;
            }

            string retrievedName = !string.IsNullOrEmpty(slot.itemDisplayName) ? slot.itemDisplayName : FormatDisplayName(slot.itemName);
            if (isGoldStack)
            {
                if (m_GoldCountS > 0) m_GoldCountS--;
                else if (m_GoldCountM > 0) m_GoldCountM--;
                else if (m_GoldCountL > 0) m_GoldCountL--;
                else if (m_GoldCountXL > 0) m_GoldCountXL--;
                else if (m_SilverCount > 0) m_SilverCount--;
                else if (m_NickelCount > 0) m_NickelCount--;
                else if (m_CopperCount > 0) m_CopperCount--;
                SyncSessionGold();
            }

            if (keepStackAfterPop && TotalMaterialsCollected > 0)
            {
                slot.itemDisplayName = BuildMaterialSlotLabel();
                retrievedName = poppedLabel;
            }
            else
            {
                slot.isOccupied = false;
                slot.itemGameObject = null;
                slot.grabInteractable = null;
                slot.itemName = "";
                slot.itemDisplayName = "";
            }

            PlaySound(retrieveClip);
            SetStatus($"Mengeluarkan {retrievedName} dari Tas.");
            ShowToast($"[-] {retrievedName} keluar dari Tas");
            UpdateUI();
            if (isGoldStack)
            {
                OnInventoryUpdated?.Invoke();
            }
            return true;
        }

        private void UpdateUI()
        {
            if (m_Slots == null) return;

            for (int i = 0; i < maxSlots; i++)
            {
                if (i >= slotButtons.Length) break;

                bool occupied = m_Slots[i].isOccupied;

                if (slotBackgrounds != null && i < slotBackgrounds.Length && slotBackgrounds[i] != null)
                {
                    slotBackgrounds[i].color = occupied ? occupiedSlotBg : emptySlotBg;
                }

                if (slotNameTexts != null && i < slotNameTexts.Length && slotNameTexts[i] != null)
                {
                    if (occupied)
                    {
                        slotNameTexts[i].text = m_Slots[i].itemDisplayName;
                        slotNameTexts[i].color = goldAccentColor;
                    }
                    else
                    {
                        slotNameTexts[i].text = $"[ Slot {i + 1} Kosong ]";
                        slotNameTexts[i].color = emptyTextColor;
                    }
                }

                if (slotActionTexts != null && i < slotActionTexts.Length && slotActionTexts[i] != null)
                {
                    slotActionTexts[i].text = occupied ? "Klik untuk Ambil" : "Klik untuk Simpan";
                    slotActionTexts[i].color = occupied ? Color.white : emptyTextColor;
                }
            }

            UpdateStoreButtonState();
            if (statusText != null && (string.IsNullOrEmpty(statusText.text) || statusText.text.StartsWith("Saldo:")))
            {
                bool hiddenInPouch = TotalMaterialsCollected > 0 && FindGoldStackSlotIndex() == -1;
                statusText.text = hiddenInPouch
                    ? $"Saldo: ${s_SessionMoney:N0} | Kantong Logam: {TotalMaterialsCollected} (Slot penuh)"
                    : $"Saldo: ${s_SessionMoney:N0} | Total Logam: {TotalMaterialsCollected}";
            }
        }

        public void SetStatus(string message)
        {
            if (statusText != null)
            {
                statusText.text = message;
            }
        }

        private void PlaySound(AudioClip clip)
        {
            if (audioSource != null && clip != null)
            {
                audioSource.PlayOneShot(clip);
            }
        }

        public static string FormatDisplayName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return "Item";
            string s = rawName.Replace("(Clone)", "").Trim();

            if (s.IndexOf("pan", StringComparison.OrdinalIgnoreCase) >= 0) return "Gold Pan";
            if (s.IndexOf("pickaxe-upgraded", StringComparison.OrdinalIgnoreCase) >= 0) return "Beliung Emas";
            if (s.IndexOf("pickaxe", StringComparison.OrdinalIgnoreCase) >= 0) return "Beliung (Pickaxe)";
            if (s.IndexOf("shovel-upgraded", StringComparison.OrdinalIgnoreCase) >= 0) return "Sekop Baja";
            if (s.IndexOf("shovel", StringComparison.OrdinalIgnoreCase) >= 0) return "Sekop (Shovel)";
            if (s.IndexOf("axe", StringComparison.OrdinalIgnoreCase) >= 0) return "Kapak (Axe)";
            if (s.IndexOf("hammer", StringComparison.OrdinalIgnoreCase) >= 0) return "Palu (Hammer)";
            if (s.IndexOf("bar", StringComparison.OrdinalIgnoreCase) >= 0) return "Batangan Emas (Gold Bar)";
            if (s.IndexOf("pouch", StringComparison.OrdinalIgnoreCase) >= 0) return "Kantong Emas (Gold Pouch)";
            if (s.IndexOf("ore_nugget_copper", StringComparison.OrdinalIgnoreCase) >= 0) return "Bongkahan Tembaga (Copper)";
            if (s.IndexOf("ore_nugget_nickel", StringComparison.OrdinalIgnoreCase) >= 0) return "Bongkahan Nikel (Nickel)";
            if (s.IndexOf("ore_nugget_silver", StringComparison.OrdinalIgnoreCase) >= 0) return "Bongkahan Perak (Silver)";
            if (s.IndexOf("nugget_xl", StringComparison.OrdinalIgnoreCase) >= 0) return "Bongkahan Emas Raksasa (XL)";
            if (s.IndexOf("nugget_large", StringComparison.OrdinalIgnoreCase) >= 0 || s.Equals("Gold_Nugget_L", StringComparison.OrdinalIgnoreCase)) return "Bongkahan Emas Besar (L)";
            if (s.IndexOf("nugget_medium", StringComparison.OrdinalIgnoreCase) >= 0 || s.Equals("Gold_Nugget_M", StringComparison.OrdinalIgnoreCase)) return "Bongkahan Emas Sedang (M)";
            if (s.IndexOf("nugget_small", StringComparison.OrdinalIgnoreCase) >= 0 || s.Equals("Gold_Nugget_S", StringComparison.OrdinalIgnoreCase)) return "Bongkahan Emas Kecil (S)";
            if (s.IndexOf("bucket", StringComparison.OrdinalIgnoreCase) >= 0) return "Ember (Bucket)";
            if (s.IndexOf("bottle", StringComparison.OrdinalIgnoreCase) >= 0) return "Botol Air (Bottle)";

            return s.Replace("tool-", "").Replace("Gold_", "Gold ");
        }
    }
}
