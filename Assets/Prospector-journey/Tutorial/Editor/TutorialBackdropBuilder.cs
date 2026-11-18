using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProspectorJourney.Tutorial.Editor
{
    public static class TutorialBackdropBuilder
    {
        private const string TutorialScenePath = "Assets/Prospector-journey/Tutorial/Tutorial scene.unity";
        private const string ContainerName = "[Tutorial_Backdrop_Perimeter]";

        private static readonly string[] MountainPrefabs = new string[]
        {
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Mountain_1.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Mountain_2.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Mountain_3.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Mountain_4.prefab"
        };

        private static readonly string[] CliffPrefabs = new string[]
        {
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Cliff_1.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Cliff_2.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Cliff_3.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Cliff_4.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Cliff_5.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Cliff_6.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Cliff_7.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Cliff_8.prefab"
        };

        private static readonly string[] PineTreePrefabs = new string[]
        {
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Pine Tree_1.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Pine Tree_2.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Pine Tree_3.prefab"
        };

        private static readonly string[] RockPrefabs = new string[]
        {
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Rock_1.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Rock_2.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Rock_3.prefab",
            "Assets/OccaSoftware/Low Poly Fantasy Village/Prefabs/Rock_4.prefab"
        };

        private struct ExclusionZone
        {
            public Vector2 center;
            public float radius;
            public string name;
        }

        [MenuItem("ProspectorJourney/Tutorial/Build & Wire Mountain Backdrop")]
        public static void BuildBackdrop()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.path != TutorialScenePath)
            {
                active = EditorSceneManager.OpenScene(TutorialScenePath, OpenSceneMode.Single);
            }

            GameObject existing = GameObject.Find(ContainerName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            GameObject container = new GameObject(ContainerName);
            Undo.RegisterCreatedObjectUndo(container, "Create Mountain Backdrop Container");

            // Define protected zones around village gameplay elements
            // Any cliff or rock within these zones is strictly forbidden!
            var exclusions = new List<ExclusionZone>
            {
                new ExclusionZone { center = new Vector2(19.6f, 21.3f), radius = 10.5f, name = "House_1" },
                new ExclusionZone { center = new Vector2(26.8f, -1.0f), radius = 11.0f, name = "House_2" },
                new ExclusionZone { center = new Vector2(-7.6f, 18.4f), radius = 11.5f, name = "House_3" },
                new ExclusionZone { center = new Vector2(5.2f, -2.1f),  radius = 8.5f,  name = "Pond" },
                new ExclusionZone { center = new Vector2(22.8f, 2.3f),  radius = 6.5f,  name = "XR_Spawn" },
                new ExclusionZone { center = new Vector2(12.0f, 2.0f),  radius = 6.0f,  name = "Scoop_Test_Spot" }
            };

            Vector3 center = new Vector3(11.0f, 0.0f, 0.0f);

            // =========================================================================
            // 1. RECTANGULAR PERIMETER CANYON WALLS (Outside all village buildings)
            // =========================================================================
            // Waypoints surrounding the entire village:
            // North side: Z = 35, X from -24 to 44
            // East side:  X = 43, Z from 35 down to -32
            // South side: Z = -31, X from 43 down to -24
            // West side:  X = -24, Z from -31 up to 35
            var perimeterPoints = new List<Vector3>();

            // North wall
            for (float x = -24f; x <= 44f; x += 7.0f)
                perimeterPoints.Add(new Vector3(x, 0f, 35f));

            // East wall
            for (float z = 32f; z >= -30f; z -= 7.0f)
                perimeterPoints.Add(new Vector3(43f, 0f, z));

            // South wall
            for (float x = 40f; x >= -22f; x -= 7.0f)
                perimeterPoints.Add(new Vector3(x, 0f, -31f));

            // West wall
            for (float z = -28f; z <= 32f; z += 7.0f)
                perimeterPoints.Add(new Vector3(-24f, 0f, z));

            int cliffIdx = 0;
            foreach (var pt in perimeterPoints)
            {
                // Check if point violates any exclusion zone
                bool insideExclusion = false;
                foreach (var ex in exclusions)
                {
                    if (Vector2.Distance(new Vector2(pt.x, pt.z), ex.center) < ex.radius)
                    {
                        insideExclusion = true;
                        break;
                    }
                }
                if (insideExclusion) continue;

                // Raycast to find exact ground elevation
                float groundY = -2.5f;
                if (Physics.Raycast(new Vector3(pt.x, 60f, pt.z), Vector3.down, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
                {
                    // If it hit a house roof or pier plank, skip!
                    if (hit.collider.name.Contains("House") || hit.collider.name.Contains("Pier") || hit.collider.name.Contains("Door"))
                        continue;
                    groundY = hit.point.y;
                }

                // Spawn Cliff
                string cliffPath = CliffPrefabs[cliffIdx % CliffPrefabs.Length];
                GameObject cliffPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(cliffPath);
                if (cliffPrefab != null)
                {
                    GameObject cliffInst = (GameObject)PrefabUtility.InstantiatePrefab(cliffPrefab, container.transform);
                    // Sink base 1.8m into ground so no open gap exists underneath
                    cliffInst.transform.position = new Vector3(pt.x, groundY - 1.8f, pt.z);

                    // Face inward towards center
                    Vector3 toCenter = new Vector3(center.x - pt.x, 0f, center.z - pt.z);
                    Quaternion lookRot = Quaternion.LookRotation(toCenter, Vector3.up);
                    cliffInst.transform.rotation = lookRot * Quaternion.Euler(0f, (cliffIdx * 37f) % 30f - 15f, 0f);

                    float sx = 1.35f + ((cliffIdx % 4) * 0.12f);
                    float sy = 1.45f + ((cliffIdx % 3) * 0.15f);
                    cliffInst.transform.localScale = new Vector3(sx, sy, sx);
                }

                // Snap Pine Tree firmly onto the ground/cliff ridge using Raycast
                if (cliffIdx % 2 == 0)
                {
                    // Place tree slightly behind the cliff
                    Vector3 awayFromCenter = (new Vector3(pt.x - center.x, 0f, pt.z - center.z)).normalized;
                    float tx = pt.x + awayFromCenter.x * UnityEngine.Random.Range(3.0f, 6.0f);
                    float tz = pt.z + awayFromCenter.z * UnityEngine.Random.Range(3.0f, 6.0f);

                    // Raycast down from high above to find the EXACT solid surface
                    if (Physics.Raycast(new Vector3(tx, 70f, tz), Vector3.down, out RaycastHit treeHit, 140f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        // Firmly snap tree root to the hit point (zero floating!)
                        string treePath = PineTreePrefabs[(cliffIdx / 2) % PineTreePrefabs.Length];
                        GameObject treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(treePath);
                        if (treePrefab != null)
                        {
                            GameObject treeInst = (GameObject)PrefabUtility.InstantiatePrefab(treePrefab, container.transform);
                            treeInst.transform.position = treeHit.point; // Exactly on surface!
                            treeInst.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                            float ts = UnityEngine.Random.Range(1.1f, 1.6f);
                            treeInst.transform.localScale = new Vector3(ts, ts, ts);
                        }
                    }
                }

                cliffIdx++;
            }

            // =========================================================================
            // 2. MID CLIFF FILLERS (Radius ~45m to 60m, staggered to seal any diagonal gaps)
            // =========================================================================
            int midCount = 14;
            for (int i = 0; i < midCount; i++)
            {
                float angle = (float)i / midCount * Mathf.PI * 2f;
                float rx = 52.0f + Mathf.Cos(angle * 3f) * 6.0f;
                float rz = 58.0f + Mathf.Sin(angle * 2f) * 6.0f;

                float x = center.x + Mathf.Cos(angle) * rx;
                float z = center.z + Mathf.Sin(angle) * rz;

                float y = -3.0f;
                if (Physics.Raycast(new Vector3(x, 60f, z), Vector3.down, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
                {
                    y = hit.point.y;
                }

                string cliffPath = CliffPrefabs[(i + 4) % CliffPrefabs.Length];
                GameObject cliffPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(cliffPath);
                if (cliffPrefab != null)
                {
                    GameObject cliffInst = (GameObject)PrefabUtility.InstantiatePrefab(cliffPrefab, container.transform);
                    cliffInst.transform.position = new Vector3(x, y - 2.0f, z);
                    Vector3 toCenter = new Vector3(center.x - x, 0f, center.z - z);
                    Quaternion lookRot = Quaternion.LookRotation(toCenter, Vector3.up);
                    cliffInst.transform.rotation = lookRot * Quaternion.Euler(0f, (i * 41f) % 40f - 20f, 0f);
                    float s = UnityEngine.Random.Range(1.6f, 2.2f);
                    cliffInst.transform.localScale = new Vector3(s, s * 1.6f, s);
                }
            }

            // =========================================================================
            // 3. DISTANT MOUNTAIN HORIZON (Radius ~210m to 260m, safely out in skybox)
            // =========================================================================
            int mountainCount = 8;
            for (int i = 0; i < mountainCount; i++)
            {
                float angle = (float)i / mountainCount * Mathf.PI * 2f;
                float dist = 215.0f + Mathf.Sin(angle * 2f) * 20.0f;

                float x = center.x + Mathf.Cos(angle) * dist;
                float z = center.z + Mathf.Sin(angle) * dist;
                float y = -24.0f + Mathf.Cos(angle * 3f) * 4.0f;

                string mtnPath = MountainPrefabs[i % MountainPrefabs.Length];
                GameObject mtnPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(mtnPath);
                if (mtnPrefab != null)
                {
                    GameObject mtnInst = (GameObject)PrefabUtility.InstantiatePrefab(mtnPrefab, container.transform);
                    mtnInst.transform.position = new Vector3(x, y, z);
                    Vector3 toCenter = new Vector3(center.x - x, 0f, center.z - z);
                    Quaternion lookRot = Quaternion.LookRotation(toCenter, Vector3.up);
                    mtnInst.transform.rotation = lookRot * Quaternion.Euler(0f, (i * 51f) % 60f - 30f, 0f);

                    float ms = UnityEngine.Random.Range(1.3f, 1.7f);
                    mtnInst.transform.localScale = new Vector3(ms, ms * 1.6f, ms);
                }
            }

            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);

            Debug.Log("[TutorialBackdropBuilder] Rebuilt and saved mountain backdrop ring cleanly with raycast grounding and house safety envelopes.");
            CaptureAllAuditScreenshots();
        }

        [MenuItem("ProspectorJourney/Tutorial/Capture Mountain Backdrop Views")]
        public static void CaptureAllAuditScreenshots()
        {
            string artifactDir = "C:/Users/almer/.gemini/antigravity/brain/f44d3472-0851-4593-9fa3-dd038045a5c4";

            // 1. Check House 1: Clear view of House 1 front and sides (No clipping)
            CaptureCamera(
                new Vector3(19.7f, 2.5f, 9.5f),
                new Vector3(19.7f, 2.5f, 22.0f),
                Path.Combine(artifactDir, "check1_house1_clear.png")
            );

            // 2. Check House 2: Clear view of House 2 front and porch (No clipping)
            CaptureCamera(
                new Vector3(18.0f, 2.5f, -1.5f),
                new Vector3(27.0f, 2.5f, -1.5f),
                Path.Combine(artifactDir, "check2_house2_clear.png")
            );

            // 3. Check House 3: Clear view of House 3 front and sides (No clipping)
            CaptureCamera(
                new Vector3(-4.0f, 2.5f, 7.5f),
                new Vector3(-5.5f, 2.5f, 18.5f),
                Path.Combine(artifactDir, "check3_house3_clear.png")
            );

            // 4. Check Tree Grounding: Low angle looking at tree trunks and roots on the ridge (No floating)
            CaptureCamera(
                new Vector3(11.0f, 2.0f, -18.0f),
                new Vector3(11.0f, 3.5f, -31.0f),
                Path.Combine(artifactDir, "check4_tree_grounding.png")
            );

            // 5. Check Pond View: Standing on Pond Pier looking across water
            CaptureCamera(
                new Vector3(8.5f, 1.25f, -0.6f),
                new Vector3(-5.0f, 2.5f, -3.0f),
                Path.Combine(artifactDir, "check5_pond_view.png")
            );

            // 6. Check User Screenshot View: Standing on House 2 porch looking northwest at valley & backdrop (No void, no clipping)
            CaptureCamera(
                new Vector3(22.2f, 1.5f, 2.5f),
                new Vector3(0.0f, 1.5f, 8.0f),
                Path.Combine(artifactDir, "check6_user_spawn_view.png")
            );

            // 7. Full Valley Overhead: Bird's-eye view showing full layout and house breathing room
            CaptureCamera(
                new Vector3(11.0f, 75.0f, 0.0f),
                new Vector3(11.0f, 0.0f, 0.0f),
                Path.Combine(artifactDir, "check7_valley_overhead.png")
            );

            Debug.Log("[TutorialBackdropBuilder] All 7 audit screenshots captured successfully.");
        }

        private static void CaptureCamera(Vector3 eyePos, Vector3 lookTarget, string savePath)
        {
            GameObject camGo = new GameObject("__TempAuditCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.transform.position = eyePos;
            cam.transform.LookAt(lookTarget);
            cam.fieldOfView = 65f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 500f;

            RenderTexture rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);

            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();

            byte[] bytes = tex.EncodeToPNG();
            File.WriteAllBytes(savePath, bytes);

            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(camGo);
        }
    }
}
