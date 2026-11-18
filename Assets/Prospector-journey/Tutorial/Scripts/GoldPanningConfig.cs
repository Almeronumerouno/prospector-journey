using System;
using UnityEngine;

namespace ProspectorJourney.Tutorial
{
    public enum GoldRaritySize
    {
        S,
        M,
        L,
        XL
    }

    [Serializable]
    public struct GoldRarityTier
    {
        public GoldRaritySize size;
        public string displayName;
        [Min(0f)] public float weight;
        public Mesh mesh;
        public Material material;
        [Min(0.1f)] public float scaleMultiplier;
        public Color sparkleColor;
    }

    /// <summary>
    /// Shared configuration for VR gold panning mechanics, inspector-tunable thresholds,
    /// and weighted tutorial gold rarity drops.
    /// </summary>
    [CreateAssetMenu(fileName = "GoldPanningConfig", menuName = "ProspectorJourney/Gold Panning Config")]
    public class GoldPanningConfig : ScriptableObject
    {
        [Header("1. Shovel Scoop Detection (Loose & Physical)")]
        [Tooltip("Minimum travel distance (meters) while the shovel blade is inside scoopable ground.")]
        [Min(0.02f)] public float minScoopDistance = 0.11f;
        [Tooltip("Minimum blade speed (m/s) counted as active scooping movement rather than resting.")]
        [Min(0.01f)] public float minScoopSpeed = 0.10f;
        [Tooltip("Extra upward/downward probe margin (meters) around blade for thin MeshCollider terrains.")]
        [Min(0.01f)] public float groundProbeMargin = 0.11f;
        [Tooltip("Cooldown seconds before the shovel can scoop again after emptying.")]
        [Min(0f)] public float scoopCooldown = 0.35f;

        [Header("2. Pouring (Shovel -> Pan)")]
        [Tooltip("Max horizontal (XZ) distance from shovel blade to pan center to pour.")]
        [Min(0.05f)] public float pourMaxHorizontalDistance = 0.30f;
        [Tooltip("Minimum vertical height above pan floor to pour.")]
        public float pourMinHeightAbovePan = 0.02f;
        [Tooltip("Maximum vertical height above pan floor to pour.")]
        [Min(0.1f)] public float pourMaxHeightAbovePan = 0.65f;
        [Tooltip("Dot(shovelScoopUp, Vector3.up) must fall at or below this value (~0.45 = >63 deg tilt) to pour.")]
        [Range(-1f, 0.9f)] public float pourTiltDotThreshold = 0.45f;

        [Header("3. Water & Circular Panning")]
        [Tooltip("Full sand cycles cleared per second at 1.0 smoothness in water (~0.24 = ~4.2s).")]
        [Min(0.02f)] public float baseSandDrainPerSecond = 0.24f;
        [Tooltip("Minimum horizontal pan speed (m/s) needed for circular washing.")]
        [Min(0.01f)] public float minCircleSpeed = 0.08f;
        [Tooltip("Horizontal speed (m/s) giving full circular speed bonus.")]
        [Min(0.05f)] public float optimalCircleSpeed = 0.38f;
        [Tooltip("Minimum consistent angular turning speed (rad/s) to distinguish circles from linear shaking.")]
        [Min(0.1f)] public float minAngularRateRad = 1.5f;
        [Tooltip("Angular turning speed (rad/s) giving full circular consistency.")]
        [Min(0.5f)] public float optimalAngularRateRad = 4.5f;
        [Tooltip("Tolerance above water collider top so hovering right at surface still counts cleanly.")]
        [Min(0f)] public float waterSurfaceGraceHeight = 0.06f;

