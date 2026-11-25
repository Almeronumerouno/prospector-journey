using UnityEngine;

// UI follow head sederhana: posisi dan rotasi memakai Lerp.
// Pasang di root Canvas (World Space).
public class HeadFollowUI : MonoBehaviour
{
    [SerializeField] Transform head;            // kosong = Main Camera
    [SerializeField] float distance = 1.5f;
    [SerializeField] float heightOffset = -0.1f;
    [SerializeField] float positionSpeed = 3f;
    [SerializeField] float rotationSpeed = 6f;

    void OnEnable()
    {
        if (!head) head = Camera.main.transform;
        transform.position = TargetPosition();   // muncul langsung di depan wajah
        transform.rotation = TargetRotation();
    }

    void LateUpdate()
    {
        transform.position = Vector3.Lerp(transform.position, TargetPosition(), positionSpeed * Time.deltaTime);
        transform.rotation = Quaternion.Lerp(transform.rotation, TargetRotation(), rotationSpeed * Time.deltaTime);
    }

    Vector3 TargetPosition()
    {
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        return head.position + forward * distance + Vector3.up * heightOffset;
    }

    Quaternion TargetRotation()
    {
        Vector3 dir = transform.position - head.position;   // Canvas menghadap pengguna
        dir.y = 0f;
        return dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : transform.rotation;
    }
}