using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ProspectorJourney.Room
{
    /// <summary>
    /// Specialized grab interactable for room tools (Pickaxe, Shovel, Axe, Hammer)
    /// that routes attachment dynamically:
    /// - Hand/Controller grab: Uses ergonomic hand-grip attach point (attach1 / Attach_Point).
    /// - Socket/Wall-rack interaction: Uses upright socket attach point (socket_attach) so tools hang
    ///   straight, vertical, and flush against the wall with zero tilt/slant.
    /// </summary>
    [SelectionBase]
    [DisallowMultipleComponent]
    public class XRToolInteractable : XRGrabInteractable
    {
        [Header("Socket Attachment")]
        [Tooltip("Dedicated transform used when hovering or attaching to an XRSocketInteractor. If null, automatically resolves 'socket_attach'.")]
        [SerializeField] private Transform m_SocketAttachTransform;

        public Transform socketAttachTransform
        {
            get => m_SocketAttachTransform;
            set => m_SocketAttachTransform = value;
        }

        protected override void Awake()
        {
            base.Awake();
            ResolveSocketAttach();
        }

        private void ResolveSocketAttach()
        {
            if (m_SocketAttachTransform == null)
            {
                m_SocketAttachTransform = transform.Find("socket_attach") ?? transform.Find("Socket_Attach");
            }
        }

        public override Transform GetAttachTransform(IXRInteractor interactor)
        {
            if (interactor is XRSocketInteractor)
            {
                if (m_SocketAttachTransform == null)
                {
                    ResolveSocketAttach();
                }

                if (m_SocketAttachTransform != null)
                {
                    return m_SocketAttachTransform;
                }
            }

            return base.GetAttachTransform(interactor);
        }
    }
}
