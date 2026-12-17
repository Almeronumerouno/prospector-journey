using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Transformers;
using ProspectorJourney.Gameplay;

namespace ProspectorJourney.Tutorial.Editor
{
    /// <summary>
    /// Builds all assets, URP materials, procedural low-poly meshes, placeholder WAV SFX,
    /// generic tool prefabs, and Tutorial scene wiring for the gold-panning gameplay loop.
    /// </summary>
    public static class TutorialGameplayBuilder
    {
        private const string TutorialRoot = "Assets/Prospector-journey/Tutorial";
        private const string AudioFolder = TutorialRoot + "/Audio";
        private const string MeshFolder = TutorialRoot + "/Meshes";
        private const string MaterialFolder = TutorialRoot + "/Materials";
        private const string PrefabFolder = TutorialRoot + "/Prefabs";
        private const string ConfigAssetPath = TutorialRoot + "/GoldPanningConfig.asset";

        private const string TutorialScenePath = "Assets/Prospector-journey/Tutorial/Tutorial scene.unity";

        private const string ShovelModelPath = "Assets/Prospector-journey/Room/Models/tool-shovel.fbx";
        private const string ShovelMaterialPath = "Assets/Prospector-journey/Room/Materials/Mat_Room_Colormap.mat";
        private const string PanModelPath = "Assets/Prospector-journey/Room/Models/Gold_Pan.obj";
        private const string PanMaterialPath = "Assets/Prospector-journey/Room/Materials/Mat_Room_GoldPan.mat";
        private const string GoldMaterialPath = "Assets/Prospector-journey/Room/Materials/Mat_Room_Gold.mat";

        private const string NuggetSmallPath = "Assets/Prospector-journey/Room/Models/Gold_Nugget_Small.obj";
        private const string NuggetMediumPath = "Assets/Prospector-journey/Room/Models/Gold_Nugget_Medium.obj";
        private const string NuggetLargePath = "Assets/Prospector-journey/Room/Models/Gold_Nugget_Large.obj";
        private const string CopperOreMeshPath = TutorialRoot + "/Models/Ore_Copper_Nugget.obj";
        private const string NickelOreMeshPath = TutorialRoot + "/Models/Ore_Nickel_Nugget.obj";
        private const string SilverOreMeshPath = TutorialRoot + "/Models/Ore_Silver_Nugget.obj";

        private const string AudioCourseFxFolder = "Assets/Assets-meet3/_Course Library/Audio/FX";
        private const string RiverFlowLoopPath = "Assets/Prospector-journey/Gameplay/Audio/SFX_River_Flow_Loop.wav";

        [MenuItem("ProspectorJourney/Tutorial/Build & Wire Gold Panning Gameplay")]
        public static void BuildAllFromMenu()
        {
            BuildAll();
        }

        public static void BuildAll()
        {
            EnsureFolders();

            AudioClip scrapeClip = CreateScrapePlaceholderWav(AudioFolder + "/SFX_Sand_Scrape_Placeholder.wav");
            AudioClip pourClip = CreatePourPlaceholderWav(AudioFolder + "/SFX_Sand_Pour_Placeholder.wav");

            UnityEngine.Mesh dirtMoundMesh = CreateOrReplaceAsset(BuildShovelDirtMoundMesh(), MeshFolder + "/Mesh_Shovel_DirtMound.asset");
            UnityEngine.Mesh sandPileMesh = CreateOrReplaceAsset(BuildPanSandPileMesh(), MeshFolder + "/Mesh_Pan_SandPile.asset");
            UnityEngine.Mesh swirlRingMesh = CreateOrReplaceAsset(BuildDiegeticSwirlRingMesh(), MeshFolder + "/Mesh_Diegetic_SwirlRing.asset");
            Texture2D particleTex = CreateOrReplaceAsset(BuildSoftParticleTexture(), MaterialFolder + "/Tex_SandGrain_Particle.asset");

            Material dirtMat = CreateOrReplaceLitMaterial(
                MaterialFolder + "/Mat_Dirt_Mound.mat",
                new Color(0.36f, 0.25f, 0.16f, 1f),
                metallic: 0.0f,
                smoothness: 0.08f,
                emission: Color.black);

            Material sandMat = CreateOrReplaceLitMaterial(
                MaterialFolder + "/Mat_Sand_Pan.mat",
                new Color(0.56f, 0.45f, 0.30f, 1f),
                metallic: 0.0f,
                smoothness: 0.12f,
                emission: Color.black);

            Material goldXlMat = CreateOrReplaceLitMaterial(
                MaterialFolder + "/Mat_Gold_XL.mat",
                new Color(1.0f, 0.85f, 0.26f, 1f),
                metallic: 0.72f,
                smoothness: 0.78f,
                emission: new Color(0.28f, 0.20f, 0.03f, 1f));

            Material copperMat = CreateOrReplaceLitMaterial(
                MaterialFolder + "/Mat_Ore_Copper.mat",
                new Color(0.84f, 0.44f, 0.24f, 1f),
                metallic: 0.88f,
                smoothness: 0.72f,
                emission: Color.black);

            Material nickelMat = CreateOrReplaceLitMaterial(
                MaterialFolder + "/Mat_Ore_Nickel.mat",
                new Color(0.46f, 0.47f, 0.44f, 1f),
                metallic: 0.78f,
                smoothness: 0.54f,
                emission: Color.black);

            Material silverMat = CreateOrReplaceLitMaterial(
                MaterialFolder + "/Mat_Ore_Silver.mat",
                new Color(0.90f, 0.93f, 0.96f, 1f),
                metallic: 0.94f,
                smoothness: 0.88f,
                emission: new Color(0.06f, 0.08f, 0.10f, 1f));

            Material swirlMat = CreateOrReplaceTransparentUnlitMaterial(
                MaterialFolder + "/Mat_Diegetic_SwirlRing.mat",
                new Color(0.45f, 0.90f, 1.0f, 0.45f));

            Material particleMat = CreateOrReplaceParticleMaterial(
                MaterialFolder + "/Mat_Sand_Particle.mat",
                particleTex);

            GoldPanningConfig config = BuildOrUpdateConfig(goldXlMat, copperMat, nickelMat, silverMat);

            PhysicsMaterial lowFrictionMat = new PhysicsMaterial("PhysMat_ShovelLowFriction")
            {
                dynamicFriction = 0.02f,
                staticFriction = 0.02f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            lowFrictionMat = CreateOrReplaceAsset(lowFrictionMat, MaterialFolder + "/PhysMat_ShovelLowFriction.physicMaterial");

            AssetDatabase.SaveAssets();

            GameObject shovelPrefab = BuildShovelPrefab(config, dirtMoundMesh, dirtMat, particleMat, lowFrictionMat, scrapeClip, pourClip);
            GameObject panPrefab = BuildGoldPanPrefab(config, sandPileMesh, sandMat, swirlRingMesh, swirlMat, particleMat, pourClip);

            AssetDatabase.SaveAssets();
            WireTutorialScene(shovelPrefab, panPrefab);

            Debug.Log("[TutorialGameplayBuilder] Successfully built all assets, prefabs, and Tutorial scene wiring.");
        }

        private static void EnsureFolders()
        {
            string[] folders = { "Audio", "Meshes", "Materials", "Prefabs" };
            foreach (string folder in folders)
            {
                string full = TutorialRoot + "/" + folder;
                if (!AssetDatabase.IsValidFolder(full))
                    AssetDatabase.CreateFolder(TutorialRoot, folder);
            }
        }

        private static T CreateOrReplaceAsset<T>(T newAsset, string assetPath) where T : UnityEngine.Object
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(newAsset, existing);
                UnityEngine.Object.DestroyImmediate(newAsset);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            AssetDatabase.CreateAsset(newAsset, assetPath);
            return newAsset;
        }

