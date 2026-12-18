using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProspectorJourney.Room;

namespace ProspectorJourney.Tutorial
{
    /// <summary>
    /// Animates a revealed gold nugget flying smoothly from the pan into the player's inventory
    /// independently of the pan lifecycle, so collecting never stalls if the pan is dropped or pocketed.
    /// </summary>
    public class GoldCollectFlyEffect : MonoBehaviour
    {
        private GoldRarityTier m_Tier;
        private bool m_HasTier;
        private bool m_Collected;
        private static bool s_IsQuitting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_IsQuitting = false;
        }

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
            m_Tier = tier;
            m_HasTier = true;
            m_Collected = false;
            StartCoroutine(FlyRoutine(tier, Mathf.Max(0.15f, duration), collectClip));
        }

        private void OnApplicationQuit()
        {
            s_IsQuitting = true;
        }

        private void OnDestroy()
        {
            if (m_Collected || !m_HasTier || m_Tier.IsEmpty || s_IsQuitting)
                return;

#if UNITY_EDITOR
            if (!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                return;
#endif

            string sceneName = gameObject.scene.name;
            if (string.IsNullOrEmpty(sceneName))
                sceneName = SceneManager.GetActiveScene().name;

            if (!IsPersistingGameplayScene(sceneName))
                return;

            m_Collected = true;
            CommitStaticSessionTotalsOnly(m_Tier);
        }

        private static bool IsPersistingGameplayScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return false;
            if (sceneName.IndexOf("Tutorial", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (sceneName.Equals("Room scene", StringComparison.OrdinalIgnoreCase)) return false;
            if (sceneName.IndexOf("Mainmenu", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return true;
        }

        private static void CommitStaticSessionTotalsOnly(GoldRarityTier tier)
        {
            const BindingFlags StaticFlags = BindingFlags.NonPublic | BindingFlags.Static;
            Type invType = typeof(ProspectorInventory);

            string fieldName;
            switch (tier.materialType)
            {
                case PanningMaterialType.Copper: fieldName = "s_SessionCopper"; break;
                case PanningMaterialType.Nickel: fieldName = "s_SessionNickel"; break;
                case PanningMaterialType.Silver: fieldName = "s_SessionSilver"; break;
                default:
                    switch (tier.size)
                    {
                        case GoldRaritySize.XL: fieldName = "s_SessionGoldXL"; break;
                        case GoldRaritySize.L:  fieldName = "s_SessionGoldL"; break;
                        case GoldRaritySize.M:  fieldName = "s_SessionGoldM"; break;
                        default:                fieldName = "s_SessionGoldS"; break;
                    }
                    break;
            }

            FieldInfo countField = invType.GetField(fieldName, StaticFlags);
            if (countField != null)
            {
                int current = (int)countField.GetValue(null);
                countField.SetValue(null, current + 1);
            }

            if (tier.mesh != null)
            {
                FieldInfo meshField = invType.GetField("s_SessionNuggetMesh", StaticFlags);
                if (meshField != null && meshField.GetValue(null) == null)
                    meshField.SetValue(null, tier.mesh);
            }
            if (tier.material != null)
            {
                FieldInfo matField = invType.GetField("s_SessionNuggetMaterial", StaticFlags);
                if (matField != null && matField.GetValue(null) == null)
                    matField.SetValue(null, tier.material);
            }
            if (tier.scaleMultiplier > 0f)
            {
                FieldInfo scaleField = invType.GetField("s_SessionNuggetScale", StaticFlags);
                if (scaleField != null)
                    scaleField.SetValue(null, Mathf.Max(0.1f, tier.scaleMultiplier));
            }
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

            m_Collected = true;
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
