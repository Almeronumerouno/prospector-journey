using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace ProspectorJourney.Gameplay
{
    /// <summary>
    /// Restricts a TeleportationArea so players can only teleport onto walkable flat ground
    /// (rejecting steep cliffs, walls, bridge railings, and underwater riverbeds).
    /// </summary>
    [RequireComponent(typeof(TeleportationArea))]
    public class FlatGroundTeleportFilter : MonoBehaviour, IXRHoverFilter, IXRSelectFilter
    {
        [Tooltip("Maximum surface slope angle (degrees from Vector3.up) allowed for teleportation.")]
        [SerializeField] private float maxSlopeAngle = 35f;

        [Tooltip("Minimum world Y height allowed for teleportation (prevents teleporting underwater).")]
        [SerializeField] private float minWalkableY = -3.45f;

        private TeleportationArea m_Area;

        public bool canProcess => isActiveAndEnabled;

        private void OnEnable()
        {
            if (m_Area == null) m_Area = GetComponent<TeleportationArea>();
            if (m_Area != null)
            {
                m_Area.hoverFilters.Add(this);
                m_Area.selectFilters.Add(this);
            }
        }

        private void OnDisable()
        {
            if (m_Area != null)
            {
                m_Area.hoverFilters.Remove(this);
                m_Area.selectFilters.Remove(this);
            }
        }

        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
        {
            return IsHitFlatGround(interactor);
        }

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            return IsHitFlatGround(interactor);
        }

        public bool IsValidTeleportHit(Vector3 hitPoint, Vector3 hitNormal)
        {
            if (Vector3.Angle(hitNormal, Vector3.up) > maxSlopeAngle)
                return false;

            if (hitPoint.y < minWalkableY)
                return false;

            return true;
        }

        private bool IsHitFlatGround(IXRInteractor interactor)
        {
            if (interactor is XRRayInteractor ray)
            {
                if (!ray.TryGetCurrent3DRaycastHit(out RaycastHit hit))
                    return false;

                return IsValidTeleportHit(hit.point, hit.normal);
            }

            return true;
        }
    }
}
