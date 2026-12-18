using System;
using System.Collections;
using DG.Tweening;
using ProspectorJourney.Room;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ProspectorJourney.Gameplay
{
    [Serializable]
    public struct OreSellEntry
    {
        public string tierKey;
        public string displayName;
        public string badgeCode;
        public int unitPrice;
        public Color swatchColor;
    }

    /// <summary>
    /// VR Gold Buyer Counter Payment System for GoldBuyerRoom:
    /// 1. Reveals a stylized World-Space counter prompt pill ("TALK & SELL GOLD") when player approaches the counter.
    /// 2. Activating the prompt (VR ray/click, [E], or VR [A]) summons the Gold Buyer to the teller window & opens
    ///    the angled Frontier Assay & Bullion Exchange Ledger beside the window (leaving the NPC's face unobstructed).
    /// 3. Supports per-tier Sell, bulk Sell All, animated cash balance roll-up, 3D NPC voice + bottom-center subtitles,
    ///    coin chimes, VR haptics, and automatic sync with the left-wall price board.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(50)]
    public class GoldBuyerShopCounterUI : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private GoldBuyerNpcController shopNpc;
        [SerializeField] private Transform counterWindowCenter;
        [SerializeField] private Transform npcServiceStandPoint;

        [Header("Proximity & Ergonomics")]
        [SerializeField] private float approachTriggerDistance = 2.45f;
        [SerializeField] private float autoCloseDistance = 3.45f;

        [Header("Assay Buy Prices ($)")]
        [SerializeField] private OreSellEntry[] oreCatalog = new OreSellEntry[]
        {
            new OreSellEntry { tierKey = "GOLD_XL", displayName = "Gold Nugget (XL)", badgeCode = "XL", unitPrice = 850, swatchColor = new Color(1.00f, 0.84f, 0.24f) },
            new OreSellEntry { tierKey = "GOLD_L",  displayName = "Gold Nugget (L)",  badgeCode = "L",  unitPrice = 400, swatchColor = new Color(0.95f, 0.75f, 0.18f) },
            new OreSellEntry { tierKey = "GOLD_M",  displayName = "Gold Nugget (M)",  badgeCode = "M",  unitPrice = 200, swatchColor = new Color(0.88f, 0.67f, 0.16f) },
            new OreSellEntry { tierKey = "GOLD_S",  displayName = "Gold Nugget (S)",  badgeCode = "S",  unitPrice = 100, swatchColor = new Color(0.78f, 0.58f, 0.14f) },
            new OreSellEntry { tierKey = "SILVER",  displayName = "Silver Ore",       badgeCode = "Ag", unitPrice = 50,  swatchColor = new Color(0.78f, 0.85f, 0.92f) },
            new OreSellEntry { tierKey = "NICKEL",  displayName = "Nickel Ore",       badgeCode = "Ni", unitPrice = 25,  swatchColor = new Color(0.64f, 0.69f, 0.67f) },
            new OreSellEntry { tierKey = "COPPER",  displayName = "Copper Ore",       badgeCode = "Cu", unitPrice = 15,  swatchColor = new Color(0.86f, 0.47f, 0.25f) }
        };

        [Header("Visual Assets (Fonts & 9-Sliced Sprites)")]
        [SerializeField] private TMP_FontAsset displayFont;
        [SerializeField] private TMP_FontAsset uiFont;
        [SerializeField] private TMP_FontAsset numberFont;
        [SerializeField] private Sprite cardSprite;
        [SerializeField] private Sprite pillSprite;
        [SerializeField] private Sprite frameSprite;
        [SerializeField] private Sprite badgeSprite;

        [Header("Counter SFX")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip uiClickClip;
        [SerializeField] private AudioClip uiCloseClip;
        [SerializeField] private AudioClip sellCoinClip;

        [Header("NPC Voice Clips (English)")]
        [SerializeField] private AudioClip[] shopGreetClips;
        [SerializeField] private AudioClip emptyBagClip;
        [SerializeField] private AudioClip sellNormalClip;
        [SerializeField] private AudioClip sellBigClip;
        [SerializeField] private AudioClip farewellClip;
        [SerializeField] private int bigSalePayoutThreshold = 400;

        [Header("Serialized UI Panels (Auto-Built)")]
        [SerializeField] private CanvasGroup promptCanvasGroup;
        [SerializeField] private Button promptButton;
        [SerializeField] private Image promptStatusDot;
        [SerializeField] private TextMeshProUGUI promptTitleText;
        [SerializeField] private TextMeshProUGUI promptSubText;

        [SerializeField] private CanvasGroup tradeCanvasGroup;
        [SerializeField] private RectTransform balanceCardRect;
        [SerializeField] private TextMeshProUGUI balanceText;
        [SerializeField] private TextMeshProUGUI totalPreviewText;
        [SerializeField] private TextMeshProUGUI totalCountText;
        [SerializeField] private TextMeshProUGUI payoutFlashText;
        [SerializeField] private Button sellAllButton;
        [SerializeField] private Image sellAllButtonBg;
        [SerializeField] private TextMeshProUGUI sellAllButtonText;
        [SerializeField] private Button closeButton;

        [Serializable]
        private struct RowUI
        {
            public string tierKey;
            public Color swatchColor;
            public Image rowBg;
            public Image accentBar;
            public Image badgeBg;
            public TextMeshProUGUI badgeText;
            public TextMeshProUGUI nameText;
            public TextMeshProUGUI unitRateText;
            public Image qtyPillBg;
            public TextMeshProUGUI qtyText;
            public TextMeshProUGUI subtotalText;
            public Button sellButton;
            public Image sellButtonBg;
            public TextMeshProUGUI sellButtonLabel;
        }

        [SerializeField] private RowUI[] rowUIs;

        // Frontier Bullion Exchange Palette (Smoked Walnut + Burnished Brass + Forest Emerald)
        private static readonly Color ColCardBg          = new Color(0.08f, 0.06f, 0.05f, 0.97f);
        private static readonly Color ColHeaderBg        = new Color(0.13f, 0.10f, 0.07f, 0.98f);
        private static readonly Color ColFooterBg        = new Color(0.11f, 0.08f, 0.06f, 0.98f);
        private static readonly Color ColRowOwnedBg      = new Color(0.18f, 0.13f, 0.09f, 0.96f);
        private static readonly Color ColRowEmptyBg      = new Color(0.11f, 0.09f, 0.07f, 0.72f);
        private static readonly Color ColBalanceCardBg   = new Color(0.08f, 0.16f, 0.11f, 0.98f);
        private static readonly Color ColQtyOwnedBg      = new Color(0.24f, 0.18f, 0.09f, 0.98f);
        private static readonly Color ColQtyEmptyBg      = new Color(0.14f, 0.11f, 0.09f, 0.70f);
        private static readonly Color ColBrassFrame      = new Color(0.84f, 0.66f, 0.28f, 1.00f);
        private static readonly Color ColBrassSubtle     = new Color(0.84f, 0.66f, 0.28f, 0.35f);
        private static readonly Color ColGoldBright      = new Color(1.00f, 0.86f, 0.45f, 1.00f);
        private static readonly Color ColGoldMuted       = new Color(0.76f, 0.65f, 0.46f, 1.00f);
        private static readonly Color ColCreamBright     = new Color(0.98f, 0.95f, 0.90f, 1.00f);
        private static readonly Color ColTextDim         = new Color(0.50f, 0.46f, 0.41f, 1.00f);
        private static readonly Color ColSellActive      = new Color(0.13f, 0.50f, 0.29f, 1.00f);
        private static readonly Color ColSellHover       = new Color(0.17f, 0.62f, 0.36f, 1.00f);
        private static readonly Color ColSellPressed     = new Color(0.09f, 0.38f, 0.22f, 1.00f);
        private static readonly Color ColSellAllActive   = new Color(0.15f, 0.56f, 0.32f, 1.00f);
        private static readonly Color ColSellDisabled    = new Color(0.16f, 0.13f, 0.11f, 0.85f);
        private static readonly Color ColCloseBtn        = new Color(0.56f, 0.18f, 0.16f, 1.00f);
        private static readonly Color ColPayoutGreen     = new Color(0.46f, 0.98f, 0.58f, 1.00f);
        private static readonly Color ColStatusOnline    = new Color(0.32f, 0.90f, 0.49f, 1.00f);
        private static readonly Color ColStatusAway      = new Color(0.90f, 0.60f, 0.22f, 1.00f);

        private Camera m_MainCam;
        private bool m_IsPlayerAtCounter = false;
        private bool m_IsTradeOpen = false;
        private bool m_AnnouncedArrivalGreeting = false;
        private int m_LastGreetClipIdx = -1;
        private int m_DisplayedBalance = 0;
        private Tween m_BalanceTween;
        private Tween m_FlashTween;
        private Tween m_BalancePopTween;
        private bool m_PrevRightPrimary = false;
        private bool m_PrevLeftPrimary = false;
        private Vector3 m_TradeBaseScale = Vector3.one * 0.00082f;
        private Vector3 m_PromptBaseScale = Vector3.one * 0.00100f;
        private int m_LastClosedFrame = -1;
        private bool m_SubscribedInventory = false;

        private static readonly Vector3 LegacyTradeLedgerPos = new Vector3(0.72f, 1.58f, 0.84f);
        private static readonly Vector3 TradeLedgerPos = new Vector3(0.24f, 1.54f, 1.04f);
        private static readonly Quaternion TradeLedgerRot = Quaternion.Euler(0f, 10f, 0f);
        private const float TradeLedgerScale = 0.00082f;

        public bool IsTradeOpen => m_IsTradeOpen;
        public bool ClosedTradeThisFrame => m_LastClosedFrame == Time.frameCount;
        public bool IsPromptVisible => m_IsPlayerAtCounter && !m_IsTradeOpen;
        public Button PromptButton => promptButton;
        public Button SellAllButton => sellAllButton;
        public Button CloseButton => closeButton;

        public Button GetRowSellButton(string tierKey)
        {
            if (rowUIs == null) return null;
            for (int i = 0; i < rowUIs.Length; i++)
                if (string.Equals(rowUIs[i].tierKey, tierKey, StringComparison.OrdinalIgnoreCase))
                    return rowUIs[i].sellButton;
            return null;
        }

        private void Awake()
        {
            if (shopNpc == null)
                shopNpc = FindFirstObjectByType<GoldBuyerNpcController>(FindObjectsInactive.Include);

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            }
            audioSource.spatialBlend = 1.0f;
            audioSource.playOnAwake = false;
            audioSource.maxDistance = 10f;

            if (promptCanvasGroup == null || tradeCanvasGroup == null)
            {
                BuildWorldSpaceUI();
            }

            EnsureCanvasConfigured(promptCanvasGroup);
            EnsureCanvasConfigured(tradeCanvasGroup);

            // Upgrade pre-serialized scenes still using the legacy clipped right-edge placement
            if (tradeCanvasGroup != null && Vector3.Distance(tradeCanvasGroup.transform.position, LegacyTradeLedgerPos) < 0.05f)
            {
                tradeCanvasGroup.transform.position = TradeLedgerPos;
                tradeCanvasGroup.transform.rotation = TradeLedgerRot;
                tradeCanvasGroup.transform.localScale = Vector3.one * TradeLedgerScale;
            }

            if (tradeCanvasGroup != null) m_TradeBaseScale = tradeCanvasGroup.transform.localScale;
            if (promptCanvasGroup != null) m_PromptBaseScale = promptCanvasGroup.transform.localScale;

            BindButtonListeners();
        }

        private void Start()
        {
            m_MainCam = Camera.main;
            SyncWorldCameras();

            SetPromptVisibleImmediate(false);
            SetTradeVisibleImmediate(false);

            TryBindInventoryEvents();
            SyncFromInventory();
            if (!m_SubscribedInventory)
            {
                StartCoroutine(DeferredInventorySync());
            }

            RefreshPromptContent();
            SyncWallPriceBoardText();
        }

        private IEnumerator DeferredInventorySync()
        {
            yield return null;
            TryBindInventoryEvents();
            SyncFromInventory();
        }

        private void TryBindInventoryEvents()
        {
            if (m_SubscribedInventory || ProspectorInventory.Instance == null) return;
            ProspectorInventory.Instance.OnInventoryUpdated += RefreshTradeRows;
            ProspectorInventory.Instance.OnMoneyChanged += HandleMoneyChanged;
            m_SubscribedInventory = true;
        }

        private void SyncFromInventory()
        {
            m_DisplayedBalance = ProspectorInventory.SessionMoney;
            UpdateBalanceDisplay(m_DisplayedBalance);
            RefreshTradeRows();
        }

        private void OnDestroy()
        {
            if (m_SubscribedInventory && ProspectorInventory.Instance != null)
            {
                ProspectorInventory.Instance.OnInventoryUpdated -= RefreshTradeRows;
                ProspectorInventory.Instance.OnMoneyChanged -= HandleMoneyChanged;
            }
            m_SubscribedInventory = false;
            m_BalanceTween?.Kill();
            m_FlashTween?.Kill();
            m_BalancePopTween?.Kill();
            if (promptCanvasGroup != null)
            {
                promptCanvasGroup.DOKill();
                promptCanvasGroup.transform.DOKill();
            }
            if (tradeCanvasGroup != null)
            {
                tradeCanvasGroup.DOKill();
                tradeCanvasGroup.transform.DOKill();
            }
        }

        private void Update()
        {
            if (ProspectorJourney.UI.PauseMenuController.IsGamePaused) return;
            var mainCam = Camera.main;
            if (mainCam != null && m_MainCam != mainCam)
            {
                m_MainCam = mainCam;
                SyncWorldCameras();
            }
            if (m_MainCam == null) return;

            Vector3 anchor = counterWindowCenter != null ? counterWindowCenter.position : new Vector3(0f, 1.05f, 1.15f);
            Vector3 playerPos = m_MainCam.transform.position;
            float flatDist = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(anchor.x, anchor.z));

            if (!m_IsTradeOpen)
            {
                bool near = flatDist <= approachTriggerDistance;
                if (near != m_IsPlayerAtCounter)
                {
                    m_IsPlayerAtCounter = near;
                    RefreshPromptContent();
                    AnimateCanvasGroup(promptCanvasGroup, m_PromptBaseScale, near, 0.16f);
                }

                if (m_IsPlayerAtCounter)
                {
                    RefreshPromptContent();
                    CheckQuickOpenInput();
                }
            }
            else
            {
                var kb = Keyboard.current;
                if (flatDist > autoCloseDistance || (kb != null && kb.escapeKey.wasPressedThisFrame))
                {
                    CloseTradeMenu();
                    return;
                }

                if (!m_AnnouncedArrivalGreeting && shopNpc != null && shopNpc.IsServingAtWindow)
                {
                    m_AnnouncedArrivalGreeting = true;
                    SetDefaultGreetingDialogue();
                }

                if (shopNpc != null && !shopNpc.IsPresentInScene)
                {
                    CloseTradeMenu();
                }
            }
        }

        private void CheckQuickOpenInput()
        {
            if (shopNpc != null && !shopNpc.IsPresentInScene) return;

            var kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                OpenTradeMenu();
                return;
            }

            var rightDev = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (rightDev.isValid && rightDev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool rPri))
            {
                if (rPri && !m_PrevRightPrimary) { m_PrevRightPrimary = rPri; OpenTradeMenu(); return; }
                m_PrevRightPrimary = rPri;
            }

            var leftDev = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (leftDev.isValid && leftDev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool lPri))
            {
                if (lPri && !m_PrevLeftPrimary) { m_PrevLeftPrimary = lPri; OpenTradeMenu(); return; }
                m_PrevLeftPrimary = lPri;
            }
        }

        public void OpenTradeMenu()
        {
            if (m_IsTradeOpen) return;
            if (shopNpc != null && !shopNpc.IsPresentInScene)
            {
                RefreshPromptContent();
                return;
            }

            m_IsTradeOpen = true;
            AnimateCanvasGroup(promptCanvasGroup, m_PromptBaseScale, false, 0.12f);

            if (shopNpc != null)
            {
                Vector3 standPos = npcServiceStandPoint != null ? npcServiceStandPoint.position : new Vector3(0.00f, 0.00f, 2.20f);
                Transform headTr = m_MainCam != null ? m_MainCam.transform : null;
                shopNpc.SummonToCounterWindow(headTr, standPos);
                m_AnnouncedArrivalGreeting = shopNpc.IsServingAtWindow;
            }
            else
            {
                m_AnnouncedArrivalGreeting = true;
            }

            m_DisplayedBalance = ProspectorInventory.SessionMoney;
            UpdateBalanceDisplay(m_DisplayedBalance);
            RefreshTradeRows();

            if (m_AnnouncedArrivalGreeting)
                SetDefaultGreetingDialogue();
            else
                CinematicSubtitleHUD.Show("Gold Buyer", "One moment, stepping right up to the counter...", 2.5f);

            if (payoutFlashText != null) payoutFlashText.text = "";

            AnimateCanvasGroup(tradeCanvasGroup, m_TradeBaseScale, true, 0.20f);
            PlaySfx(uiClickClip, 1.0f);
            SendHapticPulse(0.22f, 0.05f);
        }

        public void CloseTradeMenu()
        {
            if (!m_IsTradeOpen) return;

            m_IsTradeOpen = false;
            m_LastClosedFrame = Time.frameCount;
            AnimateCanvasGroup(tradeCanvasGroup, m_TradeBaseScale, false, 0.15f);

            if (shopNpc != null)
            {
                if (shopNpc.IsPresentInScene && farewellClip != null)
                {
                    shopNpc.PlayVoiceClip(farewellClip, "Take care out there. Come back anytime.");
                }
                shopNpc.ReleaseFromCounterWindow();
            }

            PlaySfx(uiCloseClip != null ? uiCloseClip : uiClickClip, 0.85f);

            if (m_MainCam != null)
            {
                Vector3 anchor = counterWindowCenter != null ? counterWindowCenter.position : new Vector3(0f, 1.05f, 1.15f);
                float d = Vector2.Distance(new Vector2(m_MainCam.transform.position.x, m_MainCam.transform.position.z), new Vector2(anchor.x, anchor.z));
                m_IsPlayerAtCounter = d <= approachTriggerDistance;
                if (m_IsPlayerAtCounter)
                {
                    RefreshPromptContent();
                    AnimateCanvasGroup(promptCanvasGroup, m_PromptBaseScale, true, 0.16f);
                }
            }
        }

        public void SellSingleTier(string tierKey)
        {
            var inv = ProspectorInventory.Instance;
            if (inv == null) return;

            int unitPrice = GetUnitPrice(tierKey);
            int payout = inv.SellMaterialTier(tierKey, unitPrice, out int soldCount);
            if (payout <= 0) return;

            bool isBigSale = (payout >= bigSalePayoutThreshold)
                || string.Equals(tierKey, "GOLD_XL", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tierKey, "GOLD_L", StringComparison.OrdinalIgnoreCase);

            string merchantLine = isBigSale
                ? "Now that's a real strike! Pure gold like this deserves my highest rate. Well earned."
                : "Pleasure doing business with you. Your cash is all settled.";

            ShowSaleFeedback(payout, merchantLine, isBulk: false, isBigSale: isBigSale);
            RefreshTradeRows();
        }

        public void SellAllOres()
        {
            var inv = ProspectorInventory.Instance;
            if (inv == null) return;

            int totalPayout = 0;
            bool includedHighGold = false;
            for (int i = 0; i < oreCatalog.Length; i++)
            {
                int payout = inv.SellMaterialTier(oreCatalog[i].tierKey, oreCatalog[i].unitPrice, out int count);
                if (count > 0 && (string.Equals(oreCatalog[i].tierKey, "GOLD_XL", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(oreCatalog[i].tierKey, "GOLD_L", StringComparison.OrdinalIgnoreCase)))
                {
                    includedHighGold = true;
                }
                totalPayout += payout;
            }

            if (totalPayout <= 0) return;

            bool isBigSale = (totalPayout >= bigSalePayoutThreshold) || includedHighGold;
            string merchantLine = isBigSale
                ? "Now that's a real strike! Pure gold like this deserves my highest rate. Well earned."
                : "Pleasure doing business with you. Your cash is all settled.";

            ShowSaleFeedback(totalPayout, merchantLine, isBulk: true, isBigSale: isBigSale);
            RefreshTradeRows();
        }

        private void ShowSaleFeedback(int payout, string merchantLine, bool isBulk, bool isBigSale)
        {
            m_AnnouncedArrivalGreeting = true;

            AudioClip saleVoice = (isBigSale && sellBigClip != null) ? sellBigClip : sellNormalClip;
            PlayNpcVoice(saleVoice, merchantLine);

            if (balanceCardRect != null)
            {
                m_BalancePopTween?.Kill();
                balanceCardRect.localScale = Vector3.one;
                m_BalancePopTween = DOTween.Sequence()
                    .Append(balanceCardRect.DOScale(1.07f, 0.12f).SetEase(Ease.OutBack))
                    .Append(balanceCardRect.DOScale(1.00f, 0.14f).SetEase(Ease.OutQuad))
                    .SetLink(balanceCardRect.gameObject);
            }

            if (payoutFlashText != null)
            {
                m_FlashTween?.Kill();
                payoutFlashText.text = $"+${payout:N0}";
                payoutFlashText.color = ColPayoutGreen;
                payoutFlashText.transform.localScale = Vector3.one * 0.80f;
                m_FlashTween = DOTween.Sequence()
                    .Append(payoutFlashText.transform.DOScale(1.12f, 0.14f).SetEase(Ease.OutBack))
                    .Append(payoutFlashText.transform.DOScale(1.00f, 0.10f))
                    .AppendInterval(1.8f)
                    .AppendCallback(() => { if (payoutFlashText != null) payoutFlashText.text = ""; })
                    .SetLink(payoutFlashText.gameObject);
            }

            if (isBulk)
                StartCoroutine(PlayBulkCoinChime());
            else
                PlaySfx(sellCoinClip != null ? sellCoinClip : uiClickClip, 1.18f);

            SendHapticPulse(isBulk ? 0.45f : 0.30f, isBulk ? 0.11f : 0.07f);
        }

        private IEnumerator PlayBulkCoinChime()
        {
            AudioClip clip = sellCoinClip != null ? sellCoinClip : uiClickClip;
            PlaySfx(clip, 1.05f);
            yield return new WaitForSeconds(0.11f);
            PlaySfx(clip, 1.32f);
        }

        private void HandleMoneyChanged(int newBalance)
        {
            m_BalanceTween?.Kill();
            int startVal = m_DisplayedBalance;
            m_BalanceTween = DOVirtual.Int(startVal, newBalance, 0.42f, val =>
            {
                m_DisplayedBalance = val;
                UpdateBalanceDisplay(val);
            }).SetEase(Ease.OutCubic).SetLink(gameObject);
        }

        private void UpdateBalanceDisplay(int balance)
        {
            if (balanceText != null)
                balanceText.text = $"${balance:N0}";
        }

        private void SetDefaultGreetingDialogue()
        {
            int total = ProspectorInventory.Instance != null ? ProspectorInventory.Instance.TotalMaterialsCollected : 0;
            if (total > 0)
            {
                int idx = 0;
                AudioClip chosen = null;
                if (shopGreetClips != null && shopGreetClips.Length > 0)
                {
                    idx = shopGreetClips.Length > 1
                        ? (m_LastGreetClipIdx + 1) % shopGreetClips.Length
                        : 0;
                    m_LastGreetClipIdx = idx;
                    chosen = shopGreetClips[idx];
                }

                string line = idx == 1
                    ? "Right on time! Gold, silver, nickel, or copper — put it on the scale and I'll pay top dollar."
                    : "Welcome in! Let's see what you pulled from the river today.";

                PlayNpcVoice(chosen, line);
            }
            else
            {
                PlayNpcVoice(emptyBagClip, "Looks like your pouch is empty, friend. Head down to the river and bring back whatever shines.");
            }
        }

        private void PlayNpcVoice(AudioClip clip, string subtitleLine)
        {
            if (clip != null && shopNpc != null)
            {
                shopNpc.PlayVoiceClip(clip, subtitleLine);
                return;
            }

            if (clip != null && audioSource != null)
            {
                audioSource.pitch = 1f;
                audioSource.PlayOneShot(clip, 1f);
            }
            if (!string.IsNullOrWhiteSpace(subtitleLine))
            {
                float dur = clip != null ? clip.length + 0.45f : 3.5f;
                CinematicSubtitleHUD.Show("Gold Buyer", subtitleLine, dur);
            }
        }

        public void RefreshTradeRows()
        {
            if (rowUIs == null || oreCatalog == null) return;
            var inv = ProspectorInventory.Instance;

            int grandTotal = 0;
            int grandCount = 0;

            for (int i = 0; i < rowUIs.Length && i < oreCatalog.Length; i++)
            {
                var entry = oreCatalog[i];
                var row = rowUIs[i];
                int qty = inv != null ? inv.GetTierCount(entry.tierKey) : 0;
                int sub = qty * entry.unitPrice;
                bool owned = qty > 0;
                grandTotal += sub;
                grandCount += qty;

                if (row.rowBg != null)
                    row.rowBg.color = owned ? ColRowOwnedBg : ColRowEmptyBg;

                if (row.accentBar != null)
                {
                    Color ac = entry.swatchColor;
                    ac.a = owned ? 0.95f : 0.14f;
                    row.accentBar.color = ac;
                }

                if (row.badgeBg != null)
                {
                    Color bc = entry.swatchColor;
                    bc.a = owned ? 1.00f : 0.30f;
                    row.badgeBg.color = bc;
                }

                if (row.badgeText != null)
                    row.badgeText.color = owned ? new Color(0.10f, 0.08f, 0.05f, 1f) : new Color(0.70f, 0.66f, 0.60f, 0.65f);

                if (row.nameText != null)
                    row.nameText.color = owned ? ColCreamBright : ColTextDim;

                if (row.unitRateText != null)
                    row.unitRateText.color = owned ? ColGoldMuted : new Color(0.42f, 0.38f, 0.34f, 0.85f);

                if (row.qtyPillBg != null)
                    row.qtyPillBg.color = owned ? ColQtyOwnedBg : ColQtyEmptyBg;

                if (row.qtyText != null)
                {
                    row.qtyText.text = $"x{qty}";
                    row.qtyText.color = owned ? ColGoldBright : ColTextDim;
                }

                if (row.subtotalText != null)
                {
                    row.subtotalText.text = owned ? $"${sub:N0}" : "$0";
                    row.subtotalText.color = owned ? ColGoldBright : ColTextDim;
                }

                if (row.sellButton != null)
                    row.sellButton.interactable = owned;

                if (row.sellButtonBg != null)
                    row.sellButtonBg.color = owned ? ColSellActive : ColSellDisabled;

                if (row.sellButtonLabel != null)
                {
                    row.sellButtonLabel.text = owned ? (qty > 1 ? $"SELL x{qty}" : "SELL") : "EMPTY";
                    row.sellButtonLabel.color = owned ? Color.white : ColTextDim;
                }
            }

            if (totalPreviewText != null)
                totalPreviewText.text = $"${grandTotal:N0}";

            if (totalCountText != null)
            {
                totalCountText.text = grandCount > 0
                    ? $"{grandCount} {(grandCount == 1 ? "item" : "items")} ready in pouch"
                    : "Pan for gold & ore at the village river";
                totalCountText.color = grandCount > 0 ? ColCreamBright : ColGoldMuted;
            }

            if (sellAllButton != null)
                sellAllButton.interactable = grandTotal > 0;

            if (sellAllButtonBg != null)
                sellAllButtonBg.color = grandTotal > 0 ? ColSellAllActive : ColSellDisabled;

            if (sellAllButtonText != null)
            {
                sellAllButtonText.text = grandTotal > 0 ? $"SELL ALL  (${grandTotal:N0})" : "POUCH EMPTY";
                sellAllButtonText.color = grandTotal > 0 ? Color.white : ColTextDim;
            }
        }

        private void RefreshPromptContent()
        {
            bool npcInside = shopNpc == null || shopNpc.IsPresentInScene;
            if (promptButton != null) promptButton.interactable = npcInside;

            if (promptStatusDot != null)
            {
                Color dot = npcInside ? ColStatusOnline : ColStatusAway;
                if (npcInside)
                {
                    float pulse = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 3.5f);
                    dot.a = pulse;
                }
                promptStatusDot.color = dot;
            }

            if (promptTitleText != null)
            {
                promptTitleText.text = npcInside ? "TALK & SELL GOLD" : "GOLD BUYER AWAY";
                promptTitleText.color = npcInside ? ColGoldBright : ColTextDim;
            }

            if (promptSubText != null)
            {
                promptSubText.text = npcInside
                    ? "Point & Click   •   [E]   •   VR [A]"
                    : "Currently roaming out in the village";
                promptSubText.color = npcInside ? ColCreamBright : ColTextDim;
            }
        }

        private void SyncWallPriceBoardText()
        {
            var priceBoard = GameObject.Find("GoldBuyer_PriceBoard");
            if (priceBoard == null) return;
            var tmp = priceBoard.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp == null) return;

            tmp.text = "<color=#FFD54F><b>ASSAY BUY RATES</b></color>\n" +
                       "<size=50%><color=#C8B89A>──────────────────────</color>\n" +
                       $"<color=#FFD700>GOLD S / M / L / XL</color>  ${GetUnitPrice("GOLD_S")} / ${GetUnitPrice("GOLD_M")} / ${GetUnitPrice("GOLD_L")} / ${GetUnitPrice("GOLD_XL")}\n" +
                       $"<color=#DCE6F2>SILVER ORE</color>           ${GetUnitPrice("SILVER")} / unit\n" +
                       $"<color=#B8C4C0>NICKEL ORE</color>           ${GetUnitPrice("NICKEL")} / unit\n" +
                       $"<color=#E09058>COPPER ORE</color>           ${GetUnitPrice("COPPER")} / unit</size>";
        }

        private int GetUnitPrice(string key)
        {
            for (int i = 0; i < oreCatalog.Length; i++)
                if (string.Equals(oreCatalog[i].tierKey, key, StringComparison.OrdinalIgnoreCase))
                    return oreCatalog[i].unitPrice;
            return 0;
        }

        private void BindButtonListeners()
        {
            if (promptButton != null)
            {
                promptButton.onClick.RemoveAllListeners();
                promptButton.onClick.AddListener(OpenTradeMenu);
            }
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(CloseTradeMenu);
            }
            if (sellAllButton != null)
            {
                sellAllButton.onClick.RemoveAllListeners();
                sellAllButton.onClick.AddListener(SellAllOres);
            }
            if (rowUIs != null)
            {
                for (int i = 0; i < rowUIs.Length; i++)
                {
                    if (rowUIs[i].sellButton == null) continue;
                    string capturedKey = rowUIs[i].tierKey;
                    rowUIs[i].sellButton.onClick.RemoveAllListeners();
                    rowUIs[i].sellButton.onClick.AddListener(() => SellSingleTier(capturedKey));
                }
            }
        }

        private void AnimateCanvasGroup(CanvasGroup cg, Vector3 baseScale, bool show, float duration)
        {
            if (cg == null) return;
            cg.DOKill();
            cg.transform.DOKill();

            if (show)
            {
                cg.gameObject.SetActive(true);
                cg.interactable = true;
                cg.blocksRaycasts = true;
                cg.alpha = 0f;
                cg.transform.localScale = baseScale * 0.94f;
                cg.DOFade(1f, duration).SetEase(Ease.OutQuad).SetLink(cg.gameObject);
                cg.transform.DOScale(baseScale, duration).SetEase(Ease.OutBack).SetLink(cg.gameObject);
            }
            else
            {
                cg.interactable = false;
                cg.blocksRaycasts = false;
                cg.DOFade(0f, duration).SetEase(Ease.InQuad).SetLink(cg.gameObject).OnComplete(() =>
                {
                    if (cg != null && cg.alpha <= 0.01f) cg.gameObject.SetActive(false);
                });
            }
        }

        private void SetPromptVisibleImmediate(bool visible)
        {
            if (promptCanvasGroup == null) return;
            promptCanvasGroup.alpha = visible ? 1f : 0f;
            promptCanvasGroup.interactable = visible;
            promptCanvasGroup.blocksRaycasts = visible;
            promptCanvasGroup.gameObject.SetActive(visible);
        }

        private void SetTradeVisibleImmediate(bool visible)
        {
            if (tradeCanvasGroup == null) return;
            tradeCanvasGroup.alpha = visible ? 1f : 0f;
            tradeCanvasGroup.interactable = visible;
            tradeCanvasGroup.blocksRaycasts = visible;
            tradeCanvasGroup.gameObject.SetActive(visible);
        }

        private void PlaySfx(AudioClip clip, float pitch)
        {
            if (audioSource == null || clip == null) return;
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, 0.9f);
        }

        private void SendHapticPulse(float amplitude, float duration)
        {
            SendHandHaptic(XRNode.RightHand, amplitude, duration);
            SendHandHaptic(XRNode.LeftHand, amplitude * 0.7f, duration);
        }

        private void SendHandHaptic(XRNode node, float amplitude, float duration)
        {
            var dev = InputDevices.GetDeviceAtXRNode(node);
            if (dev.isValid && dev.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
            {
                dev.SendHapticImpulse(0, amplitude, duration);
            }
        }

        // =========================================================================
        // WORLD-SPACE FRONTIER ASSAY LEDGER UI BUILDER (Edit Mode & Runtime)
        // =========================================================================
        public void BuildWorldSpaceUI()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i);
                if (c.name == "Counter_Prompt_Canvas" || c.name == "Trade_Ledger_Canvas")
                {
                    if (Application.isPlaying) Destroy(c.gameObject);
                    else DestroyImmediate(c.gameObject);
                }
            }

            EnsureDefaultCatalogMetadata();

            // ---------------------------------------------------------------------
            // 1. FLOATING COUNTER PROMPT PILL (centered cleanly above open counter, clears VR hands)
            // ---------------------------------------------------------------------
            var promptGo = CreateWorldCanvas("Counter_Prompt_Canvas",
                new Vector3(0.00f, 1.46f, 0.90f), Quaternion.identity,
                new Vector2(560f, 144f), 0.00100f, 30, out promptCanvasGroup);

            var promptCard = AddStyledPanel("Prompt_Card", promptGo.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                ColCardBg, cardSprite, sliced: true, raycast: true);
            promptButton = promptCard.AddComponent<Button>();
            ConfigureButtonColors(promptButton, ColCardBg, new Color(0.17f, 0.13f, 0.09f, 0.98f), new Color(0.24f, 0.18f, 0.12f, 1f));
            promptCard.AddComponent<AssayButtonTactile>();

            AddStyledPanel("Prompt_BrassFrame", promptCard.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                ColBrassFrame, frameSprite, sliced: true, raycast: false);

            var dotGo = AddStyledPanel("Status_Dot", promptCard.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, -13f), new Vector2(56f, 13f),
                ColStatusOnline, badgeSprite, sliced: false, raycast: false);
            promptStatusDot = dotGo.GetComponent<Image>();

            promptTitleText = AddTMP("PromptTitle", promptCard.transform,
                new Vector2(0f, 0.45f), new Vector2(1f, 0.92f), new Vector2(74f, 0f), new Vector2(-24f, -2f),
                "TALK & SELL GOLD", 33f, FontStyles.Bold, ColGoldBright, TextAlignmentOptions.MidlineLeft, displayFont);

            promptSubText = AddTMP("PromptSub", promptCard.transform,
                new Vector2(0f, 0.08f), new Vector2(1f, 0.48f), new Vector2(74f, 2f), new Vector2(-24f, 0f),
                "Point & Click   •   [E]   •   VR [A]", 21f, FontStyles.Bold, ColCreamBright, TextAlignmentOptions.MidlineLeft, uiFont);

            // ---------------------------------------------------------------------
            // 2. FRONTIER ASSAY & BULLION EXCHANGE LEDGER (centered near counter window, clears hands & viewport edges)
            // ---------------------------------------------------------------------
            var tradeGo = CreateWorldCanvas("Trade_Ledger_Canvas",
                TradeLedgerPos, TradeLedgerRot,
                new Vector2(1060f, 772f), TradeLedgerScale, 40, out tradeCanvasGroup);

            var mainCard = AddStyledPanel("Ledger_Card", tradeGo.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                ColCardBg, cardSprite, sliced: true, raycast: true);

            // Header Dock (Top 106px)
            var header = AddStyledPanel("Header_Dock", mainCard.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(10f, -106f), new Vector2(-10f, -10f),
                ColHeaderBg, pillSprite, sliced: true, raycast: false);

            AddTMP("ShopTitle", header.transform,
                new Vector2(0f, 0.42f), new Vector2(0.55f, 0.96f), new Vector2(24f, 0f), Vector2.zero,
                "GOLD BUYER", 36f, FontStyles.Bold, ColGoldBright, TextAlignmentOptions.MidlineLeft, displayFont);

            AddTMP("ShopSubtitle", header.transform,
                new Vector2(0f, 0.06f), new Vector2(0.55f, 0.44f), new Vector2(26f, 0f), Vector2.zero,
                "ASSAY OFFICE & BULLION EXCHANGE", 17f, FontStyles.Bold, ColGoldMuted, TextAlignmentOptions.MidlineLeft, uiFont);

            // Cash Balance Pill Card
            var balCard = AddStyledPanel("Balance_Card", header.transform,
                new Vector2(0.54f, 0.12f), new Vector2(0.89f, 0.88f), Vector2.zero, Vector2.zero,
                ColBalanceCardBg, pillSprite, sliced: true, raycast: false);
            balanceCardRect = balCard.GetComponent<RectTransform>();
            AddStyledPanel("Balance_Frame", balCard.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                ColBrassSubtle, frameSprite, sliced: true, raycast: false);

            AddTMP("BalanceLabel", balCard.transform,
                new Vector2(0f, 0.56f), new Vector2(1f, 0.96f), new Vector2(16f, 0f), new Vector2(-16f, 0f),
                "CASH BALANCE", 16f, FontStyles.Bold, ColGoldMuted, TextAlignmentOptions.MidlineRight, uiFont);

            balanceText = AddTMP("BalanceAmount", balCard.transform,
                new Vector2(0f, 0.04f), new Vector2(1f, 0.62f), new Vector2(16f, 0f), new Vector2(-16f, 0f),
                "$0", 34f, FontStyles.Bold, ColCreamBright, TextAlignmentOptions.MidlineRight, numberFont);

            // Sleek Close Button (Top-Right Square Pill)
            var closeBtnGo = AddStyledPanel("Close_Button", header.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-84f, -31f), new Vector2(-18f, 31f),
                ColCloseBtn, pillSprite, sliced: true, raycast: true);
            closeButton = closeBtnGo.AddComponent<Button>();
            ConfigureButtonColors(closeButton, ColCloseBtn, new Color(0.74f, 0.25f, 0.22f, 1f), new Color(0.42f, 0.13f, 0.12f, 1f));
            closeBtnGo.AddComponent<AssayButtonTactile>();
            AddTMP("CloseLabel", closeBtnGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "X", 28f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, uiFont);

            // Column Header Strip (Y: -114 to -144)
            var colHeader = new GameObject("Column_Headers", typeof(RectTransform));
            colHeader.transform.SetParent(mainCard.transform, false);
            var chRt = colHeader.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0f, 1f); chRt.anchorMax = new Vector2(1f, 1f);
            chRt.offsetMin = new Vector2(24f, -144f); chRt.offsetMax = new Vector2(-24f, -114f);

            AddTMP("ColMetal", colHeader.transform, new Vector2(0.02f, 0f), new Vector2(0.47f, 1f), Vector2.zero, Vector2.zero, "METAL & RATE", 17f, FontStyles.Bold, ColGoldMuted, TextAlignmentOptions.MidlineLeft, uiFont);
            AddTMP("ColQty",   colHeader.transform, new Vector2(0.48f, 0f), new Vector2(0.60f, 1f), Vector2.zero, Vector2.zero, "IN POUCH",     17f, FontStyles.Bold, ColGoldMuted, TextAlignmentOptions.Center, uiFont);
            AddTMP("ColValue", colHeader.transform, new Vector2(0.61f, 0f), new Vector2(0.79f, 1f), Vector2.zero, Vector2.zero, "VALUE",        17f, FontStyles.Bold, ColGoldMuted, TextAlignmentOptions.MidlineRight, uiFont);
            AddTMP("ColAct",   colHeader.transform, new Vector2(0.81f, 0f), new Vector2(1.00f, 1f), Vector2.zero, Vector2.zero, "ACTION",       17f, FontStyles.Bold, ColGoldMuted, TextAlignmentOptions.Center, uiFont);

            // 7 Rounded Metal Tier Cards (Y: -148 down to -644; each 64px + 8px gap)
            rowUIs = new RowUI[oreCatalog.Length];
            float rowTop = -148f;
            float rowHeight = 64f;
            float rowGap = 8f;

            for (int i = 0; i < oreCatalog.Length; i++)
            {
                var entry = oreCatalog[i];
                float yMax = rowTop - i * (rowHeight + rowGap);
                float yMin = yMax - rowHeight;

                var rowGo = AddStyledPanel($"Row_{entry.tierKey}", mainCard.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, yMin), new Vector2(-20f, yMax),
                    ColRowEmptyBg, pillSprite, sliced: true, raycast: false);
                var rowBg = rowGo.GetComponent<Image>();

                // Left metallic grade indicator strip
                var accentGo = AddStyledPanel("Accent_Bar", rowGo.transform,
                    new Vector2(0f, 0.16f), new Vector2(0f, 0.84f), new Vector2(8f, 0f), new Vector2(14f, 0f),
                    entry.swatchColor, pillSprite, sliced: true, raycast: false);
                var accentBar = accentGo.GetComponent<Image>();

                // Circular Metallic Medallion Badge (46x46)
                var badgeGo = AddStyledPanel("Grade_Badge", rowGo.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, -23f), new Vector2(70f, 23f),
                    entry.swatchColor, badgeSprite, sliced: false, raycast: false);
                var badgeBg = badgeGo.GetComponent<Image>();
                var badgeTxt = AddTMP("Code", badgeGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    entry.badgeCode, 20f, FontStyles.Bold, new Color(0.10f, 0.08f, 0.05f, 1f), TextAlignmentOptions.Center, numberFont);

                // Stacked Metal Name + Unit Price
                var nameTmp = AddTMP("Name", rowGo.transform,
                    new Vector2(0.085f, 0.46f), new Vector2(0.47f, 0.96f), Vector2.zero, Vector2.zero,
                    entry.displayName, 25f, FontStyles.Bold, ColCreamBright, TextAlignmentOptions.MidlineLeft, uiFont);

                var rateTmp = AddTMP("UnitRate", rowGo.transform,
                    new Vector2(0.085f, 0.06f), new Vector2(0.47f, 0.48f), Vector2.zero, Vector2.zero,
                    $"${entry.unitPrice:N0} / unit", 18f, FontStyles.Bold, ColGoldMuted, TextAlignmentOptions.MidlineLeft, uiFont);

                // Quantity Pill Badge
                var qtyPillGo = AddStyledPanel("Qty_Pill", rowGo.transform,
                    new Vector2(0.49f, 0.16f), new Vector2(0.59f, 0.84f), Vector2.zero, Vector2.zero,
                    ColQtyEmptyBg, pillSprite, sliced: true, raycast: false);
                var qtyTmp = AddTMP("Qty", qtyPillGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    "x0", 24f, FontStyles.Bold, ColTextDim, TextAlignmentOptions.Center, numberFont);

                // Subtotal Value
                var subTmp = AddTMP("Subtotal", rowGo.transform,
                    new Vector2(0.60f, 0f), new Vector2(0.79f, 1f), Vector2.zero, new Vector2(-10f, 0f),
                    "$0", 27f, FontStyles.Bold, ColTextDim, TextAlignmentOptions.MidlineRight, numberFont);

                // Row Sell Pill Button
                var sellBtnGo = AddStyledPanel("SellBtn", rowGo.transform,
                    new Vector2(0.81f, 0.13f), new Vector2(0.985f, 0.87f), Vector2.zero, Vector2.zero,
                    ColSellDisabled, pillSprite, sliced: true, raycast: true);
                var sellBtn = sellBtnGo.AddComponent<Button>();
                ConfigureButtonColors(sellBtn, ColSellActive, ColSellHover, ColSellPressed);
                sellBtnGo.AddComponent<AssayButtonTactile>();
                var sellLbl = AddTMP("Label", sellBtnGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    "EMPTY", 21f, FontStyles.Bold, ColTextDim, TextAlignmentOptions.Center, uiFont);

                rowUIs[i] = new RowUI
                {
                    tierKey = entry.tierKey,
                    swatchColor = entry.swatchColor,
                    rowBg = rowBg,
                    accentBar = accentBar,
                    badgeBg = badgeBg,
                    badgeText = badgeTxt,
                    nameText = nameTmp,
                    unitRateText = rateTmp,
                    qtyPillBg = qtyPillGo.GetComponent<Image>(),
                    qtyText = qtyTmp,
                    subtotalText = subTmp,
                    sellButton = sellBtn,
                    sellButtonBg = sellBtnGo.GetComponent<Image>(),
                    sellButtonLabel = sellLbl
                };
            }

            // Action Footer Dock (Bottom 108px)
            var footer = AddStyledPanel("Footer_Dock", mainCard.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(10f, 10f), new Vector2(-10f, 118f),
                ColFooterBg, pillSprite, sliced: true, raycast: false);

            AddTMP("PouchLabel", footer.transform,
                new Vector2(0f, 0.70f), new Vector2(0.52f, 0.96f), new Vector2(24f, 0f), Vector2.zero,
                "TOTAL POUCH VALUE", 16f, FontStyles.Bold, ColGoldMuted, TextAlignmentOptions.MidlineLeft, uiFont);

            totalPreviewText = AddTMP("TotalPreview", footer.transform,
                new Vector2(0f, 0.30f), new Vector2(0.52f, 0.74f), new Vector2(24f, 0f), Vector2.zero,
                "$0", 36f, FontStyles.Bold, ColGoldBright, TextAlignmentOptions.MidlineLeft, numberFont);

            totalCountText = AddTMP("TotalCount", footer.transform,
                new Vector2(0f, 0.04f), new Vector2(0.52f, 0.34f), new Vector2(24f, 0f), Vector2.zero,
                "Pan for gold & ore at the village river", 18f, FontStyles.Bold, ColGoldMuted, TextAlignmentOptions.MidlineLeft, uiFont);

            payoutFlashText = AddTMP("PayoutFlash", footer.transform,
                new Vector2(0.52f, 0f), new Vector2(0.68f, 1f), Vector2.zero, Vector2.zero,
                "", 32f, FontStyles.Bold, ColPayoutGreen, TextAlignmentOptions.Center, numberFont);

            // Primary SELL ALL Pill CTA
            var sellAllGo = AddStyledPanel("SellAll_Button", footer.transform,
                new Vector2(0.68f, 0.14f), new Vector2(0.98f, 0.86f), Vector2.zero, Vector2.zero,
                ColSellDisabled, pillSprite, sliced: true, raycast: true);
            sellAllButton = sellAllGo.AddComponent<Button>();
            ConfigureButtonColors(sellAllButton, ColSellAllActive, ColSellHover, ColSellPressed);
            sellAllGo.AddComponent<AssayButtonTactile>();
            sellAllButtonBg = sellAllGo.GetComponent<Image>();
            sellAllButtonText = AddTMP("SellAllLabel", sellAllGo.transform, Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f),
                "POUCH EMPTY", 25f, FontStyles.Bold, ColTextDim, TextAlignmentOptions.Center, uiFont);

            // Outer Double-Pinstripe Brass Frame overlaid cleanly around the entire ledger card
            AddStyledPanel("Outer_Brass_Frame", mainCard.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                ColBrassFrame, frameSprite, sliced: true, raycast: false);

            SyncWallPriceBoardText();
        }

        private void EnsureDefaultCatalogMetadata()
        {
            if (oreCatalog == null) return;
            for (int i = 0; i < oreCatalog.Length; i++)
            {
                string key = (oreCatalog[i].tierKey ?? "").Trim().ToUpperInvariant();
                if (key == "GOLD_XL") { oreCatalog[i].displayName = "Gold Nugget (XL)"; oreCatalog[i].badgeCode = "XL"; }
                else if (key == "GOLD_L") { oreCatalog[i].displayName = "Gold Nugget (L)"; oreCatalog[i].badgeCode = "L"; }
                else if (key == "GOLD_M") { oreCatalog[i].displayName = "Gold Nugget (M)"; oreCatalog[i].badgeCode = "M"; }
                else if (key == "GOLD_S") { oreCatalog[i].displayName = "Gold Nugget (S)"; oreCatalog[i].badgeCode = "S"; }
                else if (key == "SILVER") { oreCatalog[i].displayName = "Silver Ore"; oreCatalog[i].badgeCode = "Ag"; }
                else if (key == "NICKEL") { oreCatalog[i].displayName = "Nickel Ore"; oreCatalog[i].badgeCode = "Ni"; }
                else if (key == "COPPER") { oreCatalog[i].displayName = "Copper Ore"; oreCatalog[i].badgeCode = "Cu"; }
            }
        }

        private GameObject CreateWorldCanvas(string name, Vector3 pos, Quaternion rot, Vector2 sizeDelta, float scale, int sortOrder, out CanvasGroup cg)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.rotation = rot;

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = sizeDelta;
            rt.localScale = Vector3.one * scale;

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = sortOrder;
            canvas.worldCamera = Camera.main;

            if (go.GetComponent<GraphicRaycaster>() == null)
                go.AddComponent<GraphicRaycaster>();

            var raycaster = go.AddComponent<TrackedDeviceGraphicRaycaster>();
            raycaster.checkFor3DOcclusion = true;

            cg = go.AddComponent<CanvasGroup>();
            return go;
        }

        private void EnsureCanvasConfigured(CanvasGroup cg)
        {
            if (cg == null) return;
            var go = cg.gameObject;
            var canvas = go.GetComponent<Canvas>();
            if (canvas != null && canvas.worldCamera == null)
                canvas.worldCamera = m_MainCam != null ? m_MainCam : Camera.main;
            if (go.GetComponent<GraphicRaycaster>() == null)
                go.AddComponent<GraphicRaycaster>();
        }

        private void SyncWorldCameras()
        {
            if (m_MainCam == null) return;
            if (promptCanvasGroup != null)
            {
                var c = promptCanvasGroup.GetComponent<Canvas>();
                if (c != null) c.worldCamera = m_MainCam;
            }
            if (tradeCanvasGroup != null)
            {
                var c = tradeCanvasGroup.GetComponent<Canvas>();
                if (c != null) c.worldCamera = m_MainCam;
            }
        }

        private GameObject AddStyledPanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color, Sprite sprite, bool sliced, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
                img.preserveAspect = !sliced;
            }
            return go;
        }

        private TextMeshProUGUI AddTMP(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
            string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions align, TMP_FontAsset preferredFont)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset f = preferredFont != null ? preferredFont : (uiFont != null ? uiFont : TMP_Settings.defaultFontAsset);
            if (f != null) tmp.font = f;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            return tmp;
        }

        private void ConfigureButtonColors(Button btn, Color normal, Color highlighted, Color pressed)
        {
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.14f, 1.14f, 1.14f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.85f, 0.85f, 0.85f, 0.85f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
        }
    }
}
