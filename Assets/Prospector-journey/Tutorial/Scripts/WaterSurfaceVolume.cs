using System;
using UnityEngine;

namespace ProspectorJourney.Tutorial
{
    /// <summary>
    /// Marks a trigger collider as water suitable for gold panning and tool-submersion detection.
    /// Provides a static overlap check so tools never get stuck in a stale OnTriggerExit state.
    /// </summary>
    public class WaterSurfaceVolume : MonoBehaviour
    {
        private static readonly Collider[] s_OverlapBuffer = new Collider[16];

        public static bool IsPointInWater(Vector3 worldPos, float checkRadius, float surfaceGraceHeight, out float waterTopY)
        {
            waterTopY = float.MinValue;
            int hitCount = Physics.OverlapSphereNonAlloc(worldPos, checkRadius, s_OverlapBuffer, ~0, QueryTriggerInteraction.Collide);
            bool found = false;

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = s_OverlapBuffer[i];
                s_OverlapBuffer[i] = null;
                if (col == null || !col.enabled || !col.isTrigger)
                    continue;

                if (!IsWaterCollider(col))
                    continue;

                float topY = col.bounds.max.y;
                if (worldPos.y <= topY + surfaceGraceHeight)
                {
                    if (!found || topY > waterTopY)
                        waterTopY = topY;
                    found = true;
                }
            }

            return found;
        }

        public static bool IsWaterCollider(Collider col)
        {
            if (col == null) return false;
            if (col.GetComponentInParent<WaterSurfaceVolume>() != null)
                return true;

            string n = col.gameObject.name;
            return n.IndexOf("Pond_Water", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Water_Surface", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
