using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProspectorJourney.Tutorial.Editor
{
    [InitializeOnLoad]
    public static class VRLocomotionPlayModeAuditRunnerEditor
    {
        public const string AUDIT_KEY = "ProspectorJourney_RunVRLocoAudit";
        public const string TRIGGER_FILE_NAME = ".run_loco_playmode_audit";
        private const string MAIN_MENU_SCENE_PATH = "Assets/Prospector-journey/Mainmenu/Mainmenu scene.unity";

        private static bool s_CheckedThisFrame = false;

        static VRLocomotionPlayModeAuditRunnerEditor()
        {
            EditorApplication.update += CheckTriggerFile;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void CheckTriggerFile()
        {
            if (s_CheckedThisFrame) return;
            s_CheckedThisFrame = true;

            string triggerPath = Path.Combine(Directory.GetCurrentDirectory(), TRIGGER_FILE_NAME);
            if (File.Exists(triggerPath))
            {
                try
                {
                    File.Delete(triggerPath);
                }
                catch { }

                Debug.Log("[VRLocomotionPlayModeAuditRunnerEditor] Trigger file detected! Launching VR Locomotion Play Mode Audit...");
                RunAudit();
            }
        }

        [MenuItem("ProspectorJourney/Run VR Locomotion Play Mode Audit")]
        public static void RunAudit()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != MAIN_MENU_SCENE_PATH)
            {
                Debug.Log($"[VRLocomotionPlayModeAuditRunnerEditor] Opening {MAIN_MENU_SCENE_PATH} to begin multi-scene audit...");
                activeScene = EditorSceneManager.OpenScene(MAIN_MENU_SCENE_PATH, OpenSceneMode.Single);
            }

            if (activeScene.isDirty)
            {
                EditorSceneManager.SaveScene(activeScene);
            }

            EditorPrefs.SetBool(AUDIT_KEY, true);

            if (!EditorApplication.isPlaying)
            {
                Debug.Log("[VRLocomotionPlayModeAuditRunnerEditor] Entering Play Mode...");
                EditorApplication.isPlaying = true;
            }
            else
            {
                EnsureRunnerInScene();
            }
        }

        public static void RunFromCommandLine()
        {
            EditorPrefs.SetBool("ProspectorJourney_QuitOnFinish", true);
            RunAudit();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                if (EditorPrefs.GetBool(AUDIT_KEY, false))
                {
                    EnsureRunnerInScene();
                }
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                if (EditorPrefs.GetBool(AUDIT_KEY, false))
                {
                    EditorPrefs.DeleteKey(AUDIT_KEY);
                    Debug.Log("[VRLocomotionPlayModeAuditRunnerEditor] Returned to Edit Mode. Audit complete.");

                    Scene activeScene = SceneManager.GetActiveScene();
                    if (activeScene.isDirty)
                    {
                        EditorSceneManager.SaveScene(activeScene);
                    }

                    if (EditorPrefs.GetBool("ProspectorJourney_QuitOnFinish", false))
                    {
                        EditorPrefs.DeleteKey("ProspectorJourney_QuitOnFinish");
                        Debug.Log("[VRLocomotionPlayModeAuditRunnerEditor] Quitting Unity Editor after command-line audit...");
                        EditorApplication.Exit(0);
                    }
                }
            }
        }

        private static void EnsureRunnerInScene()
        {
            var existing = Object.FindFirstObjectByType<VRLocomotionPlayModeAuditRunner>();
            if (existing == null)
            {
                var runnerGo = new GameObject("[VRLocomotionPlayModeAuditRunner]");
                runnerGo.AddComponent<VRLocomotionPlayModeAuditRunner>();
                Debug.Log("[VRLocomotionPlayModeAuditRunnerEditor] Instantiated [VRLocomotionPlayModeAuditRunner] in active Play Mode scene.");
            }
        }
    }
}
