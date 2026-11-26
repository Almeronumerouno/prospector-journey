using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using TMPro;
using ProspectorJourney.Room;
using ProspectorJourney.Tutorial;

namespace ProspectorJourney.Gameplay.Editor
{
    /// <summary>
    /// Builds and wires water audio, riverside access, scoopable gravel banks,
    /// and starter/inventory gold-panning tools inside Assets/Prospector-journey/Gameplay/Village.unity.
    /// </summary>
    public static class VillageGameplayBuilder
    {
        private const string VillageScenePath = "Assets/Prospector-journey/Gameplay/Village.unity";
        private const string GameplayRoot = "Assets/Prospector-journey/Gameplay";
        private const string AudioDir = GameplayRoot + "/Audio";
        private const string MaterialDir = GameplayRoot + "/Materials";
        private const string RiverLoopPath = AudioDir + "/SFX_River_Flow_Loop.wav";

        private const string ShovelPrefabPath = "Assets/Prospector-journey/Tutorial/Prefabs/Tutorial_Shovel.prefab";
        private const string PanPrefabPath = "Assets/Prospector-journey/Tutorial/Prefabs/Tutorial_GoldPan.prefab";
        private const string SplashClipPath = "Assets/Assets-meet3/_Course Library/Audio/FX/SFX_Liquid_Splash.ogg";
        private const string WadingLoopClipPath = "Assets/Assets-meet3/_Course Library/Audio/FX/SFX_Loop_Liquid_Pour.ogg";

        private const string StationRootName = "[Village_River_Panning_Station]";

        [MenuItem("ProspectorJourney/Gameplay/Build Village Water & Core Gameplay")]
        public static void BuildVillageGameplayFromMenu()
        {
            BuildVillageGameplay(forceSwitchScene: false);
        }

        public static void BuildVillageGameplay(bool forceSwitchScene = true)
        {
            EnsureDirectories();
            AudioClip riverLoopClip = CreateOrUpdateRiverLoopWav(RiverLoopPath);
            SyncShovelPrefabSplashClip();

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != VillageScenePath)
            {
                if (!forceSwitchScene && scene.isDirty)
                {
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                        return;
                }
                scene = EditorSceneManager.OpenScene(VillageScenePath, OpenSceneMode.Single);
            }

            Material woodMat = GetOrCreateLitMaterial(MaterialDir + "/Mat_Village_DockWood.mat", new Color(0.45f, 0.30f, 0.18f, 1f), 0.10f);
            Material darkWoodMat = GetOrCreateLitMaterial(MaterialDir + "/Mat_Village_DarkTimber.mat", new Color(0.28f, 0.18f, 0.11f, 1f), 0.08f);
            Material sandMat = GetOrCreateLitMaterial(MaterialDir + "/Mat_Village_PaydirtSand.mat", new Color(0.49f, 0.40f, 0.27f, 1f), 0.06f);
            Material lanternGlowMat = GetOrCreateEmissiveMaterial(MaterialDir + "/Mat_Village_LanternGlow.mat", new Color(1.0f, 0.84f, 0.45f, 1f), new Color(1.0f, 0.72f, 0.28f, 1f) * 1.4f);

            WireRiverWaterAndAudio(riverLoopClip);
            WireScoopableVillageTerrain();
            BuildPanningStation(woodMat, darkWoodMat, sandMat, lanternGlowMat);
            WireInventoryStarterTools();

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            Debug.Log($"[VillageGameplayBuilder] Built Village water audio & core gameplay (saved={saved}).");
        }

        private static void EnsureDirectories()
        {
            if (!AssetDatabase.IsValidFolder(AudioDir))
                AssetDatabase.CreateFolder(GameplayRoot, "Audio");
            if (!AssetDatabase.IsValidFolder(MaterialDir))
                AssetDatabase.CreateFolder(GameplayRoot, "Materials");
        }

