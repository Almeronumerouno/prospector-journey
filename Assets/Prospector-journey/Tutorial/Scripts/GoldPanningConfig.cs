using System;
using UnityEngine;

namespace ProspectorJourney.Tutorial
{
    public enum PanningMaterialType
    {
        Gold = 0,
        Silver = 1,
        Nickel = 2,
        Copper = 3,
        Empty = 4
    }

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
        public PanningMaterialType materialType;
        public GoldRaritySize size;
        public string displayName;
        [Min(0f)] public float weight;
        public Mesh mesh;
        public Material material;
        [Min(0.1f)] public float scaleMultiplier;
        public Color sparkleColor;

        public bool IsEmpty => materialType == PanningMaterialType.Empty;
    }

    [Serializable]
    public struct MaterialDropEntry
    {
        public PanningMaterialType materialType;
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

        [Header("5. Material Rarity & Zonk Drop Table")]
        [Tooltip("Primary drop weights: Kosong (Zonk), Copper, Nickel, Silver, Gold. When Gold rolls, goldRarities decides S/M/L/XL.")]
        public MaterialDropEntry[] materialDrops = new MaterialDropEntry[]
        {
            new MaterialDropEntry { materialType = PanningMaterialType.Empty,  displayName = "Kosong (Zonk)",              weight = 30f, scaleMultiplier = 1.0f,  sparkleColor = new Color(0.65f, 0.62f, 0.56f, 1f) },
            new MaterialDropEntry { materialType = PanningMaterialType.Copper, displayName = "Bongkahan Tembaga (Copper)", weight = 28f, scaleMultiplier = 0.95f, sparkleColor = new Color(0.90f, 0.50f, 0.26f, 1f) },
            new MaterialDropEntry { materialType = PanningMaterialType.Nickel, displayName = "Bongkahan Nikel (Nickel)",   weight = 20f, scaleMultiplier = 0.95f, sparkleColor = new Color(0.75f, 0.76f, 0.72f, 1f) },
            new MaterialDropEntry { materialType = PanningMaterialType.Silver, displayName = "Bongkahan Perak (Silver)",   weight = 13f, scaleMultiplier = 1.05f, sparkleColor = new Color(0.88f, 0.95f, 1.0f,  1f) },
            new MaterialDropEntry { materialType = PanningMaterialType.Gold,   displayName = "Bongkahan Emas (Gold)",      weight = 9f,  scaleMultiplier = 1.0f,  sparkleColor = new Color(1.0f,  0.85f, 0.25f, 1f) },
        };

        [Header("6. Gold Reveal & Size Rarity Weights (S / M / L / XL)")]
        [Tooltip("Seconds after reveal before the found metal flies automatically into inventory.")]
        [Min(0.2f)] public float goldRevealCollectDelay = 1.4f;
        [Tooltip("Flight animation duration (seconds) into player inventory.")]
        [Min(0.15f)] public float goldFlyDuration = 0.65f;
        public GoldRarityTier[] goldRarities = new GoldRarityTier[]
        {
            new GoldRarityTier { materialType = PanningMaterialType.Gold, size = GoldRaritySize.S,  displayName = "Bongkahan Emas Kecil (S)",    weight = 55f, scaleMultiplier = 1.0f,  sparkleColor = new Color(1.0f, 0.85f, 0.25f) },
            new GoldRarityTier { materialType = PanningMaterialType.Gold, size = GoldRaritySize.M,  displayName = "Bongkahan Emas Sedang (M)",   weight = 27f, scaleMultiplier = 1.0f,  sparkleColor = new Color(1.0f, 0.82f, 0.20f) },
            new GoldRarityTier { materialType = PanningMaterialType.Gold, size = GoldRaritySize.L,  displayName = "Bongkahan Emas Besar (L)",    weight = 14f, scaleMultiplier = 1.0f,  sparkleColor = new Color(1.0f, 0.78f, 0.15f) },
            new GoldRarityTier { materialType = PanningMaterialType.Gold, size = GoldRaritySize.XL, displayName = "Bongkahan Emas Raksasa (XL)", weight = 4f,  scaleMultiplier = 1.65f, sparkleColor = new Color(1.0f, 0.92f, 0.45f) },
        };

        [Header("7. Anti-Softlock & Respawn")]
        [Tooltip("World Y below which an ungrabbed tool immediately teleports back to its safe rest spot.")]
        public float minSafeY = -2.0f;
        [Tooltip("Seconds an ungrabbed tool may stay submerged in pond water before returning to the pier/rack.")]
        [Min(0.5f)] public float waterAbandonRespawnDelay = 4.0f;
        [Tooltip("Distance (meters) from home anchor AND player beyond which an ungrabbed tool resets.")]
        [Min(5f)] public float maxDriftDistance = 30.0f;

        public GoldRarityTier RollPanningDrop()
        {
            if (materialDrops == null || materialDrops.Length == 0)
                return RollGoldTier();

            float totalWeight = 0f;
            for (int i = 0; i < materialDrops.Length; i++)
            {
                if (materialDrops[i].weight > 0f)
                    totalWeight += materialDrops[i].weight;
            }

            if (totalWeight <= 0f)
                return RollGoldTier();

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;
            MaterialDropEntry chosen = materialDrops[materialDrops.Length - 1];
            for (int i = 0; i < materialDrops.Length; i++)
            {
                float w = materialDrops[i].weight;
                if (w <= 0f) continue;
                cumulative += w;
                if (roll <= cumulative)
                {
                    chosen = materialDrops[i];
                    break;
                }
            }

            if (chosen.materialType == PanningMaterialType.Gold)
                return RollGoldTier();

            if (chosen.materialType == PanningMaterialType.Empty)
            {
                return new GoldRarityTier
                {
                    materialType = PanningMaterialType.Empty,
                    size = GoldRaritySize.S,
                    displayName = string.IsNullOrEmpty(chosen.displayName) ? "Kosong (Zonk)" : chosen.displayName,
                    weight = chosen.weight,
                    mesh = null,
                    material = null,
                    scaleMultiplier = 1f,
                    sparkleColor = chosen.sparkleColor
                };
            }

            Mesh fallbackMesh = (goldRarities != null && goldRarities.Length > 0) ? goldRarities[0].mesh : null;
            return new GoldRarityTier
            {
                materialType = chosen.materialType,
                size = GoldRaritySize.S,
                displayName = string.IsNullOrEmpty(chosen.displayName) ? chosen.materialType.ToString() : chosen.displayName,
                weight = chosen.weight,
                mesh = chosen.mesh != null ? chosen.mesh : fallbackMesh,
                material = chosen.material,
                scaleMultiplier = Mathf.Max(0.1f, chosen.scaleMultiplier),
                sparkleColor = chosen.sparkleColor
            };
        }

        public GoldRarityTier RollGoldTier()
        {
            if (goldRarities == null || goldRarities.Length == 0)
            {
                return new GoldRarityTier
                {
                    materialType = PanningMaterialType.Gold,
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
            {
                GoldRarityTier first = goldRarities[0];
                first.materialType = PanningMaterialType.Gold;
                return first;
            }

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float cumulative = 0f;
            for (int i = 0; i < goldRarities.Length; i++)
            {
                float w = goldRarities[i].weight;
                if (w <= 0f) continue;
                cumulative += w;
                if (roll <= cumulative)
                {
                    GoldRarityTier hit = goldRarities[i];
                    hit.materialType = PanningMaterialType.Gold;
                    return hit;
                }
            }

            GoldRarityTier last = goldRarities[goldRarities.Length - 1];
            last.materialType = PanningMaterialType.Gold;
            return last;
        }
    }
}
