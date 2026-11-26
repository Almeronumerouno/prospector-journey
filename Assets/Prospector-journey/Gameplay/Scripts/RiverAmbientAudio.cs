using UnityEngine;

namespace ProspectorJourney.Gameplay
{
    /// <summary>
    /// Keeps spatial river water ambient audio anchored at the closest surface point
    /// on the river collider relative to the active Camera/AudioListener.
    /// Avoids overlapping duplicate audio loops across a long river stretch.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class RiverAmbientAudio : MonoBehaviour
    {
        [SerializeField] private AudioSource riverAudioSource;
        [SerializeField] private float surfaceYOffset = 0.05f;
        [SerializeField] private float followLerpSpeed = 12f;

        private Collider m_WaterCollider;
        private Camera m_CachedCam;

        private void Awake()
        {
            m_WaterCollider = GetComponent<Collider>();
            if (riverAudioSource == null)
                riverAudioSource = GetComponentInChildren<AudioSource>(true);

            if (riverAudioSource != null && riverAudioSource.clip != null && riverAudioSource.playOnAwake && !riverAudioSource.isPlaying)
                riverAudioSource.Play();
        }

        private void LateUpdate()
        {
            if (riverAudioSource == null || m_WaterCollider == null)
                return;

            if (m_CachedCam == null || !m_CachedCam.isActiveAndEnabled)
                m_CachedCam = Camera.main;
            if (m_CachedCam == null)
                return;

            Bounds b = m_WaterCollider.bounds;
            Vector3 listenerPos = m_CachedCam.transform.position;
            Vector3 targetPos = b.ClosestPoint(listenerPos);
            targetPos.y = b.max.y + surfaceYOffset;

            Transform emitterTr = riverAudioSource.transform;
            if (emitterTr == transform)
                return;

            if (Time.deltaTime <= 0f)
                emitterTr.position = targetPos;
            else
                emitterTr.position = Vector3.Lerp(emitterTr.position, targetPos, 1f - Mathf.Exp(-followLerpSpeed * Time.deltaTime));
        }
    }
}
