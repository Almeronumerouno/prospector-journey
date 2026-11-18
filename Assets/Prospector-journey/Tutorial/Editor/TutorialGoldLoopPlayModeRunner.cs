using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProspectorJourney.Tutorial.Editor
{
    [InitializeOnLoad]
    public static class TutorialGoldLoopPlayModeRunner
    {
        private const string TutorialScenePath = "Assets/Prospector-journey/Tutorial/Tutorial scene.unity";
        private const string FlagPrefKey = "ProspectorJourney_RunGoldLoopPlayModeTest";

        static TutorialGoldLoopPlayModeRunner()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem("ProspectorJourney/Tutorial/Run Gold Panning PlayMode Test")]
        public static void RunTest()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.path != TutorialScenePath)
                active = EditorSceneManager.OpenScene(TutorialScenePath, OpenSceneMode.Single);

            if (active.isDirty)
                EditorSceneManager.SaveScene(active);

            EditorPrefs.SetBool(FlagPrefKey, true);
            EditorPrefs.SetBool(TutorialGoldLoopPlayModeTest.PASSED_PREF_KEY, false);
            EditorPrefs.SetString(TutorialGoldLoopPlayModeTest.RESULT_PREF_KEY, "PENDING");

            if (!EditorApplication.isPlaying)
                EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                if (!EditorPrefs.GetBool(FlagPrefKey, false))
                    return;

                GameObject go = new GameObject("__TutorialGoldLoopPlayModeTest");
                go.AddComponent<TutorialGoldLoopPlayModeTest>();
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                if (!EditorPrefs.GetBool(FlagPrefKey, false))
                    return;

                EditorPrefs.DeleteKey(FlagPrefKey);
                bool passed = EditorPrefs.GetBool(TutorialGoldLoopPlayModeTest.PASSED_PREF_KEY, false);
                string summary = EditorPrefs.GetString(TutorialGoldLoopPlayModeTest.RESULT_PREF_KEY, "NO RESULT");
                if (passed)
                    Debug.Log($"[TutorialGoldLoopPlayModeRunner] ALL CHECKS PASSED!\n{summary}");
                else
                    Debug.LogError($"[TutorialGoldLoopPlayModeRunner] TEST FAILED OR INCOMPLETE!\n{summary}");
            }
        }
    }
}