        private static void SyncShovelPrefabSplashClip()
        {
            AudioClip splashClip = AssetDatabase.LoadAssetAtPath<AudioClip>(SplashClipPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShovelPrefabPath);
            if (prefab == null || splashClip == null)
                return;

            GameObject contents = PrefabUtility.LoadPrefabContents(ShovelPrefabPath);
            try
            {
                var scoop = contents.GetComponent<ShovelScoopController>();
                if (scoop != null)
                {
                    SerializedObject so = new SerializedObject(scoop);
                    SerializedProperty prop = so.FindProperty("waterSplashClip");
                    if (prop != null && prop.objectReferenceValue != splashClip)
                    {
                        prop.objectReferenceValue = splashClip;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        PrefabUtility.SaveAsPrefabAsset(contents, ShovelPrefabPath);
                    }
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void WireRiverWaterAndAudio(AudioClip riverLoopClip)
        {
            GameObject river = GameObject.Find("WaterBlock_River");
            if (river == null)
            {
                Debug.LogWarning("[VillageGameplayBuilder] WaterBlock_River not found in Village scene.");
                return;
            }

            Undo.RecordObject(river, "Wire Village River Water & Audio");

            BoxCollider box = river.GetComponent<BoxCollider>();
            if (box == null)
                box = Undo.AddComponent<BoxCollider>(river);

            box.isTrigger = true;
            // WaterBlock_River mesh is 50x50 centered at origin; scale is (0.65, 1, 4.0) => 32.5m x 200m.
            box.center = new Vector3(0f, -0.35f, 0f);
            box.size = new Vector3(50f, 0.70f, 50f);

            if (river.GetComponent<WaterSurfaceVolume>() == null)
                Undo.AddComponent<WaterSurfaceVolume>(river);

            Transform oldEmitter = river.transform.Find("River_Spatial_Audio");
            if (oldEmitter != null)
                Undo.DestroyObjectImmediate(oldEmitter.gameObject);

            GameObject emitterGo = new GameObject("River_Spatial_Audio");
            emitterGo.transform.SetParent(river.transform, false);
            emitterGo.transform.position = new Vector3(-6.8f, -3.50f, -18.0f);
            Undo.RegisterCreatedObjectUndo(emitterGo, "Create River Spatial Audio");

            AudioSource audio = emitterGo.AddComponent<AudioSource>();
            audio.clip = riverLoopClip;
            audio.playOnAwake = true;
            audio.loop = true;
            audio.volume = 0.28f;
            audio.spatialBlend = 1.0f;
            audio.rolloffMode = AudioRolloffMode.Logarithmic;
            audio.minDistance = 2.5f;
            audio.maxDistance = 36.0f;
            audio.dopplerLevel = 0f;

            RiverAmbientAudio ambient = river.GetComponent<RiverAmbientAudio>();
            if (ambient == null)
                ambient = Undo.AddComponent<RiverAmbientAudio>(river);

            SerializedObject so = new SerializedObject(ambient);
            so.FindProperty("riverAudioSource").objectReferenceValue = audio;
            so.FindProperty("surfaceYOffset").floatValue = 0.05f;
            so.FindProperty("followLerpSpeed").floatValue = 12f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireScoopableVillageTerrain()
        {
            GameObject ground = GameObject.Find("ground");
            if (ground != null && ground.GetComponent<Collider>() != null && ground.GetComponent<ScoopableGround>() == null)
            {
                Undo.AddComponent<ScoopableGround>(ground);
            }
        }

        private static void BuildPanningStation(Material woodMat, Material darkWoodMat, Material sandMat, Material lanternGlowMat)
        {
            GameObject old = GameObject.Find(StationRootName);
            if (old != null)
                Undo.DestroyObjectImmediate(old);

            GameObject root = new GameObject(StationRootName);
            Undo.RegisterCreatedObjectUndo(root, "Create Village River Panning Station");

            // 1. Upper entry ramp from meadow road (X=+0.9, Y=-0.02, Z=-7.2) to cliff rim landing (X=-3.0, Y=+0.96, Z=-7.2)
            // Top Y=+0.96 clears Cliffs.010 (+0.74m) cleanly with zero grass/rock poke-through at the joint.
            Vector3 entryStart = new Vector3(0.9f, -0.02f, -7.2f);
            Vector3 entryTop = new Vector3(-3.0f, 0.96f, -7.2f);
            CreateRampSegment(root.transform, "Upper_Entry_Ramp", entryStart, entryTop, 2.0f, 0.22f, woodMat, teleportable: true);

            // 2. Upper cliff-edge landing deck spanning X=-7.5..-2.8, Z=-8.3..-6.1 at top Y=+0.96
            CreateWalkableBox(
                root.transform,
                "Upper_Cliff_Landing",
                new Vector3(-5.15f, 0.85f, -7.2f),
                new Vector3(4.7f, 0.22f, 2.2f),
                woodMat,
                teleportable: true,
                scoopable: false);

            // Solid guardrails on Upper_Cliff_Landing open edges (North, West, South-East) so player cannot walk off cliff
            CreateGuardrailSegment(root.transform, "Upper_Rail_North", new Vector3(-2.85f, 0.96f, -6.16f), new Vector3(-7.44f, 0.96f, -6.16f), 0.95f, darkWoodMat);
            CreateGuardrailSegment(root.transform, "Upper_Rail_West", new Vector3(-7.44f, 0.96f, -6.16f), new Vector3(-7.44f, 0.96f, -8.24f), 0.95f, darkWoodMat);
            CreateGuardrailSegment(root.transform, "Upper_Rail_SouthEast", new Vector3(-2.85f, 0.96f, -8.24f), new Vector3(-5.52f, 0.96f, -8.24f), 0.95f, darkWoodMat);

            // 3. Main canyon stair-ramp descending South in clear open canyon X=-6.5 from Z=-8.3 (Y=0.96) to Z=-16.4 (Y=-3.22)
            // Drop = 4.18m over 8.1m run => ~27.3 deg slope (passes FlatGroundTeleportFilter 36 deg limit cleanly).
            Vector3 rampTop = new Vector3(-6.5f, 0.96f, -8.3f);
            Vector3 rampBottom = new Vector3(-6.5f, -3.22f, -16.4f);
            CreateRampSegment(root.transform, "River_Access_Ramp", rampTop, rampBottom, 2.0f, 0.20f, woodMat, teleportable: true);

            // Solid guardrails along both sides of River_Access_Ramp
            CreateGuardrailSegment(root.transform, "Ramp_Rail_West", rampTop + new Vector3(-0.94f, 0f, 0f), rampBottom + new Vector3(-0.94f, 0f, 0f), 0.95f, darkWoodMat);
            CreateGuardrailSegment(root.transform, "Ramp_Rail_East", rampTop + new Vector3(0.94f, 0f, 0f), rampBottom + new Vector3(0.94f, 0f, 0f), 0.95f, darkWoodMat);

            // Decorative steps along ramp (non-collider so VR capsule and teleport ray hit smooth ramp surface)
            int stepCount = 14;
            for (int i = 1; i < stepCount; i++)
            {
                float t = i / (float)stepCount;
                Vector3 p = Vector3.Lerp(rampTop, rampBottom, t);
                p.y -= 0.01f;
                CreateDecorativeBox(root.transform, $"Ramp_Cleat_{i:D2}", p, new Vector3(1.80f, 0.05f, 0.14f), darkWoodMat);
            }

            // Support pilings tucked cleanly beneath upper landing and ramp underside
            CreateDecorativeBox(root.transform, "Piling_Upper_NW", new Vector3(-7.38f, -1.75f, -8.2f), new Vector3(0.18f, 5.0f, 0.18f), darkWoodMat);
            CreateDecorativeBox(root.transform, "Piling_Mid_W", new Vector3(-7.38f, -3.28f, -12.4f), new Vector3(0.18f, 3.8f, 0.18f), darkWoodMat);
            CreateDecorativeBox(root.transform, "Piling_Mid_E", new Vector3(-5.62f, -3.28f, -12.4f), new Vector3(0.18f, 3.8f, 0.18f), darkWoodMat);

            // 4. Lower Riverside Panning Dock in clear canyon basin (X=-7.7..-5.3, Z=-18.8..-16.4, top Y=-3.22m, solid pier to -4.22m)
            CreateWalkableBox(
                root.transform,
                "Village_Panning_Dock",
                new Vector3(-6.5f, -3.72f, -17.6f),
                new Vector3(2.4f, 1.00f, 2.4f),
                woodMat,
                teleportable: true,
                scoopable: false);

            // West & South-East dock rails (West edge faces Cliffs.056; South-East rail frames crate corner without clipping East rock)
            CreateGuardrailSegment(root.transform, "Dock_Rail_West", new Vector3(-7.62f, -3.22f, -16.48f), new Vector3(-7.62f, -3.22f, -18.72f), 0.90f, darkWoodMat);
            CreateGuardrailSegment(root.transform, "Dock_Rail_SouthEast", new Vector3(-5.42f, -3.22f, -18.72f), new Vector3(-6.22f, -3.22f, -18.72f), 0.90f, darkWoodMat);

            // 4b. Wide South River-Entry Apron sloping directly into open South river cove (Z=-18.74 -> -20.24, Y=-3.22 -> -4.02, ~28.1 deg)
            // Lets player walk or teleport right into knee-deep water (47cm deep) so panning height is comfortable in VR and XR Simulator.
            Vector3 apronStart = new Vector3(-6.95f, -3.22f, -18.74f);
            Vector3 apronEnd = new Vector3(-6.95f, -4.02f, -20.24f);
            CreateRampSegment(root.transform, "Village_Panning_Apron", apronStart, apronEnd, 1.44f, 0.50f, woodMat, teleportable: true, minWalkableY: -4.25f);
            for (int c = 1; c <= 3; c++)
            {
                Vector3 cp = Vector3.Lerp(apronStart, apronEnd, c / 4f);
                cp.y -= 0.01f;
                CreateDecorativeBox(root.transform, $"Apron_Cleat_{c:D2}", cp, new Vector3(1.34f, 0.04f, 0.11f), darkWoodMat);
            }

            // 4c. Solid Knee-Deep Scoopable Sandy Riverbed across open South river cove (top Y=-4.02m, 47cm below WaterBlock_River Y=-3.55m)
            CreateWalkableBox(
                root.transform,
                "Village_River_Bed",
                new Vector3(-7.55f, -4.27f, -20.75f),
                new Vector3(4.20f, 0.50f, 5.40f),
                sandMat,
                teleportable: true,
                scoopable: true,
                minWalkableY: -4.25f);

            // Invisible deep-water cove boundary colliders framing the wading pool so player never walks out into the canyon void
            CreateInvisibleBoundary(root.transform, "River_Boundary_South", new Vector3(-7.55f, -3.10f, -23.15f), new Vector3(4.40f, 2.40f, 0.30f));
            CreateInvisibleBoundary(root.transform, "River_Boundary_West", new Vector3(-9.35f, -3.10f, -20.45f), new Vector3(0.30f, 2.40f, 5.60f));
            CreateInvisibleBoundary(root.transform, "River_Boundary_NorthWest", new Vector3(-8.55f, -3.10f, -17.95f), new Vector3(1.90f, 2.40f, 0.30f));
            CreateInvisibleBoundary(root.transform, "River_Boundary_East", new Vector3(-5.85f, -3.10f, -21.00f), new Vector3(0.30f, 2.40f, 4.60f));

            CreateDecorativeBox(root.transform, "Dock_Piling_SW", new Vector3(-7.58f, -3.9f, -18.68f), new Vector3(0.20f, 1.6f, 0.20f), darkWoodMat);
            CreateDecorativeBox(root.transform, "Dock_Piling_SE", new Vector3(-5.42f, -3.9f, -18.68f), new Vector3(0.20f, 1.6f, 0.20f), darkWoodMat);
            CreateDecorativeBox(root.transform, "Dock_Piling_NW", new Vector3(-7.58f, -3.9f, -16.52f), new Vector3(0.20f, 1.6f, 0.20f), darkWoodMat);

            // 5. Dry Scoopable Paydirt Gravel Sandbar visible directly East of dock (top Y=-3.14m, slightly raised beside dock)
            GameObject sandbar = CreateWalkableBox(
                root.transform,
                "Village_River_Paydirt",
                new Vector3(-4.65f, -3.50f, -16.60f),
                new Vector3(1.50f, 0.72f, 2.00f),
                sandMat,
                teleportable: true,
                scoopable: true);
            CreateDecorativeBox(root.transform, "Paydirt_Trim_Log", new Vector3(-5.34f, -3.18f, -16.75f), new Vector3(0.10f, 0.08f, 1.15f), darkWoodMat);
            sandbar.name = "Village_River_Paydirt";

            // 6. Wooden Crate + Starter Tools (Shovel + Gold Pan) + Recovery Anchors on South-East dock corner
            Vector3 cratePos = new Vector3(-5.85f, -2.97f, -18.30f);
            CreateDecorativeBoxWithCollider(root.transform, "Dock_Tool_Crate", cratePos, new Vector3(0.72f, 0.50f, 0.72f), darkWoodMat);

            GameObject panAnchor = new GameObject("Village_Pan_RecoveryAnchor");
            panAnchor.transform.SetParent(root.transform, false);
            panAnchor.transform.position = new Vector3(-5.85f, -2.69f, -18.30f);
            panAnchor.transform.rotation = Quaternion.Euler(0f, 220f, 0f);

            GameObject shovelAnchor = new GameObject("Village_Shovel_RecoveryAnchor");
            shovelAnchor.transform.SetParent(root.transform, false);
            shovelAnchor.transform.position = new Vector3(-6.45f, -2.41f, -18.30f);
            shovelAnchor.transform.rotation = Quaternion.Euler(162f, 180f, 0f);

            InstantiateStationTool(root.transform, "Village_GoldPan", PanPrefabPath, panAnchor.transform, Vector3.one * 0.82f);
            InstantiateStationTool(root.transform, "Village_Shovel", ShovelPrefabPath, shovelAnchor.transform, Vector3.one * 3.0f);

            // 7. Dock lantern (NW corner illuminating ramp arrival, dock, paydirt & South apron without blocking walkway) & Trailhead signpost
            CreateDockLantern(root.transform, new Vector3(-7.48f, -3.22f, -16.65f), darkWoodMat, lanternGlowMat);
            CreateTrailheadSignpost(root.transform, new Vector3(1.15f, 0.0f, -5.65f), darkWoodMat, woodMat);

            // 8. Wire Wading Water Audio & Fall-Safety Respawn on Station Root
            WireWadingAndSafety(root);
        }

        private static GameObject CreateWalkableBox(
            Transform parent,
            string name,
            Vector3 centerPos,
            Vector3 size,
            Material mat,
            bool teleportable,
            bool scoopable,
            float minWalkableY = -3.45f)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = centerPos;
            go.transform.localScale = size;

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
                mr.sharedMaterial = mat;

            if (teleportable)
                ConfigureTeleportArea(go, minWalkableY);

            if (scoopable)
                go.AddComponent<ScoopableGround>();

            return go;
        }

        private static GameObject CreateRampSegment(
            Transform parent,
            string name,
            Vector3 topSurfaceStart,
            Vector3 topSurfaceEnd,
            float width,
            float thickness,
            Material mat,
            bool teleportable,
            float minWalkableY = -3.45f)
        {
            Vector3 delta = topSurfaceEnd - topSurfaceStart;
            float length = delta.magnitude;
            Vector3 midSurface = (topSurfaceStart + topSurfaceEnd) * 0.5f;

            Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);
            Vector3 center = midSurface - (rot * Vector3.up) * (thickness * 0.5f);

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rot);
            go.transform.localScale = new Vector3(width, thickness, length);

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
                mr.sharedMaterial = mat;

            if (teleportable)
                ConfigureTeleportArea(go, minWalkableY);

            return go;
        }

        private static void ConfigureTeleportArea(GameObject go, float minWalkableY = -3.45f)
        {
            var area = go.AddComponent<TeleportationArea>();
            area.interactionLayers = 1 << 31; // Teleport layer mask matches Village Ground TeleportationArea (-2147483648)

            var filter = go.AddComponent<FlatGroundTeleportFilter>();
            SerializedObject so = new SerializedObject(filter);
            so.FindProperty("maxSlopeAngle").floatValue = 36f;
            so.FindProperty("minWalkableY").floatValue = minWalkableY;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateGuardrailSegment(
            Transform parent,
            string name,
            Vector3 startBase,
            Vector3 endBase,
            float height,
            Material mat)
        {
            GameObject railRoot = new GameObject(name);
            railRoot.transform.SetParent(parent, false);

            Vector3 delta = endBase - startBase;
            float length = delta.magnitude;
            if (length < 0.05f) return;

            Quaternion slopeRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
            int postCount = Mathf.Max(2, Mathf.CeilToInt(length / 2.2f) + 1);
            for (int i = 0; i < postCount; i++)
            {
                float t = i / (float)(postCount - 1);
                Vector3 basePos = Vector3.Lerp(startBase, endBase, t);
                CreateDecorativeBox(
                    railRoot.transform,
                    $"Post_{i:D2}",
                    basePos + Vector3.up * (height * 0.5f),
                    new Vector3(0.09f, height, 0.09f),
                    mat);
            }

            Vector3 midBase = (startBase + endBase) * 0.5f;
            CreateOrientedDecorativeBox(
                railRoot.transform,
                "TopBar",
                midBase + Vector3.up * (height - 0.04f),
                slopeRot,
                new Vector3(0.08f, 0.08f, length + 0.08f),
                mat);
            CreateOrientedDecorativeBox(
                railRoot.transform,
                "MidBar",
                midBase + Vector3.up * (height * 0.52f),
                slopeRot,
                new Vector3(0.06f, 0.06f, length + 0.04f),
                mat);

            GameObject blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.name = "Rail_Collider";
            blocker.transform.SetParent(railRoot.transform, false);
            blocker.transform.SetPositionAndRotation(midBase + Vector3.up * (height * 0.55f), slopeRot);
            blocker.transform.localScale = new Vector3(0.10f, height * 1.15f, length + 0.06f);
            UnityEngine.Object.DestroyImmediate(blocker.GetComponent<MeshRenderer>());
            UnityEngine.Object.DestroyImmediate(blocker.GetComponent<MeshFilter>());
        }

        private static void CreateOrientedDecorativeBox(
            Transform parent,
            string name,
            Vector3 pos,
            Quaternion rot,
            Vector3 size,
            Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
                mr.sharedMaterial = mat;
        }

        private static void CreateInvisibleBoundary(Transform parent, string name, Vector3 centerPos, Vector3 size)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = centerPos;
            go.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            UnityEngine.Object.DestroyImmediate(go.GetComponent<MeshFilter>());
        }

        private static void WireWadingAndSafety(GameObject stationRoot)
        {
            GameObject safeAnchor = new GameObject("Village_Player_SafeAnchor");
            safeAnchor.transform.SetParent(stationRoot.transform, false);
            safeAnchor.transform.position = new Vector3(-6.50f, -3.22f, -17.45f);

            GameObject oneShotGo = new GameObject("Wading_OneShot_Audio");
            oneShotGo.transform.SetParent(stationRoot.transform, false);
            oneShotGo.transform.position = safeAnchor.transform.position;
            AudioSource oneShotSrc = oneShotGo.AddComponent<AudioSource>();
            oneShotSrc.playOnAwake = false;
            oneShotSrc.loop = false;
            oneShotSrc.spatialBlend = 0.35f;
            oneShotSrc.minDistance = 1f;
            oneShotSrc.maxDistance = 12f;

            GameObject loopGo = new GameObject("Wading_Loop_Audio");
            loopGo.transform.SetParent(stationRoot.transform, false);
            loopGo.transform.position = safeAnchor.transform.position;
            AudioSource loopSrc = loopGo.AddComponent<AudioSource>();
            loopSrc.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(WadingLoopClipPath);
            loopSrc.playOnAwake = false;
            loopSrc.loop = true;
            loopSrc.volume = 0f;
            loopSrc.spatialBlend = 0.35f;
            loopSrc.minDistance = 1f;
            loopSrc.maxDistance = 12f;

            RiverWadingAndSafety safety = stationRoot.AddComponent<RiverWadingAndSafety>();
            SerializedObject so = new SerializedObject(safety);
            so.FindProperty("safeReturnAnchor").objectReferenceValue = safeAnchor.transform;
            so.FindProperty("oneShotSource").objectReferenceValue = oneShotSrc;
            so.FindProperty("wadingLoopSource").objectReferenceValue = loopSrc;
            so.FindProperty("splashClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SplashClipPath);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateDecorativeBox(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
                mr.sharedMaterial = mat;
        }

        private static void CreateDecorativeBoxWithCollider(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
                mr.sharedMaterial = mat;
        }

        private static void InstantiateStationTool(Transform parent, string instanceName, string prefabPath, Transform anchor, Vector3 scale)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogWarning("[VillageGameplayBuilder] Missing tool prefab: " + prefabPath);
                return;
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = instanceName;
            go.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
            go.transform.localScale = scale;

            ToolRespawnGuard guard = go.GetComponent<ToolRespawnGuard>();
            if (guard != null)
            {
                SerializedObject so = new SerializedObject(guard);
                so.FindProperty("customHomeAnchor").objectReferenceValue = anchor;
                so.FindProperty("fallbackAnchorName").stringValue = anchor.name;
                so.FindProperty("resetStateOnRespawn").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void CreateDockLantern(Transform parent, Vector3 basePos, Material timberMat, Material glowMat)
        {
            CreateDecorativeBox(parent, "Dock_Lantern_Post", basePos + new Vector3(0f, 0.95f, 0f), new Vector3(0.11f, 1.9f, 0.11f), timberMat);
            CreateDecorativeBox(parent, "Dock_Lantern_Arm", basePos + new Vector3(0.22f, 1.82f, 0f), new Vector3(0.45f, 0.08f, 0.08f), timberMat);
            CreateDecorativeBox(parent, "Dock_Lantern_Lamp", basePos + new Vector3(0.38f, 1.62f, 0f), new Vector3(0.20f, 0.24f, 0.20f), glowMat);

            GameObject lightGo = new GameObject("Dock_Lantern_Light");
            lightGo.transform.SetParent(parent, false);
            lightGo.transform.position = basePos + new Vector3(0.38f, 1.58f, 0f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.80f, 0.45f);
            l.intensity = 2.5f;
            l.range = 8.5f;
        }

        private static void CreateTrailheadSignpost(Transform parent, Vector3 basePos, Material darkMat, Material woodMat)
        {
            // Post ends below the sign board so it never intersects the text face.
            CreateDecorativeBox(parent, "RiverSign_Post", basePos + new Vector3(0f, 0.56f, 0f), new Vector3(0.12f, 1.12f, 0.12f), darkMat);
            CreateDecorativeBox(parent, "RiverSign_Board", basePos + new Vector3(0f, 1.28f, 0f), new Vector3(1.02f, 0.38f, 0.07f), woodMat);

            GameObject canvasGo = new GameObject("RiverSign_Canvas");
            canvasGo.transform.SetParent(parent, false);
            canvasGo.transform.position = basePos + new Vector3(0f, 1.28f, 0.042f);
            canvasGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            Canvas c = canvasGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            RectTransform rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(960f, 340f);
            rt.localScale = Vector3.one * 0.001f;

            GameObject txtGo = new GameObject("Label");
            txtGo.transform.SetParent(canvasGo.transform, false);
            RectTransform trt = txtGo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.sizeDelta = Vector2.zero;
            TextMeshProUGUI tmp = txtGo.AddComponent<TextMeshProUGUI>();
            tmp.text = "RIVER PANNING\nDOCK ->";
            tmp.fontSize = 86f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.98f, 0.94f, 0.80f, 1f);
        }

        private static void WireInventoryStarterTools()
        {
            ProspectorInventory inv = UnityEngine.Object.FindFirstObjectByType<ProspectorInventory>(FindObjectsInactive.Include);
            if (inv == null)
            {
                Debug.LogWarning("[VillageGameplayBuilder] ProspectorInventory not found in Village.");
                return;
            }

            Transform stored = inv.transform.Find("Stored_Items_Container") ?? inv.transform.Find("[Stored_Items_Container]");
            if (stored == null)
            {
                Debug.LogWarning("[VillageGameplayBuilder] Stored_Items_Container not found under ProspectorInventory.");
                return;
            }

            GameObject shovelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShovelPrefabPath);
            GameObject panPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PanPrefabPath);
            if (shovelPrefab == null || panPrefab == null)
                return;

            for (int i = stored.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(stored.GetChild(i).gameObject);

            SpawnStoredInventoryTool(stored, "tool-shovel", shovelPrefab, Vector3.one * 3.0f, "Village_Shovel_RecoveryAnchor");
            SpawnStoredInventoryTool(stored, "Gold_Pan", panPrefab, Vector3.one * 0.82f, "Village_Pan_RecoveryAnchor");
        }

        private static void SpawnStoredInventoryTool(Transform storedContainer, string itemName, GameObject prefab, Vector3 scale, string fallbackAnchorName)
        {
            GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, storedContainer);
            item.name = itemName;
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.identity;
            item.transform.localScale = scale;
            item.SetActive(false);

            ToolRespawnGuard guard = item.GetComponent<ToolRespawnGuard>();
            if (guard != null)
            {
                SerializedObject so = new SerializedObject(guard);
                so.FindProperty("customHomeAnchor").objectReferenceValue = null;
                so.FindProperty("fallbackAnchorName").stringValue = fallbackAnchorName;
                so.FindProperty("resetStateOnRespawn").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static Material GetOrCreateLitMaterial(string assetPath, Color color, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            bool isNew = mat == null;
            if (isNew)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(lit);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetColor("_Color", color);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", smoothness);
            if (isNew) AssetDatabase.CreateAsset(mat, assetPath);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateEmissiveMaterial(string assetPath, Color baseColor, Color emission)
        {
            Material mat = GetOrCreateLitMaterial(assetPath, baseColor, 0.4f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Synthesizes a seamless 4.5-second 16-bit mono PCM flowing river loop WAV with zero seam click.
        /// </summary>
        private static AudioClip CreateOrUpdateRiverLoopWav(string assetPath)
        {
            const int sampleRate = 22050;
            const float durationSec = 4.5f;
            int totalSamples = (int)(sampleRate * durationSec);
            float[] raw = new float[totalSamples];
            System.Random rng = new System.Random(7331);

            float lpDeep = 0f;
            float lpMid = 0f;
            float trickle = 0f;

            // Extra lead-in + wrap crossfade so loop seam is completely inaudible
            int crossSamples = (int)(sampleRate * 0.4f);
            float[] ext = new float[totalSamples + crossSamples];

            for (int i = 0; i < ext.Length; i++)
            {
                double phase = (double)(i % totalSamples) / totalSamples;
                float swell = 0.78f + 0.22f * Mathf.Sin((float)(phase * Math.PI * 2.0 * 3.0))
                                    + 0.10f * Mathf.Sin((float)(phase * Math.PI * 2.0 * 7.0 + 1.1));

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lpDeep = Mathf.Lerp(lpDeep, white, 0.045f); // Deep river rumble body
                lpMid = Mathf.Lerp(lpMid, white, 0.22f);    // Flowing water body
                float midBand = lpMid - lpDeep * 0.65f;

                // Soft water babble sparkles
                trickle = Mathf.Lerp(trickle, ((float)rng.NextDouble() > 0.994f ? white * 0.5f : 0f), 0.14f);

                ext[i] = (lpDeep * 0.48f + midBand * 0.42f + trickle * 0.25f) * swell * 0.55f;
            }

            for (int i = 0; i < totalSamples; i++)
                raw[i] = ext[i];

            for (int c = 0; c < crossSamples; c++)
            {
                float w = c / (float)crossSamples; // 0 -> 1
                raw[c] = Mathf.Clamp(Mathf.Lerp(ext[totalSamples + c], raw[c], w), -1f, 1f);
            }

            string fullPath = Path.GetFullPath(assetPath);
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms, Encoding.ASCII))
            {
                int dataBytes = raw.Length * 2;
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);
                for (int i = 0; i < raw.Length; i++)
                {
                    short pcm = (short)Mathf.Clamp(Mathf.RoundToInt(raw[i] * 32767f), -32767, 32767);
                    bw.Write(pcm);
                }
                File.WriteAllBytes(fullPath, ms.ToArray());
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }
    }
}