        private static Material CreateOrReplaceLitMaterial(string assetPath, Color baseColor, float metallic, float smoothness, Color emission)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");

            Material mat = new Material(lit);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            return CreateOrReplaceAsset(mat, assetPath);
        }

        private static Material CreateOrReplaceTransparentUnlitMaterial(string assetPath, Color baseColor)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Unlit/Color");

            Material mat = new Material(unlit);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return CreateOrReplaceAsset(mat, assetPath);
        }

        private static Material CreateOrReplaceParticleMaterial(string assetPath, Texture2D mainTex)
        {
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (pShader == null) pShader = Shader.Find("Particles/Standard Unlit");

            Material mat = new Material(pShader);
            mat.SetTexture("_BaseMap", mainTex);
            mat.SetTexture("_MainTex", mainTex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return CreateOrReplaceAsset(mat, assetPath);
        }

        private static Texture2D BuildSoftParticleTexture()
        {
            const int size = 16;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tex_SandGrain_Particle",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[size * size];
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float maxR = size * 0.45f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center) / maxR;
                    float a = Mathf.Clamp01(1f - dist * dist);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        [MenuItem("ProspectorJourney/Tutorial/Sync Multi-Metal & Zonk Rarity Assets")]
        public static void SyncMaterialRarityAssets()
        {
            EnsureFolders();

            Material goldXlMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Mat_Gold_XL.mat");
            if (goldXlMat == null)
            {
                goldXlMat = CreateOrReplaceLitMaterial(
                    MaterialFolder + "/Mat_Gold_XL.mat",
                    new Color(1.0f, 0.85f, 0.26f, 1f),
                    metallic: 0.72f,
                    smoothness: 0.78f,
                    emission: new Color(0.28f, 0.20f, 0.03f, 1f));
            }

            Material copperMat = CreateOrReplaceLitMaterial(
                MaterialFolder + "/Mat_Ore_Copper.mat",
                new Color(0.84f, 0.44f, 0.24f, 1f),
                metallic: 0.88f,
                smoothness: 0.72f,
                emission: Color.black);

            Material nickelMat = CreateOrReplaceLitMaterial(
                MaterialFolder + "/Mat_Ore_Nickel.mat",
                new Color(0.46f, 0.47f, 0.44f, 1f),
                metallic: 0.78f,
                smoothness: 0.54f,
                emission: Color.black);

            Material silverMat = CreateOrReplaceLitMaterial(
                MaterialFolder + "/Mat_Ore_Silver.mat",
                new Color(0.90f, 0.93f, 0.96f, 1f),
                metallic: 0.94f,
                smoothness: 0.88f,
                emission: new Color(0.06f, 0.08f, 0.10f, 1f));

            BuildOrUpdateConfig(goldXlMat, copperMat, nickelMat, silverMat);

            string panPrefabPath = PrefabFolder + "/Tutorial_GoldPan.prefab";
            AudioClip emptyClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioCourseFxFolder + "/SFX_UI_Game_Negative.ogg");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(panPrefabPath) != null && emptyClip != null)
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(panPrefabPath);
                try
                {
                    GoldPanController panCtrl = contents.GetComponent<GoldPanController>();
                    if (panCtrl != null)
                    {
                        SerializedObject soPan = new SerializedObject(panCtrl);
                        SerializedProperty prop = soPan.FindProperty("emptyRevealClip");
                        if (prop != null && prop.objectReferenceValue != emptyClip)
                        {
                            prop.objectReferenceValue = emptyClip;
                            soPan.ApplyModifiedPropertiesWithoutUndo();
                            PrefabUtility.SaveAsPrefabAsset(contents, panPrefabPath);
                        }
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TutorialGameplayBuilder] Synced Copper/Nickel/Silver/Gold/Zonk materials, GoldPanningConfig, and Tutorial_GoldPan prefab.");
        }

        private static GoldPanningConfig BuildOrUpdateConfig(Material goldXlMat, Material copperMat, Material nickelMat, Material silverMat)
        {
            UnityEngine.Mesh meshS = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(NuggetSmallPath);
            UnityEngine.Mesh meshM = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(NuggetMediumPath);
            UnityEngine.Mesh meshL = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(NuggetLargePath);
            UnityEngine.Mesh copperMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(CopperOreMeshPath) ?? meshS;
            UnityEngine.Mesh nickelMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(NickelOreMeshPath) ?? meshM;
            UnityEngine.Mesh silverMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(SilverOreMeshPath) ?? meshM;
            Material goldMat = AssetDatabase.LoadAssetAtPath<Material>(GoldMaterialPath);

            GoldPanningConfig cfg = AssetDatabase.LoadAssetAtPath<GoldPanningConfig>(ConfigAssetPath);
            bool isNew = cfg == null;
            if (isNew)
                cfg = ScriptableObject.CreateInstance<GoldPanningConfig>();

            cfg.materialDrops = new MaterialDropEntry[]
            {
                new MaterialDropEntry
                {
                    materialType = PanningMaterialType.Empty,
                    displayName = "Kosong (Zonk)",
                    weight = 30f,
                    mesh = null,
                    material = null,
                    scaleMultiplier = 1.0f,
                    sparkleColor = new Color(0.65f, 0.62f, 0.56f, 1f)
                },
                new MaterialDropEntry
                {
                    materialType = PanningMaterialType.Copper,
                    displayName = "Bongkahan Tembaga (Copper)",
                    weight = 28f,
                    mesh = copperMesh,
                    material = copperMat,
                    scaleMultiplier = 1.0f,
                    sparkleColor = new Color(0.90f, 0.50f, 0.26f, 1f)
                },
                new MaterialDropEntry
                {
                    materialType = PanningMaterialType.Nickel,
                    displayName = "Bongkahan Nikel (Nickel)",
                    weight = 20f,
                    mesh = nickelMesh,
                    material = nickelMat,
                    scaleMultiplier = 1.0f,
                    sparkleColor = new Color(0.75f, 0.76f, 0.72f, 1f)
                },
                new MaterialDropEntry
                {
                    materialType = PanningMaterialType.Silver,
                    displayName = "Bongkahan Perak (Silver)",
                    weight = 13f,
                    mesh = silverMesh,
                    material = silverMat,
                    scaleMultiplier = 1.0f,
                    sparkleColor = new Color(0.88f, 0.95f, 1.0f, 1f)
                },
                new MaterialDropEntry
                {
                    materialType = PanningMaterialType.Gold,
                    displayName = "Bongkahan Emas (Gold)",
                    weight = 9f,
                    mesh = meshS,
                    material = goldMat,
                    scaleMultiplier = 1.0f,
                    sparkleColor = new Color(1.0f, 0.85f, 0.25f, 1f)
                }
            };

            cfg.goldRarities = new GoldRarityTier[]
            {
                new GoldRarityTier
                {
                    materialType = PanningMaterialType.Gold,
                    size = GoldRaritySize.S,
                    displayName = "Bongkahan Emas Kecil (S)",
                    weight = 55f,
                    mesh = meshS,
                    material = goldMat,
                    scaleMultiplier = 0.90f,
                    sparkleColor = new Color(1.0f, 0.85f, 0.25f, 1f)
                },
                new GoldRarityTier
                {
                    materialType = PanningMaterialType.Gold,
                    size = GoldRaritySize.M,
                    displayName = "Bongkahan Emas Sedang (M)",
                    weight = 27f,
                    mesh = meshM,
                    material = goldMat,
                    scaleMultiplier = 1.0f,
                    sparkleColor = new Color(1.0f, 0.82f, 0.20f, 1f)
                },
                new GoldRarityTier
                {
                    materialType = PanningMaterialType.Gold,
                    size = GoldRaritySize.L,
                    displayName = "Bongkahan Emas Besar (L)",
                    weight = 14f,
                    mesh = meshL,
                    material = goldMat,
                    scaleMultiplier = 0.85f,
                    sparkleColor = new Color(1.0f, 0.78f, 0.15f, 1f)
                },
                new GoldRarityTier
                {
                    materialType = PanningMaterialType.Gold,
                    size = GoldRaritySize.XL,
                    displayName = "Bongkahan Emas Raksasa (XL)",
                    weight = 4f,
                    mesh = meshL,
                    material = goldXlMat,
                    scaleMultiplier = 1.38f,
                    sparkleColor = new Color(1.0f, 0.95f, 0.50f, 1f)
                }
            };

            if (isNew)
                AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
            else
                EditorUtility.SetDirty(cfg);

            return cfg;
        }

        private static GameObject BuildShovelPrefab(
            GoldPanningConfig config,
            UnityEngine.Mesh dirtMoundMesh,
            Material dirtMat,
            Material particleMat,
            PhysicsMaterial shovelPhysicsMat,
            AudioClip scrapeClip,
            AudioClip pourClip)
        {
            string prefabPath = PrefabFolder + "/Tutorial_Shovel.prefab";
            GameObject root = new GameObject("Tutorial_Shovel");
            try
            {
                root.transform.localScale = Vector3.one * 3f;

                UnityEngine.Mesh shovelMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(ShovelModelPath);
                Material shovelMat = AssetDatabase.LoadAssetAtPath<Material>(ShovelMaterialPath);
                if (shovelMesh == null) throw new InvalidOperationException("Failed to load shovel mesh: " + ShovelModelPath);
                if (shovelMat == null) throw new InvalidOperationException("Failed to load shovel material: " + ShovelMaterialPath);

                root.AddComponent<MeshFilter>().sharedMesh = shovelMesh;
                root.AddComponent<MeshRenderer>().sharedMaterial = shovelMat;

                BoxCollider mainCol = root.AddComponent<BoxCollider>();
                mainCol.center = new Vector3(0f, 0.145f, 0f);
                mainCol.size = new Vector3(0.08f, 0.29f, 0.035f);
                mainCol.sharedMaterial = shovelPhysicsMat;

                Rigidbody rb = root.AddComponent<Rigidbody>();
                rb.mass = 2.0f;
                rb.useGravity = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

                // Forward-down pitch (~30 deg) with +Z scoop face upright for natural VR gripping
                Transform attach1 = CreateChild(root.transform, "attach1", new Vector3(0f, 0.05f, 0f), new Vector3(300f, 0f, 180f));
                Transform attach2 = CreateChild(root.transform, "attach2", new Vector3(0f, 0.17f, 0f), new Vector3(300f, 0f, 180f));

                ProspectorJourney.Room.XRToolInteractable grab = root.AddComponent<ProspectorJourney.Room.XRToolInteractable>();
                grab.interactionLayers = (1 << 0) | (1 << 1); // Default | Tools
                grab.selectMode = InteractableSelectMode.Multiple;
                grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
                grab.attachTransform = attach1;
                grab.secondaryAttachTransform = attach2;
                grab.socketAttachTransform = root.transform;
                grab.throwOnDetach = true;
                grab.colliders.Add(mainCol);

                XRGeneralGrabTransformer transformer = root.AddComponent<XRGeneralGrabTransformer>();
                transformer.allowTwoHandedScaling = false;

                root.AddComponent<ProspectorJourney.Room.XRRestingProp>();

                Transform bladeCenter = CreateChild(root.transform, "BladeCenterPoint", new Vector3(0f, 0.245f, 0.008f), Vector3.zero);
                Transform bladeTip = CreateChild(root.transform, "BladeTipPoint", new Vector3(0f, 0.290f, 0.004f), Vector3.zero);

                GameObject triggerGo = new GameObject("BladeScoopTrigger");
                triggerGo.transform.SetParent(root.transform, false);
                triggerGo.transform.localPosition = new Vector3(0f, 0.245f, 0.005f);
                BoxCollider bladeTrigger = triggerGo.AddComponent<BoxCollider>();
                bladeTrigger.isTrigger = true;
                bladeTrigger.size = new Vector3(0.068f, 0.092f, 0.032f);

                GameObject dirtGo = new GameObject("DirtMoundVisual");
                dirtGo.transform.SetParent(root.transform, false);
                dirtGo.transform.localPosition = new Vector3(0f, 0.242f, 0.005f);
                dirtGo.AddComponent<MeshFilter>().sharedMesh = dirtMoundMesh;
                dirtGo.AddComponent<MeshRenderer>().sharedMaterial = dirtMat;
                dirtGo.SetActive(false);

                ParticleSystem scoopFx = CreateParticleChild(
                    root.transform,
                    "ScoopSandParticles",
                    new Vector3(0f, 0.255f, 0.015f),
                    particleMat,
                    new Color(0.45f, 0.33f, 0.20f, 0.90f),
                    sizeRange: new Vector2(0.018f, 0.038f),
                    speedRange: new Vector2(0.35f, 0.95f),
                    burstCount: 16,
                    rateOverTime: 0f,
                    gravity: 1.4f,
                    coneAngle: 35f);

                ParticleSystem pourFx = CreateParticleChild(
                    root.transform,
                    "PourSandParticles",
                    new Vector3(0f, 0.265f, 0.015f),
                    particleMat,
                    new Color(0.58f, 0.46f, 0.30f, 0.92f),
                    sizeRange: new Vector2(0.020f, 0.042f),
                    speedRange: new Vector2(0.15f, 0.45f),
                    burstCount: 28,
                    rateOverTime: 0f,
                    gravity: 2.2f,
                    coneAngle: 25f);

                AudioSource sfxSource = root.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.spatialBlend = 1.0f;
                sfxSource.minDistance = 0.3f;
                sfxSource.maxDistance = 8.0f;

                ShovelScoopController scoopCtrl = root.AddComponent<ShovelScoopController>();
                SerializedObject soScoop = new SerializedObject(scoopCtrl);
                soScoop.FindProperty("config").objectReferenceValue = config;
                soScoop.FindProperty("bladeCenterPoint").objectReferenceValue = bladeCenter;
                soScoop.FindProperty("bladeTipPoint").objectReferenceValue = bladeTip;
                soScoop.FindProperty("dirtMoundTransform").objectReferenceValue = dirtGo.transform;
                soScoop.FindProperty("bladeTriggerCollider").objectReferenceValue = bladeTrigger;
                soScoop.FindProperty("requireHeldToScoop").boolValue = true;
                soScoop.FindProperty("scoopSandParticles").objectReferenceValue = scoopFx;
                soScoop.FindProperty("pourSandParticles").objectReferenceValue = pourFx;
                soScoop.FindProperty("audioSource").objectReferenceValue = sfxSource;
                soScoop.FindProperty("scrapeClip").objectReferenceValue = scrapeClip;
                soScoop.FindProperty("pourClip").objectReferenceValue = pourClip;
                soScoop.FindProperty("waterSplashClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioCourseFxFolder + "/SFX_Liquid_Splash.ogg");
                soScoop.ApplyModifiedPropertiesWithoutUndo();

                ToolRespawnGuard respawn = root.AddComponent<ToolRespawnGuard>();
                SerializedObject soRespawn = new SerializedObject(respawn);
                soRespawn.FindProperty("config").objectReferenceValue = config;
                soRespawn.FindProperty("fallbackAnchorName").stringValue = "Tutorial_Shovel_RecoveryAnchor";
                soRespawn.FindProperty("resetStateOnRespawn").boolValue = true;
                soRespawn.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static GameObject BuildGoldPanPrefab(
            GoldPanningConfig config,
            UnityEngine.Mesh sandPileMesh,
            Material sandMat,
            UnityEngine.Mesh swirlRingMesh,
            Material swirlMat,
            Material particleMat,
            AudioClip pourClip)
        {
            string prefabPath = PrefabFolder + "/Tutorial_GoldPan.prefab";
            GameObject root = new GameObject("Tutorial_GoldPan");
            try
            {
                root.transform.localScale = Vector3.one * 0.82f;

                UnityEngine.Mesh panMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(PanModelPath);
                Material panMat = AssetDatabase.LoadAssetAtPath<Material>(PanMaterialPath);
                if (panMesh == null) throw new InvalidOperationException("Failed to load pan mesh: " + PanModelPath);
                if (panMat == null) throw new InvalidOperationException("Failed to load pan material: " + PanMaterialPath);

                Rigidbody rb = root.AddComponent<Rigidbody>();
                rb.mass = 1.5f;
                rb.useGravity = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

                // Keep exact "default" child naming/MeshCollider layout matching existing inventory Gold_Pan
                GameObject defaultMeshGo = new GameObject("default");
                defaultMeshGo.transform.SetParent(root.transform, false);
                defaultMeshGo.AddComponent<MeshFilter>().sharedMesh = panMesh;
                defaultMeshGo.AddComponent<MeshRenderer>().sharedMaterial = panMat;
                MeshCollider panCol = defaultMeshGo.AddComponent<MeshCollider>();
                panCol.sharedMesh = panMesh;
                panCol.convex = true;

                Transform attach1 = CreateChild(root.transform, "attach1", new Vector3(0.20f, 0.05f, 0f), Vector3.zero);
                Transform attach2 = CreateChild(root.transform, "attach2", new Vector3(-0.20f, 0.05f, 0f), Vector3.zero);

                ProspectorJourney.Room.XRToolInteractable grab = root.AddComponent<ProspectorJourney.Room.XRToolInteractable>();
                grab.interactionLayers = (1 << 0) | (1 << 1); // Default | Tools
                grab.selectMode = InteractableSelectMode.Multiple;
                grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
                grab.attachTransform = attach1;
                grab.secondaryAttachTransform = attach2;
                grab.socketAttachTransform = root.transform;
                grab.throwOnDetach = true;
                grab.colliders.Add(panCol);

                XRGeneralGrabTransformer transformer = root.AddComponent<XRGeneralGrabTransformer>();
                transformer.allowTwoHandedScaling = false;

                root.AddComponent<ProspectorJourney.Room.XRRestingProp>();

                Transform bowlCenter = CreateChild(root.transform, "BowlCenterPoint", new Vector3(0f, 0.005f, 0f), Vector3.zero);
                Transform goldSpawn = CreateChild(root.transform, "GoldSpawnPoint", new Vector3(0f, 0.022f, 0f), Vector3.zero);

                GameObject sandGo = new GameObject("SandMoundVisual");
                sandGo.transform.SetParent(root.transform, false);
                sandGo.transform.localPosition = new Vector3(0f, 0.004f, 0f);
                sandGo.AddComponent<MeshFilter>().sharedMesh = sandPileMesh;
                sandGo.AddComponent<MeshRenderer>().sharedMaterial = sandMat;
                sandGo.SetActive(false);

                GameObject swirlGo = new GameObject("DiegeticSwirlRing");
                swirlGo.transform.SetParent(root.transform, false);
                swirlGo.transform.localPosition = new Vector3(0f, 0.000f, 0f);
                swirlGo.AddComponent<MeshFilter>().sharedMesh = swirlRingMesh;
                MeshRenderer swirlRenderer = swirlGo.AddComponent<MeshRenderer>();
                swirlRenderer.sharedMaterial = swirlMat;
                swirlRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                swirlRenderer.receiveShadows = false;
                swirlGo.SetActive(false);

                ParticleSystem washFx = CreateParticleChild(
                    root.transform,
                    "WashParticles",
                    new Vector3(0f, 0.040f, 0f),
                    particleMat,
                    new Color(0.76f, 0.88f, 0.94f, 0.65f),
                    sizeRange: new Vector2(0.015f, 0.030f),
                    speedRange: new Vector2(0.10f, 0.28f),
                    burstCount: 0,
                    rateOverTime: 24f,
                    gravity: 0.4f,
                    coneAngle: 65f);

                ParticleSystem spillFx = CreateParticleChild(
                    root.transform,
                    "SpillParticles",
                    new Vector3(0f, 0.045f, 0f),
                    particleMat,
                    new Color(0.62f, 0.49f, 0.32f, 0.92f),
                    sizeRange: new Vector2(0.022f, 0.045f),
                    speedRange: new Vector2(0.45f, 1.15f),
                    burstCount: 34,
                    rateOverTime: 0f,
                    gravity: 2.0f,
                    coneAngle: 75f);

                ParticleSystem sparkleFx = CreateParticleChild(
                    root.transform,
                    "GoldSparkleParticles",
                    new Vector3(0f, 0.040f, 0f),
                    particleMat,
                    new Color(1.0f, 0.90f, 0.35f, 0.95f),
                    sizeRange: new Vector2(0.014f, 0.028f),
                    speedRange: new Vector2(0.15f, 0.45f),
                    burstCount: 18,
                    rateOverTime: 0f,
                    gravity: -0.2f,
                    coneAngle: 50f);

                AudioSource oneShot = root.AddComponent<AudioSource>();
                oneShot.playOnAwake = false;
                oneShot.spatialBlend = 1.0f;
                oneShot.minDistance = 0.3f;
                oneShot.maxDistance = 8.0f;

                GameObject washAudioGo = new GameObject("WashLoopAudio");
                washAudioGo.transform.SetParent(root.transform, false);
                AudioSource washLoop = washAudioGo.AddComponent<AudioSource>();
                washLoop.playOnAwake = false;
                washLoop.loop = true;
                washLoop.volume = 0f;
                washLoop.spatialBlend = 1.0f;
                washLoop.minDistance = 0.3f;
                washLoop.maxDistance = 8.0f;
                washLoop.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioCourseFxFolder + "/SFX_Loop_Liquid_Pour.ogg");

                AudioClip waterSplashClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioCourseFxFolder + "/SFX_Liquid_Splash.ogg");
                AudioClip spillAudioClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioCourseFxFolder + "/SFX_Impact_Heavy_1.ogg");
                AudioClip revealClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioCourseFxFolder + "/SFX_Game_Success.ogg");
                AudioClip emptyClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioCourseFxFolder + "/SFX_UI_Game_Negative.ogg");
                AudioClip collectClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioCourseFxFolder + "/SFX_UI_Game_Positive.ogg");

                GoldPanController panCtrl = root.AddComponent<GoldPanController>();
                SerializedObject soPan = new SerializedObject(panCtrl);
                soPan.FindProperty("config").objectReferenceValue = config;
                soPan.FindProperty("bowlCenterPoint").objectReferenceValue = bowlCenter;
                soPan.FindProperty("sandMoundTransform").objectReferenceValue = sandGo.transform;
                soPan.FindProperty("goldSpawnPoint").objectReferenceValue = goldSpawn;
                soPan.FindProperty("diegeticSwirlRing").objectReferenceValue = swirlGo.transform;
                soPan.FindProperty("diegeticRingRenderer").objectReferenceValue = swirlRenderer;
                soPan.FindProperty("washParticles").objectReferenceValue = washFx;
                soPan.FindProperty("spillParticles").objectReferenceValue = spillFx;
                soPan.FindProperty("goldSparkleParticles").objectReferenceValue = sparkleFx;
                soPan.FindProperty("oneShotAudio").objectReferenceValue = oneShot;
                soPan.FindProperty("washLoopAudio").objectReferenceValue = washLoop;
                soPan.FindProperty("pourReceiveClip").objectReferenceValue = pourClip;
                soPan.FindProperty("waterEnterClip").objectReferenceValue = waterSplashClip;
                soPan.FindProperty("spillClip").objectReferenceValue = spillAudioClip != null ? spillAudioClip : waterSplashClip;
                soPan.FindProperty("goldRevealClip").objectReferenceValue = revealClip;
                soPan.FindProperty("emptyRevealClip").objectReferenceValue = emptyClip;
                soPan.FindProperty("goldCollectClip").objectReferenceValue = collectClip;
                soPan.ApplyModifiedPropertiesWithoutUndo();

                ToolRespawnGuard respawn = root.AddComponent<ToolRespawnGuard>();
                SerializedObject soRespawn = new SerializedObject(respawn);
                soRespawn.FindProperty("config").objectReferenceValue = config;
                soRespawn.FindProperty("fallbackAnchorName").stringValue = "Tutorial_Pan_RecoveryAnchor";
                soRespawn.FindProperty("resetStateOnRespawn").boolValue = true;
                soRespawn.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Transform CreateChild(Transform parent, string name, Vector3 localPos, Vector3 localEuler)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            return go.transform;
        }

        private static ParticleSystem CreateParticleChild(
            Transform parent,
            string name,
            Vector3 localPos,
            Material mat,
            Color startColor,
            Vector2 sizeRange,
            Vector2 speedRange,
            int burstCount,
            float rateOverTime,
            float gravity,
            float coneAngle)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = new Vector3(-90f, 0f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = rateOverTime > 0f;
            main.duration = 0.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedRange.x, speedRange.y);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeRange.x, sizeRange.y);
            main.startColor = startColor;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = rateOverTime;
            if (burstCount > 0)
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = coneAngle;
            shape.radius = 0.04f;

            var colorOverLife = ps.colorOverLifetime;
            colorOverLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = mat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        private static void WireTutorialScene(GameObject shovelPrefab, GameObject panPrefab)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != TutorialScenePath)
                scene = EditorSceneManager.OpenScene(TutorialScenePath, OpenSceneMode.Single);

            // 1. Tag all scoopable grounds & water surface volume
            foreach (Collider col in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (col == null) continue;
                string n = col.gameObject.name;
                if (!col.isTrigger && (n.StartsWith("Ground_", StringComparison.OrdinalIgnoreCase) || string.Equals(n, "Pond_Basin", StringComparison.OrdinalIgnoreCase)))
                {
                    if (col.GetComponent<ScoopableGround>() == null)
                        col.gameObject.AddComponent<ScoopableGround>();
                }
                else if (col.isTrigger && string.Equals(n, "Pond_Water_Surface", StringComparison.OrdinalIgnoreCase))
                {
                    if (col.GetComponent<WaterSurfaceVolume>() == null)
                        col.gameObject.AddComponent<WaterSurfaceVolume>();
                }
            }

            // 2. Replace inventory tools cleanly while preserving exact Stored_Items_Container sibling indices 0 and 1
            GameObject storedContainer = GameObject.Find("Stored_Items_Container");
            if (storedContainer == null)
            {
                var inv = UnityEngine.Object.FindFirstObjectByType<ProspectorJourney.Room.ProspectorInventory>(FindObjectsInactive.Include);
                if (inv != null)
                {
                    Transform found = inv.transform.Find("Stored_Items_Container");
                    if (found != null) storedContainer = found.gameObject;
                }
            }

            if (storedContainer != null)
            {
                ReplaceStoredTool(storedContainer.transform, "tool-shovel", shovelPrefab, 0, Vector3.one * 3f);
                ReplaceStoredTool(storedContainer.transform, "Gold_Pan", panPrefab, 1, Vector3.one * 0.82f);
            }
            else
            {
                Debug.LogWarning("[TutorialGameplayBuilder] Stored_Items_Container not found!");
            }

            // 3. Ensure Tutorial_Grabbable_Props & remove legacy stray lawn pan + place 1 spare Pier test set + recovery anchors
            GameObject propsGroup = GameObject.Find("Tutorial_Grabbable_Props");
            if (propsGroup == null)
                propsGroup = new GameObject("Tutorial_Grabbable_Props");

            DestroyChildIfExists(propsGroup.transform, "Tutorial_GoldPan");

            // Remove old spare/anchor instances to stay idempotent
            DestroyChildIfExists(propsGroup.transform, "Tutorial_Pier_GoldPan");
            DestroyChildIfExists(propsGroup.transform, "Tutorial_Pier_Shovel");
            DestroyChildIfExists(propsGroup.transform, "Tutorial_Pan_RecoveryAnchor");
            DestroyChildIfExists(propsGroup.transform, "Tutorial_Shovel_RecoveryAnchor");

            float crateTopY = ProbeSurfaceY(new Vector3(8.58f, 3.0f, 0.48f), "Pier_Crate", 1.049f);
            float pierDeckY = ProbeSurfaceY(new Vector3(7.92f, 3.0f, 0.42f), "Pond_Pier", 0.440f);

            Transform panAnchor = CreateChild(propsGroup.transform, "Tutorial_Pan_RecoveryAnchor", Vector3.zero, Vector3.zero);
            panAnchor.position = new Vector3(8.58f, crateTopY + 0.010f, 0.48f);
            panAnchor.rotation = Quaternion.Euler(0f, 225f, 0f);

            GameObject pierPan = (GameObject)PrefabUtility.InstantiatePrefab(panPrefab, propsGroup.transform);
            pierPan.name = "Tutorial_Pier_GoldPan";
            pierPan.transform.position = panAnchor.position;
            pierPan.transform.rotation = panAnchor.rotation;
            pierPan.transform.localScale = Vector3.one * 0.82f;
            BindRecoveryAnchor(pierPan, panAnchor);

            // Lean spare shovel neatly against the front (-Z) side of Pier_Crate with D-handle at waist height
            Transform shovelAnchor = CreateChild(propsGroup.transform, "Tutorial_Shovel_RecoveryAnchor", Vector3.zero, Vector3.zero);
            shovelAnchor.position = new Vector3(8.42f, pierDeckY + 0.81f, -0.05f);
            shovelAnchor.rotation = Quaternion.Euler(162f, 180f, 0f);

            GameObject pierShovel = (GameObject)PrefabUtility.InstantiatePrefab(shovelPrefab, propsGroup.transform);
            pierShovel.name = "Tutorial_Pier_Shovel";
            pierShovel.transform.position = shovelAnchor.position;
            pierShovel.transform.rotation = shovelAnchor.rotation;
            pierShovel.transform.localScale = Vector3.one * 3f;
            BindRecoveryAnchor(pierShovel, shovelAnchor);

            ApplyTutorialPondAndPierPolishInternal(pierDeckY);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static void ApplyTutorialPondAndPierPolish()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != TutorialScenePath)
                scene = EditorSceneManager.OpenScene(TutorialScenePath, OpenSceneMode.Single);

            GameObject propsGroup = GameObject.Find("Tutorial_Grabbable_Props");
            if (propsGroup != null)
                DestroyChildIfExists(propsGroup.transform, "Tutorial_GoldPan");

            float pierDeckY = ProbeSurfaceY(new Vector3(7.92f, 3.0f, 0.42f), "Pond_Pier", 0.440f);
            ApplyTutorialPondAndPierPolishInternal(pierDeckY);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void ApplyTutorialPondAndPierPolishInternal(float pierDeckY)
        {
            // A. Natural pond ambient audio tracking closest pond shoreline
            GameObject pondRoot = GameObject.Find("[Tutorial_Pond]");
            GameObject waterGo = GameObject.Find("Pond_Water_Surface");
            GameObject pondAudioGo = GameObject.Find("Pond_Audio");
            AudioClip riverFlowClip = AssetDatabase.LoadAssetAtPath<AudioClip>(RiverFlowLoopPath);
            AudioClip splashClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioCourseFxFolder + "/SFX_Liquid_Splash.ogg");
            string waterFootstepsDir = "Assets/Prospector-journey/Gameplay/Audio/WaterFootsteps";
            AudioClip wadingLoopClip = AssetDatabase.LoadAssetAtPath<AudioClip>(waterFootstepsDir + "/SFX_Water_Wading_Swish_Loop.wav");
            if (wadingLoopClip == null)
                wadingLoopClip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioCourseFxFolder + "/SFX_Loop_Liquid_Pour.ogg");

            if (pondAudioGo != null)
            {
                AudioSource pondSrc = pondAudioGo.GetComponent<AudioSource>();
                if (pondSrc != null)
                {
                    if (riverFlowClip != null) pondSrc.clip = riverFlowClip;
                    pondSrc.loop = true;
                    pondSrc.playOnAwake = true;
                    pondSrc.volume = 0.22f;
                    pondSrc.spatialBlend = 0.85f;
                    pondSrc.minDistance = 2.5f;
                    pondSrc.maxDistance = 20f;
                    pondSrc.rolloffMode = AudioRolloffMode.Logarithmic;

                    if (waterGo != null)
                    {
                        RiverAmbientAudio amb = waterGo.GetComponent<RiverAmbientAudio>() ?? waterGo.AddComponent<RiverAmbientAudio>();
                        SerializedObject ambSo = new SerializedObject(amb);
                        ambSo.FindProperty("riverAudioSource").objectReferenceValue = pondSrc;
                        ambSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            // B. Pond wading audio + fall-safety respawn net on [Tutorial_Pond]
            if (pondRoot != null)
            {
                DestroyChildIfExists(pondRoot.transform, "Tutorial_Player_SafeAnchor");
                DestroyChildIfExists(pondRoot.transform, "Tutorial_Wading_OneShot_Audio");
                DestroyChildIfExists(pondRoot.transform, "Tutorial_Wading_Loop_Audio");

                GameObject safeAnchor = new GameObject("Tutorial_Player_SafeAnchor");
                safeAnchor.transform.SetParent(pondRoot.transform, false);
                safeAnchor.transform.position = new Vector3(8.55f, pierDeckY, -0.45f);

                GameObject oneShotGo = new GameObject("Tutorial_Wading_OneShot_Audio");
                oneShotGo.transform.SetParent(pondRoot.transform, false);
                oneShotGo.transform.position = safeAnchor.transform.position;
                AudioSource oneShotSrc = oneShotGo.AddComponent<AudioSource>();
                oneShotSrc.playOnAwake = false;
                oneShotSrc.loop = false;
                oneShotSrc.spatialBlend = 0.35f;
                oneShotSrc.minDistance = 1f;
                oneShotSrc.maxDistance = 12f;

                GameObject loopGo = new GameObject("Tutorial_Wading_Loop_Audio");
                loopGo.transform.SetParent(pondRoot.transform, false);
                loopGo.transform.position = safeAnchor.transform.position;
                AudioSource loopSrc = loopGo.AddComponent<AudioSource>();
                loopSrc.clip = wadingLoopClip;
                loopSrc.playOnAwake = false;
                loopSrc.loop = true;
                loopSrc.volume = 0f;
                loopSrc.spatialBlend = 0.35f;
                loopSrc.minDistance = 1f;
                loopSrc.maxDistance = 12f;

                RiverWadingAndSafety safety = pondRoot.GetComponent<RiverWadingAndSafety>() ?? pondRoot.AddComponent<RiverWadingAndSafety>();
                SerializedObject sSo = new SerializedObject(safety);
                sSo.FindProperty("safeReturnAnchor").objectReferenceValue = safeAnchor.transform;
                sSo.FindProperty("minSafePlayerY").floatValue = -3.0f;
                sSo.FindProperty("oneShotSource").objectReferenceValue = oneShotSrc;
                sSo.FindProperty("wadingLoopSource").objectReferenceValue = loopSrc;
                sSo.FindProperty("splashClip").objectReferenceValue = splashClip;
                ProspectorJourney.Gameplay.Editor.VillageGameplayBuilder.AssignWaterFootstepClips(sSo, waterFootstepsDir);
                sSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // C. Enable teleportation directly onto Pond_Pier deck (deck collider only, not lantern/crate children)
            GameObject pierGo = GameObject.Find("Pond_Pier");
            if (pierGo != null)
            {
                Collider deckCol = pierGo.GetComponent<Collider>();
                TeleportationArea tpArea = pierGo.GetComponent<TeleportationArea>() ?? pierGo.AddComponent<TeleportationArea>();
                tpArea.interactionLayers = 1 << 31; // Matches Environment2 TeleportationArea (-2147483648)
                if (deckCol != null)
                {
                    tpArea.colliders.Clear();
                    tpArea.colliders.Add(deckCol);
                }

                FlatGroundTeleportFilter flt = pierGo.GetComponent<FlatGroundTeleportFilter>() ?? pierGo.AddComponent<FlatGroundTeleportFilter>();
                SerializedObject fSo = new SerializedObject(flt);
                fSo.FindProperty("maxSlopeAngle").floatValue = 36f;
                fSo.FindProperty("minWalkableY").floatValue = -0.5f;
                fSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ReplaceStoredTool(Transform container, string targetName, GameObject prefab, int siblingIndex, Vector3 localScale)
        {
            DestroyChildIfExists(container, targetName);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, container);
            instance.name = targetName;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = localScale;
            instance.transform.SetSiblingIndex(siblingIndex);
            instance.SetActive(false);
        }

        private static void DestroyChildIfExists(Transform parent, string name)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform c = parent.GetChild(i);
                if (c != null && c.name == name)
                    UnityEngine.Object.DestroyImmediate(c.gameObject);
            }
        }

        private static void BindRecoveryAnchor(GameObject toolGo, Transform anchor)
        {
            ToolRespawnGuard guard = toolGo.GetComponent<ToolRespawnGuard>();
            if (guard == null) return;
            SerializedObject so = new SerializedObject(guard);
            so.FindProperty("customHomeAnchor").objectReferenceValue = anchor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static float ProbeSurfaceY(Vector3 origin, string expectedNameContains, float fallbackY)
        {
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 6f);
            float bestY = float.MinValue;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null || hit.collider.isTrigger) continue;
                if (hit.collider.name.IndexOf(expectedNameContains, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (hit.point.y > bestY)
                        bestY = hit.point.y;
                }
            }
            return bestY > float.MinValue ? bestY : fallbackY;
        }

        // ==================== Procedural Low-Poly Meshes ====================

        private static UnityEngine.Mesh BuildShovelDirtMoundMesh()
        {
            // Sits in local space centered on shovel blade: X width, Y along blade, +Z upward dome height
            const int rings = 3;
            const int sectors = 10;
            Vector3[] grid = new Vector3[rings * sectors];
            Vector3 peak = new Vector3(0f, 0.002f, 0.023f);

            System.Random rng = new System.Random(1729);
            for (int r = 0; r < rings; r++)
            {
                float t = (float)(r + 1) / rings; // 0.33, 0.67, 1.0 (outermost)
                float baseRadiusX = 0.029f * (1f - (1f - t) * 0.68f);
                float baseRadiusY = 0.036f * (1f - (1f - t) * 0.68f);
                float baseZ = Mathf.Lerp(0.020f, -0.0025f, Mathf.Pow(t, 1.25f));

                for (int s = 0; s < sectors; s++)
                {
                    float ang = (s / (float)sectors) * Mathf.PI * 2f;
                    float jitterR = r == rings - 1 ? 1.0f : (0.86f + (float)rng.NextDouble() * 0.24f);
                    float jitterZ = r == rings - 1 ? 0f : ((float)rng.NextDouble() - 0.5f) * 0.0045f;

                    float y = Mathf.Sin(ang) * baseRadiusY * jitterR;
                    float taper = 1f - 0.16f * Mathf.Clamp01(y / 0.036f);
                    float x = Mathf.Cos(ang) * baseRadiusX * jitterR * taper;
                    float z = baseZ + jitterZ;
                    grid[r * sectors + s] = new Vector3(x, y, z);
                }
            }

            var tris = new System.Collections.Generic.List<Vector3>(256);
            // Center cap around peak (facing +Z, counter-clockwise in XY plane seen from +Z -> right-hand? Let's enforce outward normal!)
            for (int s = 0; s < sectors; s++)
            {
                int next = (s + 1) % sectors;
                AddOutwardTri(tris, peak, grid[next], grid[s], new Vector3(0f, 0f, 1f));
            }
            for (int r = 0; r < rings - 1; r++)
            {
                int curOff = r * sectors;
                int nxtOff = (r + 1) * sectors;
                for (int s = 0; s < sectors; s++)
                {
                    int next = (s + 1) % sectors;
                    Vector3 a = grid[curOff + s];
                    Vector3 b = grid[curOff + next];
                    Vector3 c = grid[nxtOff + next];
                    Vector3 d = grid[nxtOff + s];
                    Vector3 hint = ((a + b + c + d) * 0.25f - new Vector3(0f, 0f, -0.02f)).normalized;
                    AddOutwardTri(tris, a, b, c, hint);
                    AddOutwardTri(tris, a, c, d, hint);
                }
            }

            return BuildFlatShadedMesh("Mesh_Shovel_DirtMound", tris);
        }

        private static UnityEngine.Mesh BuildPanSandPileMesh()
        {
            // Sits at GoldPan BowlCenter (Y=0): conical low-poly mound inside r=0.115m, height=0.050m
            const int rings = 4;
            const int sectors = 14;
            Vector3[] grid = new Vector3[rings * sectors];
            Vector3 peak = new Vector3(0.003f, 0.050f, -0.002f);

            System.Random rng = new System.Random(4207);
            for (int r = 0; r < rings; r++)
            {
                float t = (float)(r + 1) / rings; // 0.25 .. 1.0
                float rad = Mathf.Lerp(0.028f, 0.114f, t);
                float baseY = Mathf.Lerp(0.042f, -0.004f, Mathf.Pow(t, 1.15f));

                for (int s = 0; s < sectors; s++)
                {
                    float ang = (s / (float)sectors) * Mathf.PI * 2f;
                    float radialNoise = r == rings - 1 ? (0.96f + (float)rng.NextDouble() * 0.05f) : (0.85f + (float)rng.NextDouble() * 0.26f);
                    float yNoise = r == rings - 1 ? 0f : ((float)rng.NextDouble() - 0.5f) * 0.007f;
                    float rr = Mathf.Min(0.116f, rad * radialNoise);
                    grid[r * sectors + s] = new Vector3(Mathf.Cos(ang) * rr, baseY + yNoise, Mathf.Sin(ang) * rr);
                }
            }

            var tris = new System.Collections.Generic.List<Vector3>(512);
            for (int s = 0; s < sectors; s++)
            {
                int next = (s + 1) % sectors;
                AddOutwardTri(tris, peak, grid[s], grid[next], Vector3.up);
            }
            for (int r = 0; r < rings - 1; r++)
            {
                int curOff = r * sectors;
                int nxtOff = (r + 1) * sectors;
                for (int s = 0; s < sectors; s++)
                {
                    int next = (s + 1) % sectors;
                    Vector3 a = grid[curOff + s];
                    Vector3 b = grid[curOff + next];
                    Vector3 c = grid[nxtOff + next];
                    Vector3 d = grid[nxtOff + s];
                    Vector3 hint = ((a + b + c + d) * 0.25f - new Vector3(0f, -0.04f, 0f)).normalized;
                    AddOutwardTri(tris, a, b, c, hint);
                    AddOutwardTri(tris, a, c, d, hint);
                }
            }

            return BuildFlatShadedMesh("Mesh_Pan_SandPile", tris);
        }

        private static UnityEngine.Mesh BuildDiegeticSwirlRingMesh()
        {
            // Two opposite thin curved arrow ribbons sitting inside upper pan rim at Y = 0.050..0.0525
            var tris = new System.Collections.Generic.List<Vector3>(256);
            float yBot = 0.050f;
            float yTop = 0.0525f;
            float innerR = 0.130f;
            float outerR = 0.146f;
            const int arcSegs = 12;
            float arcRad = 112f * Mathf.Deg2Rad;

            for (int arm = 0; arm < 2; arm++)
            {
                float startAng = arm * Mathf.PI;
                for (int i = 0; i < arcSegs; i++)
                {
                    float a0 = startAng + (i / (float)arcSegs) * arcRad;
                    float a1 = startAng + ((i + 1) / (float)arcSegs) * arcRad;

                    Vector3 in0 = new Vector3(Mathf.Cos(a0) * innerR, 0f, Mathf.Sin(a0) * innerR);
                    Vector3 out0 = new Vector3(Mathf.Cos(a0) * outerR, 0f, Mathf.Sin(a0) * outerR);
                    Vector3 in1 = new Vector3(Mathf.Cos(a1) * innerR, 0f, Mathf.Sin(a1) * innerR);
                    Vector3 out1 = new Vector3(Mathf.Cos(a1) * outerR, 0f, Mathf.Sin(a1) * outerR);

                    AddThinPrismQuad(tris, in0, out0, out1, in1, yBot, yTop);
                }

                // Pointed arrowhead tangent tip continuing from end of arc
                float tipBaseAng = startAng + arcRad;
                float tipEndAng = tipBaseAng + 18f * Mathf.Deg2Rad;
                float midR = (innerR + outerR) * 0.5f;
                Vector3 headIn = new Vector3(Mathf.Cos(tipBaseAng) * (innerR - 0.008f), 0f, Mathf.Sin(tipBaseAng) * (innerR - 0.008f));
                Vector3 headOut = new Vector3(Mathf.Cos(tipBaseAng) * (outerR + 0.008f), 0f, Mathf.Sin(tipBaseAng) * (outerR + 0.008f));
                Vector3 headTip = new Vector3(Mathf.Cos(tipEndAng) * midR, 0f, Mathf.Sin(tipEndAng) * midR);

                AddOutwardTri(tris, headIn + Vector3.up * yTop, headOut + Vector3.up * yTop, headTip + Vector3.up * yTop, Vector3.up);
                AddOutwardTri(tris, headIn + Vector3.up * yBot, headOut + Vector3.up * yBot, headTip + Vector3.up * yBot, Vector3.down);
            }

            return BuildFlatShadedMesh("Mesh_Diegetic_SwirlRing", tris);
        }

        private static void AddThinPrismQuad(System.Collections.Generic.List<Vector3> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float yBot, float yTop)
        {
            Vector3 up = Vector3.up;
            AddOutwardTri(tris, a + up * yTop, b + up * yTop, c + up * yTop, Vector3.up);
            AddOutwardTri(tris, a + up * yTop, c + up * yTop, d + up * yTop, Vector3.up);

            AddOutwardTri(tris, a + up * yBot, b + up * yBot, c + up * yBot, Vector3.down);
            AddOutwardTri(tris, a + up * yBot, c + up * yBot, d + up * yBot, Vector3.down);
        }

        private static void AddOutwardTri(System.Collections.Generic.List<Vector3> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 outwardHint)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, outwardHint) >= 0f)
            {
                tris.Add(a);
                tris.Add(b);
                tris.Add(c);
            }
            else
            {
                tris.Add(a);
                tris.Add(c);
                tris.Add(b);
            }
        }

        private static UnityEngine.Mesh BuildFlatShadedMesh(string name, System.Collections.Generic.List<Vector3> verts)
        {
            int[] indices = new int[verts.Count];
            for (int i = 0; i < verts.Count; i++)
                indices[i] = i;

            UnityEngine.Mesh mesh = new UnityEngine.Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ==================== Placeholder PCM 16-bit WAV Synthesis ====================

        private static AudioClip CreateScrapePlaceholderWav(string assetPath)
        {
            const int sampleRate = 22050;
            int totalSamples = (int)(sampleRate * 0.36f);
            float[] samples = new float[totalSamples];
            System.Random rng = new System.Random(101);

            float prev = 0f;
            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)totalSamples;
                float env = Mathf.Sin(t * Mathf.PI) * (0.65f + 0.35f * Mathf.Sin(t * 36f));
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // High-pass-ish difference + grit modulation for sand-on-metal scrape
                float hp = white - prev * 0.65f;
                prev = white;
                float crunch = (i % 190 < 35) ? 1.25f : 0.75f;
                samples[i] = Mathf.Clamp(hp * env * crunch * 0.48f, -1f, 1f);
            }

            return WriteAndImportWav(assetPath, samples, sampleRate);
        }

        private static AudioClip CreatePourPlaceholderWav(string assetPath)
        {
            const int sampleRate = 22050;
            int totalSamples = (int)(sampleRate * 0.52f);
            float[] samples = new float[totalSamples];
            System.Random rng = new System.Random(202);

            float lp = 0f;
            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)totalSamples;
                float env = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI), 0.7f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.32f);
                float cascade = white - lp * 0.45f;
                samples[i] = Mathf.Clamp(cascade * env * 0.45f, -1f, 1f);
            }

            return WriteAndImportWav(assetPath, samples, sampleRate);
        }

        private static AudioClip WriteAndImportWav(string assetPath, float[] samples, int sampleRate)
        {
            string fullPath = Path.GetFullPath(assetPath);
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms, Encoding.ASCII))
            {
                int dataBytes = samples.Length * 2;
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)1); // Mono
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);
                for (int i = 0; i < samples.Length; i++)
                {
                    short pcm = (short)Mathf.Clamp(Mathf.RoundToInt(samples[i] * 32767f), -32767, 32767);
                    bw.Write(pcm);
                }
                File.WriteAllBytes(fullPath, ms.ToArray());
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }
    }
}
