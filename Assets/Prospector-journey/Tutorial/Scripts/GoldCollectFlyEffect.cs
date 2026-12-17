using System.Collections;
using UnityEngine;
using ProspectorJourney.Room;

namespace ProspectorJourney.Tutorial
{
    /// <summary>
    /// Animates a revealed gold nugget flying smoothly from the pan into the player's inventory
    /// independently of the pan lifecycle, so collecting never stalls if the pan is dropped or pocketed.
    /// </summary>
    public class GoldCollectFlyEffect : MonoBehaviour
    {
        public static void SpawnAndFly(
            GoldRarityTier tier,
            Vector3 startWorldPos,
            Quaternion startWorldRot,
            Vector3 startLossyScale,
            float flyDuration,
            AudioClip collectClip)
        {
            GameObject flyGo = new GameObject($"OreFly_{tier.materialType}_{tier.size}");
            flyGo.transform.SetPositionAndRotation(startWorldPos, startWorldRot);
            flyGo.transform.localScale = startLossyScale;

            MeshFilter mf = flyGo.AddComponent<MeshFilter>();
            mf.sharedMesh = tier.mesh;

            MeshRenderer mr = flyGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = tier.material;

            var fx = flyGo.AddComponent<GoldCollectFlyEffect>();
            fx.BeginFlight(tier, flyDuration, collectClip);
        }

        private void BeginFlight(GoldRarityTier tier, float duration, AudioClip collectClip)
        {
            StartCoroutine(FlyRoutine(tier, Mathf.Max(0.15f, duration), collectClip));
        }

        private IEnumerator FlyRoutine(GoldRarityTier tier, float duration, AudioClip collectClip)
        {
            Vector3 startPos = transform.position;
            Quaternion startRot = transform.rotation;
            Vector3 startScale = transform.localScale;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                float ease = u * u * (3f - 2f * u);

                Vector3 targetPos = GetInventoryTargetPosition();
                Vector3 pos = Vector3.Lerp(startPos, targetPos, ease);
                pos.y += Mathf.Sin(u * Mathf.PI) * 0.22f;

                transform.position = pos;
                transform.rotation = startRot * Quaternion.Euler(0f, elapsed * 360f, 0f);
                transform.localScale = Vector3.Lerp(startScale, startScale * 0.2f, ease);
                yield return null;
            }

            if (collectClip != null)
            {
                AudioSource.PlayClipAtPoint(collectClip, GetInventoryTargetPosition(), 0.7f);
            }

            ProspectorInventory inv = ProspectorInventory.Instance;
            if (inv != null && !tier.IsEmpty)
            {
                string label = string.IsNullOrEmpty(tier.displayName)
                    ? $"{tier.materialType} ({tier.size})"
                    : tier.displayName;
                if (tier.materialType == PanningMaterialType.Gold)
                {
                    inv.AddCollectedGold(tier.size.ToString(), label, tier.mesh, tier.material, tier.scaleMultiplier);
                }
                else
                {
                    inv.AddCollectedMaterial(tier.materialType.ToString(), tier.size.ToString(), label, tier.mesh, tier.material, tier.scaleMultiplier);
                }
            }

            Destroy(gameObject);
        }

        private static Vector3 GetInventoryTargetPosition()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                // Chest/hip pouch height slightly in front of player camera
                return cam.transform.position + Vector3.down * 0.35f + cam.transform.forward * 0.12f;
            }

            ProspectorInventory inv = ProspectorInventory.Instance;
            if (inv != null) return inv.transform.position;

            return Vector3.zero;
        }
    }
}
