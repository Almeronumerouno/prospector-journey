using UnityEngine;
using UnityEditor;

namespace ProspectorJourney.Tutorial.Editor
{
    /// <summary>
    /// Exposes the linked GoldPanningConfig directly inside GoldPanController's Inspector
    /// so speed, tilt, and rarity settings can be tuned live on any pan prefab in VR PlayMode.
    /// </summary>
    [CustomEditor(typeof(GoldPanController))]
    public class GoldPanControllerEditor : UnityEditor.Editor
    {
        private UnityEditor.Editor m_ConfigEditor;
        private bool m_ShowConfig = true;

        private void OnDisable()
        {
            if (m_ConfigEditor != null)
            {
                DestroyImmediate(m_ConfigEditor);
                m_ConfigEditor = null;
            }
        }

        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();

            GoldPanController pan = (GoldPanController)target;
            if (pan.Config == null) return;

            EditorGUILayout.Space(8);
            m_ShowConfig = EditorGUILayout.Foldout(m_ShowConfig, "Tuning Thresholds & Rarity Config (Shared Asset)", true, EditorStyles.foldoutHeader);
            if (m_ShowConfig)
            {
                EditorGUI.indentLevel++;
                CreateCachedEditor(pan.Config, null, ref m_ConfigEditor);
                if (m_ConfigEditor != null)
                    m_ConfigEditor.OnInspectorGUI();
                EditorGUI.indentLevel--;
            }
        }
    }
}
