using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ProspectorJourney.Tutorial
{
    /// <summary>
    /// Prevents softlocks if a tool is dropped into pond water, knocked far away, or falls below terrain.
    /// Returns the ungrabbed tool cleanly to its registered home/pier resting pose.
    /// </summary>
    public class ToolRespawnGuard : MonoBehaviour
    {
        [SerializeField] private GoldPanningConfig config;
        [SerializeField] private Transform customHomeAnchor;
        [SerializeField] private string fallbackAnchorName = "";
        [SerializeField] private bool resetStateOnRespawn = true;

        private Vector3 m_HomePosition;
        private Quaternion m_HomeRotation;
        private bool m_HasHomePose = false;

        private XRGrabInteractable m_Grab;
        private Rigidbody m_Rigidbody;
        private float m_SubmergedTimer = 0f;

        private void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Rigidbody = GetComponent<Rigidbody>();
            CaptureInitialHomeIfWorldActive();
        }

        private void OnEnable()
        {
            m_SubmergedTimer = 0f;
            if (!m_HasHomePose)
                CaptureInitialHomeIfWorldActive();
        }

        public void SetHomePose(Vector3 worldPos, Quaternion worldRot)
        {
            m_HomePosition = worldPos;
            m_HomeRotation = worldRot;
            m_HasHomePose = true;
        }

        private void CaptureInitialHomeIfWorldActive()
        {
            if (customHomeAnchor != null)
            {
                SetHomePose(customHomeAnchor.position, customHomeAnchor.rotation);
                return;
            }

            if (!string.IsNullOrEmpty(fallbackAnchorName))
            {
                GameObject anchorGo = GameObject.Find(fallbackAnchorName);
                if (anchorGo != null)
                {
                    SetHomePose(anchorGo.transform.position, anchorGo.transform.rotation);
                    return;
                }
            }

            // Stored inventory items start at local (0,0,0) under an inactive container,
            // so only capture initial transform when the item is placed freely in the scene.
            bool insideStorage = transform.parent != null &&
                                 transform.parent.name.IndexOf("Stored_Items", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (!insideStorage && gameObject.activeInHierarchy)
            {
                SetHomePose(transform.position, transform.rotation);
            }
        }

        private void ResolveFallbackAnchorIfNeeded()
        {
            if (m_HasHomePose) return;

            if (customHomeAnchor != null)
            {
                SetHomePose(customHomeAnchor.position, customHomeAnchor.rotation);
                return;
            }

            if (!string.IsNullOrEmpty(fallbackAnchorName))
            {
                GameObject anchorGo = GameObject.Find(fallbackAnchorName);
                if (anchorGo != null)
                {
                    SetHomePose(anchorGo.transform.position, anchorGo.transform.rotation);
                    return;
                }
            }

            string altAnchorName = GetComponent<GoldPanController>() != null ? "Village_Pan_RecoveryAnchor" : "Village_Shovel_RecoveryAnchor";
            GameObject altAnchor = GameObject.Find(altAnchorName);
            if (altAnchor != null)
            {
                SetHomePose(altAnchor.transform.position, altAnchor.transform.rotation);
                return;
            }

            GameObject dock = GameObject.Find("Village_Panning_Dock") ?? GameObject.Find("Pond_Pier");
            if (dock != null)
            {
                SetHomePose(dock.transform.position + Vector3.up * 0.55f, Quaternion.identity);
            }
            else if (!WaterSurfaceVolume.IsPointInWater(transform.position, 0.1f, 0.05f, out _))
            {
                SetHomePose(transform.position, transform.rotation);
            }
        }

        private void Update()
        {
            if (m_Grab != null && m_Grab.isSelected)
            {
                m_SubmergedTimer = 0f;
                return;
            }

            ResolveFallbackAnchorIfNeeded();

            float baseMinSafeY = config != null ? config.minSafeY : -2.0f;
            float minSafeY = m_HasHomePose ? Mathf.Min(baseMinSafeY, m_HomePosition.y - 3.5f) : baseMinSafeY;
            float waterDelay = config != null ? config.waterAbandonRespawnDelay : 4.0f;
            float maxDrift = config != null ? config.maxDriftDistance : 30.0f;

            if (transform.position.y < minSafeY)
            {
                RespawnToSafePose();
                return;
            }

            bool inWater = WaterSurfaceVolume.IsPointInWater(transform.position, 0.08f, 0.01f, out _);
            if (inWater)
            {
                m_SubmergedTimer += Time.deltaTime;
                if (m_SubmergedTimer >= waterDelay)
                {
                    RespawnToSafePose();
                    return;
                }
            }
            else
            {
                m_SubmergedTimer = 0f;
            }

            if (m_HasHomePose && Vector3.Distance(transform.position, m_HomePosition) > maxDrift)
            {
                Camera cam = Camera.main;
                if (cam == null || Vector3.Distance(transform.position, cam.transform.position) > maxDrift)
                {
                    RespawnToSafePose();
                }
            }
        }

        public void RespawnToSafePose()
        {
            ResolveFallbackAnchorIfNeeded();
            m_SubmergedTimer = 0f;

            if (m_Rigidbody != null)
            {
                m_Rigidbody.linearVelocity = Vector3.zero;
                m_Rigidbody.angularVelocity = Vector3.zero;
                m_Rigidbody.position = m_HomePosition;
                m_Rigidbody.rotation = m_HomeRotation;
                m_Rigidbody.constraints = RigidbodyConstraints.FreezeAll;
                m_Rigidbody.Sleep();
            }

            transform.SetPositionAndRotation(m_HomePosition, m_HomeRotation);
            Physics.SyncTransforms();

            if (resetStateOnRespawn)
            {
                var shovel = GetComponent<ShovelScoopController>();
                if (shovel != null) shovel.ClearDirt();

                var pan = GetComponent<GoldPanController>();
                if (pan != null) pan.ForceResetForRecovery();
            }
        }
    }
}
