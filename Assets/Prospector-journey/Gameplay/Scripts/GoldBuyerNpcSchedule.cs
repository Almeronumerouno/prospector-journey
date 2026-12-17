using UnityEngine;

namespace ProspectorJourney.Gameplay
{
    public enum GoldBuyerState
    {
        RoamingVillage,
        ReturningHome,
        InsideShop
    }

    /// <summary>
    /// Shared cross-scene schedule state for the Gold Buyer NPC between Village and GoldBuyerRoom.
    /// Keeps Village roaming, returning home to the shop door, and behind-the-bars shop presence synchronized.
    /// </summary>
    public static class GoldBuyerNpcSchedule
    {
        public static GoldBuyerState CurrentState { get; private set; } = GoldBuyerState.RoamingVillage;
        public static bool HasVisitedVillage { get; private set; } = false;
        public static float StateTimer { get; private set; } = 0f;

        // Default cycle timings (seconds)
        public static float VillageRoamDuration = 28f;
        public static float ShopStayDuration = 45f;
        public static float BackgroundReturnDuration = 8f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainReload()
        {
            CurrentState = GoldBuyerState.RoamingVillage;
            HasVisitedVillage = false;
            StateTimer = 0f;
        }

        public static void NotifyEnteredVillage()
        {
            if (!HasVisitedVillage)
            {
                HasVisitedVillage = true;
                CurrentState = GoldBuyerState.RoamingVillage;
                StateTimer = VillageRoamDuration;
            }
        }

        public static void NotifyEnteredShopScene()
        {
            // If launching GoldBuyerRoom directly in Editor without visiting Village first,
            // spawn the merchant directly inside the shop behind the counter.
            if (!HasVisitedVillage)
            {
                CurrentState = GoldBuyerState.InsideShop;
                StateTimer = ShopStayDuration;
            }
        }

        public static void BeginReturningHome()
        {
            if (CurrentState == GoldBuyerState.InsideShop) return;
            CurrentState = GoldBuyerState.ReturningHome;
            StateTimer = BackgroundReturnDuration;
            Debug.Log("[GoldBuyerNpcSchedule] NPC mulai berjalan kembali ke rumahnya (Toko Pembeli Emas).");
        }

        public static void MarkEnteredShop()
        {
            CurrentState = GoldBuyerState.InsideShop;
            StateTimer = ShopStayDuration;
            Debug.Log("[GoldBuyerNpcSchedule] NPC telah masuk ke rumahnya — kini berada di balik jeruji GoldBuyerRoom.");
        }

        public static void MarkLeftShopToVillage()
        {
            CurrentState = GoldBuyerState.RoamingVillage;
            StateTimer = VillageRoamDuration;
            Debug.Log("[GoldBuyerNpcSchedule] NPC keluar dari toko untuk roaming di Village.");
        }

        /// <summary>
        /// Advances the schedule clock from whichever scene is currently active.
        /// While the player is inside GoldBuyerRoom and the NPC is already InsideShop,
        /// the leave-shop countdown pauses so he never vanishes in front of the player.
        /// </summary>
        public static void Tick(float deltaTime, bool isShopScene)
        {
            if (deltaTime <= 0f) return;

            if (CurrentState == GoldBuyerState.RoamingVillage)
            {
                StateTimer -= deltaTime;
                if (StateTimer <= 0f)
                {
                    BeginReturningHome();
                }
            }
            else if (CurrentState == GoldBuyerState.ReturningHome)
            {
                // When player is already waiting inside GoldBuyerRoom, count down his walk home in background
                // so he automatically arrives behind the counter.
                if (isShopScene)
                {
                    StateTimer -= deltaTime;
                    if (StateTimer <= 0f)
                    {
                        MarkEnteredShop();
                    }
                }
            }
            else if (CurrentState == GoldBuyerState.InsideShop)
            {
                // Only count down leaving the shop while the player is OUTSIDE in Village
                if (!isShopScene)
                {
                    StateTimer -= deltaTime;
                    if (StateTimer <= 0f)
                    {
                        MarkLeftShopToVillage();
                    }
                }
            }
        }
    }
}