        [Header("4. Spill / Fail Limits (Tune Live in Headset)")]
        [Tooltip("Horizontal or 3D pan speed (m/s) above which sand spills if sustained past grace time.")]
        [Min(0.2f)] public float maxAllowedSpeed = 1.65f;
        [Tooltip("Duration (s) speed must stay above maxAllowedSpeed before spilling (prevents tracking spike false fails).")]
        [Min(0f)] public float overspeedGraceTime = 0.10f;
        [Tooltip("Sudden linear acceleration magnitude (m/s^2) considered too rough/jerky.")]
        [Min(1f)] public float maxAllowedAccel = 14.0f;
        [Tooltip("Duration (s) accel must exceed maxAllowedAccel before spilling.")]
        [Min(0f)] public float jerkGraceTime = 0.10f;
        [Tooltip("Max angle (degrees) between pan upright normal and world up before spilling.")]
        [Range(10f, 89f)] public float maxAllowedTiltAngle = 48.0f;
        [Tooltip("Duration (s) tilt must exceed maxAllowedTiltAngle before spilling.")]
        [Min(0f)] public float tiltGraceTime = 0.14f;

        [Header("5. Guaranteed Gold Reveal & Rarity Weights (Tutorial)")]
        [Tooltip("Seconds after reveal before the gold flies automatically into inventory.")]
        [Min(0.2f)] public float goldRevealCollectDelay = 1.4f;
        [Tooltip("Flight animation duration (seconds) into player inventory.")]
        [Min(0.15f)] public float goldFlyDuration = 0.65f;
        public GoldRarityTier[] goldRarities = new GoldRarityTier[]
        {
            new GoldRarityTier { size = GoldRaritySize.S,  displayName = "Bongkahan Emas Kecil (S)",       weight = 55f, scaleMultiplier = 1.0f,  sparkleColor = new Color(1.0f, 0.85f, 0.25f) },
            new GoldRarityTier { size = GoldRaritySize.M,  displayName = "Bongkahan Emas Sedang (M)",      weight = 27f, scaleMultiplier = 1.0f,  sparkleColor = new Color(1.0f, 0.82f, 0.20f) },
            new GoldRarityTier { size = GoldRaritySize.L,  displayName = "Bongkahan Emas Besar (L)",       weight = 14f, scaleMultiplier = 1.0f,  sparkleColor = new Color(1.0f, 0.78f, 0.15f) },
            new GoldRarityTier { size = GoldRaritySize.XL, displayName = "Bongkahan Emas Raksasa (XL)",    weight = 4f,  scaleMultiplier = 1.65f, sparkleColor = new Color(1.0f, 0.92f, 0.45f) },
        };

        [Header("6. Anti-Softlock & Respawn")]
        [Tooltip("World Y below which an ungrabbed tool immediately teleports back to its safe rest spot.")]
        public float minSafeY = -2.0f;
        [Tooltip("Seconds an ungrabbed tool may stay submerged in pond water before returning to the pier/rack.")]
        [Min(0.5f)] public float waterAbandonRespawnDelay = 4.0f;
        [Tooltip("Distance (meters) from home anchor AND player beyond which an ungrabbed tool resets.")]
        [Min(5f)] public float maxDriftDistance = 30.0f;

        public GoldRarityTier RollGoldTier()
        {
            if (goldRarities == null || goldRarities.Length == 0)
            {
                return new GoldRarityTier
                {
                    size = GoldRaritySize.S,
                    displayName = "Bongkahan Emas Kecil (S)",
                    weight = 1f,
                    scaleMultiplier = 1f,
                    sparkleColor = Color.yellow
                };
            }

            float totalWeight = 0f;
            for (int i = 0; i < goldRarities.Length; i++)
            {
                if (goldRarities[i].weight > 0f)
                    totalWeight += goldRarities[i].weight;
            }

            if (totalWeight <= 0f)
                return goldRarities[0];

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;
            for (int i = 0; i < goldRarities.Length; i++)
            {
                float w = Mathf.Max(0f, goldRarities[i].weight);
                cumulative += w;
                if (roll <= cumulative)
                    return goldRarities[i];
            }

            return goldRarities[goldRarities.Length - 1];
        }
    }
}
