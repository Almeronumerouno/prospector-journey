using UnityEngine;

/// <summary>
/// Membuat World Space UI (Canvas) selalu menghadap ke user / kamera (billboard).
/// Pasang script ini di GameObject Canvas (Render Mode: World Space)
/// atau di parent dari UI yang ingin selalu menghadap kamera.
/// </summary>
[DisallowMultipleComponent]
public class LookAtUser : MonoBehaviour
{
    public enum FaceMode
    {
        /// <summary>Rotasi UI sama dengan rotasi kamera (rapi, tidak miring saat kamera miring).</summary>
        MatchCameraRotation,
        /// <summary>UI menghadap ke posisi kamera (lebih natural untuk objek di dunia 3D).</summary>
        FaceCameraPosition
    }

    [Header("Target")]
    [Tooltip("Kosongkan untuk memakai Camera.main secara otomatis.")]
    [SerializeField] private Transform target;

    [Header("Pengaturan")]
    [SerializeField] private FaceMode mode = FaceMode.FaceCameraPosition;
    [Tooltip("Kunci rotasi sumbu Y saja (UI tetap tegak, hanya berputar horizontal).")]
    [SerializeField] private bool lockYAxisOnly = false;
    [Tooltip("Aktifkan jika UI terlihat terbalik/mirror dari kamera.")]
    [SerializeField] private bool invertFacing = false;

    [Header("Smoothing")]
    [Tooltip("0 = langsung menghadap. Makin besar = makin halus.")]
    [SerializeField, Min(0f)] private float smoothSpeed = 0f;

    private void Start()
    {
        ResolveTarget();
    }

    // LateUpdate supaya berjalan setelah kamera selesai bergerak (tidak jitter).
    private void LateUpdate()
    {
        if (target == null)
        {
            ResolveTarget();
            if (target == null) return;
        }

        Quaternion desired = GetDesiredRotation();

        transform.rotation = smoothSpeed <= 0f
            ? desired
            : Quaternion.Slerp(transform.rotation, desired, smoothSpeed * Time.deltaTime);
    }

    private Quaternion GetDesiredRotation()
    {
        Vector3 forward;

        if (mode == FaceMode.MatchCameraRotation)
        {
            // Arah depan UI = arah depan kamera.
            forward = target.forward;
        }
        else
        {
            // UI Canvas terbaca dari sisi -Z, jadi arah depannya menjauhi kamera.
            forward = transform.position - target.position;
        }

        if (invertFacing) forward = -forward;

        if (lockYAxisOnly) forward.y = 0f;

        // Hindari error saat vektor nol.
        if (forward.sqrMagnitude < 0.0001f)
            return transform.rotation;

        Vector3 up = (mode == FaceMode.MatchCameraRotation && !lockYAxisOnly)
            ? target.up
            : Vector3.up;

        return Quaternion.LookRotation(forward.normalized, up);
    }

    private void ResolveTarget()
    {
        if (target != null) return;

        Camera cam = Camera.main;
        if (cam != null) target = cam.transform;
    }

    /// <summary>Ganti target saat runtime (mis. kamera VR / kamera pemain).</summary>
    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }
}