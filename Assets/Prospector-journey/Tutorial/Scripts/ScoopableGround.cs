using System;
using UnityEngine;

namespace ProspectorJourney.Tutorial
{
    /// <summary>
    /// Marks a collider or GameObject hierarchy as scoopable terrain for the shovel.
    /// Static helper also matches walkable tutorial ground meshes cleanly while excluding piers, rocks, and props.
    /// </summary>
    public class ScoopableGround : MonoBehaviour
    {
        public static bool IsScoopableCollider(Collider col)
        {
            if (col == null || !col.enabled || col.isTrigger)
                return false;

            if (col.GetComponentInParent<ScoopableGround>() != null)
                return true;

            string n = col.gameObject.name;
            if (n.StartsWith("Ground_", StringComparison.OrdinalIgnoreCase) ||
                n.Equals("Pond_Basin", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }
    }
}
