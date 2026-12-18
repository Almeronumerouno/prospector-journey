using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace ProspectorJourney.UI.Editor
{
    public static class PauseMenuBuilder
    {
        private const string RoomScenePath = "Assets/Prospector-journey/Room/Room scene.unity";
        private const string TutorialScenePath = "Assets/Prospector-journey/Tutorial/Tutorial scene.unity";
        private const string VillageScenePath = "Assets/Prospector-journey/Gameplay/Village.unity";
        private const string RoomGameplayScenePath = "Assets/Prospector-journey/Gameplay/room gameplay scene.unity";
        private const string GoldBuyerRoomScenePath = "Assets/Prospector-journey/Gameplay/GoldBuyerRoom.unity";
        private const string FontPath = "Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/Oswald Bold SDF.asset";
        private const string HoverClipPath = "Assets/Assets-meet3/_Course Library/Audio/FX/SFX_UI_Click_1.ogg";
        private const string ClickClipPath = "Assets/Assets-meet3/_Course Library/Audio/FX/SFX_UI_Button_1.ogg";

        // Exact palette from Main Menu (Translucent slate glass & warm gold wireframe)
        private static readonly Color ColorBoardBg = new Color(0.08f, 0.14f, 0.20f, 0.38f);
        private static readonly Color ColorGoldBorder = new Color(0.96f, 0.82f, 0.36f, 0.88f);
        private static readonly Color ColorTitleGold = new Color(1.0f, 0.92f, 0.65f, 1.0f);
        private static readonly Color ColorSubtitleGold = new Color(0.88f, 0.78f, 0.52f, 0.92f);

        private static readonly Color ColorBtnNormal = new Color(0.10f, 0.16f, 0.22f, 0.42f);
        private static readonly Color ColorBtnHighlight = new Color(0.24f, 0.36f, 0.48f, 0.65f);
        private static readonly Color ColorBtnPressed = new Color(0.36f, 0.50f, 0.64f, 0.85f);
        private static readonly Color ColorBtnBorder = new Color(0.92f, 0.78f, 0.35f, 0.75f);
        private static readonly Color ColorBtnText = new Color(0.98f, 0.98f, 0.95f, 1.0f);

        private static readonly Color ColorArrow = new Color(1.0f, 0.82f, 0.25f, 1.0f);
        private static readonly Color ColorOptionValue = new Color(0.98f, 0.95f, 0.85f, 1.0f);
        private static readonly Color ColorOptionLabel = new Color(0.98f, 0.95f, 0.88f, 1.0f);

        [MenuItem("ProspectorJourney/Build Pause Menu in All Gameplay & Tutorial Scenes")]
        public static void BuildInAllScenes()
        {
            BuildInScene(RoomScenePath);
            BuildInScene(TutorialScenePath);
            BuildInScene(VillageScenePath);
            BuildInScene(RoomGameplayScenePath);
            BuildInScene(GoldBuyerRoomScenePath);
            Debug.Log("[PauseMenuBuilder] Successfully built Pause UI in Room, Tutorial, Village, Room Gameplay, and GoldBuyerRoom scenes!");
        }

        [MenuItem("ProspectorJourney/Build Pause Menu in Room Scene")]
        public static void BuildInRoomScene()
        {
            BuildInScene(RoomScenePath);
        }

        [MenuItem("ProspectorJourney/Build Pause Menu in Tutorial Scene")]
        public static void BuildInTutorialScene()
        {
            BuildInScene(TutorialScenePath);
        }

        public static void BuildInScene(string scenePath)
        {
            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.path != scenePath)
            {
                EditorSceneManager.OpenScene(scenePath);
                activeScene = EditorSceneManager.GetActiveScene();
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
            {
                Debug.LogError($"[PauseMenuBuilder] Font not found at {FontPath}");
                return;
            }

            AudioClip hoverClip = AssetDatabase.LoadAssetAtPath<AudioClip>(HoverClipPath);
            AudioClip clickClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClickClipPath);

            // 1. Check or create root [Pause_Menu]
            GameObject pauseRoot = GameObject.Find("[Pause_Menu]");
            if (pauseRoot == null)
            {
                pauseRoot = new GameObject("[Pause_Menu]");
            }

            // Remove existing children for clean rebuild
            for (int i = pauseRoot.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(pauseRoot.transform.GetChild(i).gameObject);
            }

            // Add PauseMenuController & AudioSource
            PauseMenuController controller = pauseRoot.GetComponent<PauseMenuController>();
            if (controller == null)
            {
                controller = pauseRoot.AddComponent<PauseMenuController>();
            }

            AudioSource audioSource = pauseRoot.GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = pauseRoot.AddComponent<AudioSource>();
            }
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            audioSource.ignoreListenerPause = true;

            // 2. Create Canvas: Pause_Canvas
            GameObject canvasObj = new GameObject("Pause_Canvas", typeof(RectTransform));
            canvasObj.transform.SetParent(pauseRoot.transform, false);
            RectTransform canvasRT = canvasObj.GetComponent<RectTransform>();
            canvasRT.sizeDelta = new Vector2(1500f, 950f);
            canvasRT.localScale = Vector3.one * 0.00165f;

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 3f;
            scaler.referencePixelsPerUnit = 100f;

            GraphicRaycaster gr = canvasObj.AddComponent<GraphicRaycaster>();
            TrackedDeviceGraphicRaycaster tdgr = canvasObj.AddComponent<TrackedDeviceGraphicRaycaster>();
            tdgr.checkFor2DOcclusion = false;

            // 3. Board Background (Translucent slate glass + warm gold wireframe)
            GameObject boardBg = new GameObject("Board_Background", typeof(RectTransform), typeof(Image));
            boardBg.transform.SetParent(canvasObj.transform, false);
            RectTransform boardRT = boardBg.GetComponent<RectTransform>();
            boardRT.anchorMin = Vector2.zero;
            boardRT.anchorMax = Vector2.one;
            boardRT.sizeDelta = Vector2.zero;
            boardRT.anchoredPosition = Vector2.zero;

            Image boardImg = boardBg.GetComponent<Image>();
            boardImg.color = ColorBoardBg;

            CreateWireframeBorder(boardBg, ColorGoldBorder, 3.5f);

            // 4. Header Section
            GameObject headerSec = new GameObject("Header_Section", typeof(RectTransform));
            headerSec.transform.SetParent(boardBg.transform, false);
            RectTransform headerRT = headerSec.GetComponent<RectTransform>();
            headerRT.anchorMin = new Vector2(0f, 1f);
            headerRT.anchorMax = new Vector2(1f, 1f);
            headerRT.pivot = new Vector2(0.5f, 1f);
            headerRT.anchoredPosition = new Vector2(0f, -25f);
            headerRT.sizeDelta = new Vector2(0f, 140f);

            // Title Text: "PROSPECTOR JOURNEY"
            GameObject titleObj = new GameObject("Title_Text", typeof(RectTransform));
            titleObj.transform.SetParent(headerSec.transform, false);
            RectTransform titleRT = titleObj.GetComponent<RectTransform>();
            titleRT.anchorMin = new Vector2(0.5f, 1f);
            titleRT.anchorMax = new Vector2(0.5f, 1f);
            titleRT.pivot = new Vector2(0.5f, 1f);
            titleRT.anchoredPosition = new Vector2(0f, 0f);
            titleRT.sizeDelta = new Vector2(1300f, 80f);

            TextMeshProUGUI titleTMP = titleObj.AddComponent<TextMeshProUGUI>();
            titleTMP.font = font;
            titleTMP.text = "PROSPECTOR JOURNEY";
            titleTMP.fontSize = 64f;
            titleTMP.fontStyle = FontStyles.Bold;
            titleTMP.color = ColorTitleGold;
            titleTMP.alignment = TextAlignmentOptions.Center;
            titleTMP.characterSpacing = 3f;

            // Subtitle Text: "VR GOLD PANNING & RIVER CLAIM SIMULATION"
            GameObject subObj = new GameObject("Subtitle_Text", typeof(RectTransform));
            subObj.transform.SetParent(headerSec.transform, false);
            RectTransform subRT = subObj.GetComponent<RectTransform>();
            subRT.anchorMin = new Vector2(0.5f, 1f);
            subRT.anchorMax = new Vector2(0.5f, 1f);
            subRT.pivot = new Vector2(0.5f, 1f);
            subRT.anchoredPosition = new Vector2(0f, -74f);
            subRT.sizeDelta = new Vector2(1300f, 40f);

            TextMeshProUGUI subTMP = subObj.AddComponent<TextMeshProUGUI>();
            subTMP.font = font;
            subTMP.text = "VR GOLD PANNING & RIVER CLAIM SIMULATION";
            subTMP.fontSize = 24f;
            subTMP.fontStyle = FontStyles.Bold;
            subTMP.color = ColorSubtitleGold;
            subTMP.alignment = TextAlignmentOptions.Center;
            subTMP.characterSpacing = 2f;

            // Horizontal Gold Divider Line
            CreateHorizontalDivider(headerSec.transform, new Vector2(0f, -125f), 1200f);

            // 5. Panels Content Container
            GameObject panelsContent = new GameObject("Panels_Content", typeof(RectTransform));
            panelsContent.transform.SetParent(boardBg.transform, false);
            RectTransform panelsRT = panelsContent.GetComponent<RectTransform>();
            panelsRT.anchorMin = Vector2.zero;
            panelsRT.anchorMax = Vector2.one;
            panelsRT.pivot = new Vector2(0.5f, 0.5f);
            panelsRT.anchoredPosition = new Vector2(0f, -65f);
            panelsRT.sizeDelta = new Vector2(-100f, -200f);

            // 6. Pause Main Panel (Resume, Game Options, Quit)
            GameObject pauseMainPanel = new GameObject("Pause_Main_Panel", typeof(RectTransform));
            pauseMainPanel.transform.SetParent(panelsContent.transform, false);
            RectTransform pmpRT = pauseMainPanel.GetComponent<RectTransform>();
            pmpRT.anchorMin = Vector2.zero;
            pmpRT.anchorMax = Vector2.one;
            pmpRT.anchoredPosition = Vector2.zero;
            pmpRT.sizeDelta = Vector2.zero;

            // Section Title: "GAME PAUSED"
            GameObject pmpTitleObj = new GameObject("Section_Title", typeof(RectTransform));
            pmpTitleObj.transform.SetParent(pauseMainPanel.transform, false);
            RectTransform pmpTitleRT = pmpTitleObj.GetComponent<RectTransform>();
            pmpTitleRT.anchorMin = new Vector2(0.5f, 1f);
            pmpTitleRT.anchorMax = new Vector2(0.5f, 1f);
            pmpTitleRT.pivot = new Vector2(0.5f, 1f);
            pmpTitleRT.anchoredPosition = new Vector2(0f, -15f);
            pmpTitleRT.sizeDelta = new Vector2(900f, 65f);

            TextMeshProUGUI pmpTitleTMP = pmpTitleObj.AddComponent<TextMeshProUGUI>();
            pmpTitleTMP.font = font;
            pmpTitleTMP.text = "GAME PAUSED";
            pmpTitleTMP.fontSize = 54f;
            pmpTitleTMP.fontStyle = FontStyles.Bold;
            pmpTitleTMP.color = ColorTitleGold;
            pmpTitleTMP.alignment = TextAlignmentOptions.Center;
            pmpTitleTMP.characterSpacing = 3f;

            // 3 Buttons: Resume, Game Options, Quit
            Button btnResume = CreateStyledButton(pauseMainPanel.transform, font, "Btn_Resume", "RESUME", new Vector2(0f, 55f));
            Button btnOptions = CreateStyledButton(pauseMainPanel.transform, font, "Btn_GameOptions", "GAME OPTIONS", new Vector2(0f, -60f));
            Button btnQuit = CreateStyledButton(pauseMainPanel.transform, font, "Btn_Quit", "QUIT TO MAIN MENU", new Vector2(0f, -175f));

            // 7. Settings Panel (Game Options - identik, plek ketiplek dengan Main Menu)
            GameObject settingsPanel = new GameObject("Settings_Panel", typeof(RectTransform));
            settingsPanel.transform.SetParent(panelsContent.transform, false);
            RectTransform spRT = settingsPanel.GetComponent<RectTransform>();
            spRT.anchorMin = Vector2.zero;
            spRT.anchorMax = Vector2.one;
            spRT.anchoredPosition = Vector2.zero;
            spRT.sizeDelta = Vector2.zero;

            // Section Title: "GAME OPTIONS"
            GameObject optTitleObj = new GameObject("Section_Title", typeof(RectTransform));
            optTitleObj.transform.SetParent(settingsPanel.transform, false);
            RectTransform optTitleRT = optTitleObj.GetComponent<RectTransform>();
            optTitleRT.anchorMin = new Vector2(0.5f, 1f);
            optTitleRT.anchorMax = new Vector2(0.5f, 1f);
            optTitleRT.pivot = new Vector2(0.5f, 1f);
            optTitleRT.anchoredPosition = new Vector2(0f, -15f);
            optTitleRT.sizeDelta = new Vector2(900f, 76f);

            TextMeshProUGUI optTitleTMP = optTitleObj.AddComponent<TextMeshProUGUI>();
            optTitleTMP.font = font;
            optTitleTMP.text = "GAME OPTIONS";
            optTitleTMP.fontSize = 58f;
            optTitleTMP.fontStyle = FontStyles.Bold;
            optTitleTMP.color = ColorTitleGold;
            optTitleTMP.alignment = TextAlignmentOptions.Center;
            optTitleTMP.characterSpacing = 3f;

            // Row 1: Turn Type
            TextMeshProUGUI turnValueText;
            Button turnPrevBtn, turnNextBtn;
            CreateOptionRow(settingsPanel.transform, font, "Row_TurnType", "TURN TYPE", "SNAP",
                "Btn_TurnPrev", "Btn_TurnNext", "Text_TurnValue",
                new Vector2(0f, 140f),
                out turnValueText, out turnPrevBtn, out turnNextBtn);

            // Row 2: Locomotion Type
            TextMeshProUGUI locoValueText;
            Button locoPrevBtn, locoNextBtn;
            CreateOptionRow(settingsPanel.transform, font, "Row_LocomotionType", "LOCOMOTION TYPE", "TELEPORT",
                "Btn_LocoPrev", "Btn_LocoNext", "Text_LocoValue",
                new Vector2(0f, 52f),
                out locoValueText, out locoPrevBtn, out locoNextBtn);

            // Row 3: Audio Volume
            TextMeshProUGUI audioValueText;
            Button audioPrevBtn, audioNextBtn;
            CreateOptionRow(settingsPanel.transform, font, "Row_AudioVolume", "AUDIO VOLUME", "100%",
                "Btn_AudioPrev", "Btn_AudioNext", "Text_AudioValue",
                new Vector2(0f, -36f),
                out audioValueText, out audioPrevBtn, out audioNextBtn);

            // Row 4: Far Grab
            TextMeshProUGUI farGrabValueText;
            Button farGrabPrevBtn, farGrabNextBtn;
            CreateOptionRow(settingsPanel.transform, font, "Row_FarGrab", "FAR GRAB", "ON",
                "Btn_FarGrabPrev", "Btn_FarGrabNext", "Text_FarGrabValue",
                new Vector2(0f, -124f),
                out farGrabValueText, out farGrabPrevBtn, out farGrabNextBtn);

            // Save and Exit Button
            GameObject saveBtnObj = new GameObject("Btn_SaveAndExit", typeof(RectTransform));
            saveBtnObj.transform.SetParent(settingsPanel.transform, false);
            RectTransform saveRT = saveBtnObj.GetComponent<RectTransform>();
            saveRT.anchorMin = new Vector2(0.5f, 0f);
            saveRT.anchorMax = new Vector2(0.5f, 0f);
            saveRT.pivot = new Vector2(0.5f, 0f);
            saveRT.anchoredPosition = new Vector2(0f, 22f);
            saveRT.sizeDelta = new Vector2(520f, 84f);

            Image saveImg = saveBtnObj.AddComponent<Image>();
            saveImg.color = ColorBtnNormal;

            Button saveBtn = saveBtnObj.AddComponent<Button>();
            var cbSave = saveBtn.colors;
            cbSave.normalColor = ColorBtnNormal;
            cbSave.highlightedColor = ColorBtnHighlight;
            cbSave.pressedColor = ColorBtnPressed;
            saveBtn.colors = cbSave;
            CreateWireframeBorder(saveBtnObj, ColorBtnBorder, 2.5f);
            saveBtnObj.AddComponent<VRButtonAudioFeedback>();

            GameObject saveLabel = new GameObject("Text", typeof(RectTransform));
            saveLabel.transform.SetParent(saveBtnObj.transform, false);
            RectTransform saveLblRT = saveLabel.GetComponent<RectTransform>();
            saveLblRT.anchorMin = Vector2.zero;
            saveLblRT.anchorMax = Vector2.one;
            saveLblRT.sizeDelta = Vector2.zero;

            TextMeshProUGUI saveTMP = saveLabel.AddComponent<TextMeshProUGUI>();
            saveTMP.font = font;
            saveTMP.text = "SAVE AND EXIT";
            saveTMP.fontSize = 42f;
            saveTMP.fontStyle = FontStyles.Bold;
            saveTMP.color = ColorTitleGold;
            saveTMP.alignment = TextAlignmentOptions.Center;
            saveTMP.characterSpacing = 2f;

            // 7b. Confirm Quit Panel (Follow-Head Confirmation Dialog with DOTween)
            GameObject confirmQuitPanel = BuildConfirmQuitPanel(panelsContent.transform, font, out Button btnConfirmYes, out Button btnConfirmCancel);

            if (canvasObj.GetComponent<CanvasGroup>() == null)
                canvasObj.AddComponent<CanvasGroup>();

            // 8. Connect Serialized Properties in PauseMenuController
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("pauseMenuCanvas").objectReferenceValue = canvasObj;
            so.FindProperty("pausePanel").objectReferenceValue = pauseMainPanel;
            so.FindProperty("settingsPanel").objectReferenceValue = settingsPanel;
            so.FindProperty("confirmQuitPanel").objectReferenceValue = confirmQuitPanel;

            so.FindProperty("btnResume").objectReferenceValue = btnResume;
            so.FindProperty("btnGameOptions").objectReferenceValue = btnOptions;
            so.FindProperty("btnQuit").objectReferenceValue = btnQuit;
            so.FindProperty("btnConfirmQuitYes").objectReferenceValue = btnConfirmYes;
            so.FindProperty("btnConfirmQuitCancel").objectReferenceValue = btnConfirmCancel;

            so.FindProperty("turnTypeText").objectReferenceValue = turnValueText;
            so.FindProperty("locomotionTypeText").objectReferenceValue = locoValueText;
            so.FindProperty("audioVolumeText").objectReferenceValue = audioValueText;
            so.FindProperty("farGrabText").objectReferenceValue = farGrabValueText;
            so.FindProperty("turnPrevButton").objectReferenceValue = turnPrevBtn;
            so.FindProperty("turnNextButton").objectReferenceValue = turnNextBtn;
            so.FindProperty("locomotionPrevButton").objectReferenceValue = locoPrevBtn;
            so.FindProperty("locomotionNextButton").objectReferenceValue = locoNextBtn;
            so.FindProperty("audioPrevButton").objectReferenceValue = audioPrevBtn;
            so.FindProperty("audioNextButton").objectReferenceValue = audioNextBtn;
            so.FindProperty("farGrabPrevButton").objectReferenceValue = farGrabPrevBtn;
            so.FindProperty("farGrabNextButton").objectReferenceValue = farGrabNextBtn;
            so.FindProperty("saveAndExitButton").objectReferenceValue = saveBtn;

            so.FindProperty("audioSource").objectReferenceValue = audioSource;
            so.FindProperty("hoverClip").objectReferenceValue = hoverClip;
            so.FindProperty("clickClip").objectReferenceValue = clickClip;

            so.FindProperty("followDistance").floatValue = 1.35f;
            so.FindProperty("heightOffset").floatValue = 0.04f;
            so.FindProperty("mainMenuScene").stringValue = "Mainmenu scene";

            so.ApplyModifiedProperties();

            // Default State: canvas inactive, pause panel active, settings & confirm panels inactive
            pauseMainPanel.SetActive(true);
            settingsPanel.SetActive(false);
            confirmQuitPanel.SetActive(false);
            canvasObj.SetActive(false);

            // 9. Build Follow-Object / Follow-Hand Pickup Info UI ONLY on Tutorial path (Tutorial scene + Room scene)
            // Keep main gameplay scenes (Village + room gameplay scene) free of floating pickup tooltips.
            bool includePickupInfo = scenePath == RoomScenePath || scenePath == TutorialScenePath;
            if (includePickupInfo)
            {
                BuildPickupInfoUIInActiveScene(font);
            }
            else
            {
                GameObject existingPickup = GameObject.Find("[Pickup_Info_UI]");
                if (existingPickup != null)
                    Object.DestroyImmediate(existingPickup);
            }

            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(pauseRoot);
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            Debug.Log($"[PauseMenuBuilder] Successfully built and saved [Pause_Menu]{(includePickupInfo ? " + [Pickup_Info_UI]" : "")} in '{scenePath}'");
        }

        private static GameObject BuildConfirmQuitPanel(Transform parent, TMP_FontAsset font, out Button confirmBtn, out Button cancelBtn)
        {
            GameObject panel = new GameObject("Confirm_Quit_Panel", typeof(RectTransform), typeof(CanvasGroup));
            panel.transform.SetParent(parent, false);
            RectTransform rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;

            // High-contrast elevated confirmation card inside the Follow-Head Pause board
            GameObject card = new GameObject("Confirm_Card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(panel.transform, false);
            RectTransform cardRT = card.GetComponent<RectTransform>();
            cardRT.anchorMin = new Vector2(0.5f, 0.5f);
            cardRT.anchorMax = new Vector2(0.5f, 0.5f);
            cardRT.pivot = new Vector2(0.5f, 0.5f);
            cardRT.anchoredPosition = new Vector2(0f, -10f);
            cardRT.sizeDelta = new Vector2(1020f, 470f);

            Image cardImg = card.GetComponent<Image>();
            cardImg.color = new Color(0.06f, 0.11f, 0.16f, 0.94f);
            cardImg.raycastTarget = false;
            CreateWireframeBorder(card, ColorGoldBorder, 3.0f);

            // Title
            GameObject titleObj = new GameObject("Confirm_Title", typeof(RectTransform));
            titleObj.transform.SetParent(card.transform, false);
            RectTransform titleRT = titleObj.GetComponent<RectTransform>();
            titleRT.anchorMin = new Vector2(0.5f, 1f);
            titleRT.anchorMax = new Vector2(0.5f, 1f);
            titleRT.pivot = new Vector2(0.5f, 1f);
            titleRT.anchoredPosition = new Vector2(0f, -34f);
            titleRT.sizeDelta = new Vector2(900f, 70f);
            TextMeshProUGUI titleTMP = titleObj.AddComponent<TextMeshProUGUI>();
            titleTMP.font = font;
            titleTMP.text = "CONFIRM QUIT";
            titleTMP.fontSize = 54f;
            titleTMP.fontStyle = FontStyles.Bold;
            titleTMP.color = ColorTitleGold;
            titleTMP.alignment = TextAlignmentOptions.Center;
            titleTMP.characterSpacing = 3f;
            titleTMP.raycastTarget = false;

            CreateHorizontalDivider(card.transform, new Vector2(0f, -112f), 840f);

            // Message Body
            GameObject bodyObj = new GameObject("Confirm_Message", typeof(RectTransform));
            bodyObj.transform.SetParent(card.transform, false);
            RectTransform bodyRT = bodyObj.GetComponent<RectTransform>();
            bodyRT.anchorMin = new Vector2(0.5f, 0.5f);
            bodyRT.anchorMax = new Vector2(0.5f, 0.5f);
            bodyRT.pivot = new Vector2(0.5f, 0.5f);
            bodyRT.anchoredPosition = new Vector2(0f, 16f);
            bodyRT.sizeDelta = new Vector2(880f, 130f);
            TextMeshProUGUI bodyTMP = bodyObj.AddComponent<TextMeshProUGUI>();
            bodyTMP.font = font;
            bodyTMP.text = "Return to Main Menu?\nUnsaved floor items in this scene will reset.";
            bodyTMP.fontSize = 36f;
            bodyTMP.color = new Color(0.96f, 0.96f, 0.93f, 1.0f);
            bodyTMP.alignment = TextAlignmentOptions.Center;
            bodyTMP.raycastTarget = false;

            // Side-by-side action buttons (60px gap)
            cancelBtn = CreateConfirmButton(
                card.transform, font, "Btn_ConfirmCancel", "CANCEL",
                new Vector2(-220f, -142f),
                new Color(0.14f, 0.21f, 0.29f, 0.96f),
                new Color(0.24f, 0.36f, 0.48f, 1.0f),
                new Color(0.32f, 0.45f, 0.58f, 1.0f));

            confirmBtn = CreateConfirmButton(
                card.transform, font, "Btn_ConfirmQuit", "YES, QUIT",
                new Vector2(220f, -142f),
                new Color(0.66f, 0.20f, 0.14f, 0.96f),
                new Color(0.80f, 0.27f, 0.19f, 1.0f),
                new Color(0.52f, 0.14f, 0.10f, 1.0f));

            return panel;
        }

        private static Button CreateConfirmButton(
            Transform parent, TMP_FontAsset font, string name, string label,
            Vector2 pos, Color normal, Color highlighted, Color pressed)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(380f, 96f);

            Image img = btnObj.AddComponent<Image>();
            img.color = normal;

            Button btn = btnObj.AddComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = normal;
            cb.highlightedColor = highlighted;
            cb.pressedColor = pressed;
            btn.colors = cb;

            CreateWireframeBorder(btnObj, ColorBtnBorder, 2.5f);
            btnObj.AddComponent<VRButtonAudioFeedback>();

            GameObject lblObj = new GameObject("Text", typeof(RectTransform));
            lblObj.transform.SetParent(btnObj.transform, false);
            RectTransform lblRT = lblObj.GetComponent<RectTransform>();
            lblRT.anchorMin = Vector2.zero;
            lblRT.anchorMax = Vector2.one;
            lblRT.sizeDelta = Vector2.zero;

            TextMeshProUGUI tmp = lblObj.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = label;
            tmp.fontSize = 42f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = ColorBtnText;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.characterSpacing = 2f;
            tmp.raycastTarget = false;

            return btn;
        }

        private static void BuildPickupInfoUIInActiveScene(TMP_FontAsset font)
        {
            GameObject root = GameObject.Find("[Pickup_Info_UI]");
            if (root == null)
                root = new GameObject("[Pickup_Info_UI]");

            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            PickupInfoFollowUI ctrl = root.GetComponent<PickupInfoFollowUI>();
            if (ctrl == null)
                ctrl = root.AddComponent<PickupInfoFollowUI>();

            GameObject canvasObj = new GameObject("PickupInfo_Canvas", typeof(RectTransform));
            canvasObj.transform.SetParent(root.transform, false);
            RectTransform canvasRT = canvasObj.GetComponent<RectTransform>();
            canvasRT.sizeDelta = new Vector2(600f, 210f);
            canvasRT.localScale = Vector3.one * 0.00085f;

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 45;

            CanvasGroup cg = canvasObj.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            GameObject cardObj = new GameObject("Card_Panel", typeof(RectTransform), typeof(Image));
            cardObj.transform.SetParent(canvasObj.transform, false);
            RectTransform cardRT = cardObj.GetComponent<RectTransform>();
            cardRT.anchorMin = Vector2.zero;
            cardRT.anchorMax = Vector2.one;
            cardRT.sizeDelta = Vector2.zero;
            cardRT.anchoredPosition = Vector2.zero;

            Image cardImg = cardObj.GetComponent<Image>();
            cardImg.color = new Color(0.07f, 0.12f, 0.17f, 0.92f);
            cardImg.raycastTarget = false;
            CreateWireframeBorder(cardObj, ColorGoldBorder, 3.0f);

            // Title (Object Name)
            GameObject titleObj = new GameObject("Header_Title", typeof(RectTransform));
            titleObj.transform.SetParent(cardObj.transform, false);
            RectTransform titleRT = titleObj.GetComponent<RectTransform>();
            titleRT.anchorMin = new Vector2(0.5f, 1f);
            titleRT.anchorMax = new Vector2(0.5f, 1f);
            titleRT.pivot = new Vector2(0.5f, 1f);
            titleRT.anchoredPosition = new Vector2(0f, -16f);
            titleRT.sizeDelta = new Vector2(560f, 54f);
            TextMeshProUGUI titleTMP = titleObj.AddComponent<TextMeshProUGUI>();
            titleTMP.font = font;
            titleTMP.text = "GOLD BAR";
            titleTMP.fontSize = 42f;
            titleTMP.enableAutoSizing = true;
            titleTMP.fontSizeMin = 24f;
            titleTMP.fontSizeMax = 42f;
            titleTMP.fontStyle = FontStyles.Bold;
            titleTMP.color = ColorTitleGold;
            titleTMP.alignment = TextAlignmentOptions.Center;
            titleTMP.characterSpacing = 2f;
            titleTMP.overflowMode = TextOverflowModes.Ellipsis;
            titleTMP.raycastTarget = false;

            // Mode Status Badge
            GameObject badgeObj = new GameObject("Mode_Badge_Bg", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(cardObj.transform, false);
            RectTransform badgeRT = badgeObj.GetComponent<RectTransform>();
            badgeRT.anchorMin = new Vector2(0.5f, 0.5f);
            badgeRT.anchorMax = new Vector2(0.5f, 0.5f);
            badgeRT.pivot = new Vector2(0.5f, 0.5f);
            badgeRT.anchoredPosition = new Vector2(0f, -4f);
            badgeRT.sizeDelta = new Vector2(490f, 50f);
            Image badgeImg = badgeObj.GetComponent<Image>();
            badgeImg.color = new Color(0.11f, 0.44f, 0.50f, 1.0f);
            badgeImg.raycastTarget = false;

            GameObject badgeLblObj = new GameObject("Mode_Badge_Text", typeof(RectTransform));
            badgeLblObj.transform.SetParent(badgeObj.transform, false);
            RectTransform badgeLblRT = badgeLblObj.GetComponent<RectTransform>();
            badgeLblRT.anchorMin = Vector2.zero;
            badgeLblRT.anchorMax = Vector2.one;
            badgeLblRT.offsetMin = new Vector2(12f, 0f);
            badgeLblRT.offsetMax = new Vector2(-12f, 0f);
            TextMeshProUGUI badgeTMP = badgeLblObj.AddComponent<TextMeshProUGUI>();
            badgeTMP.font = font;
            badgeTMP.text = "NEAR & FAR GRAB";
            badgeTMP.fontSize = 28f;
            badgeTMP.enableAutoSizing = true;
            badgeTMP.fontSizeMin = 18f;
            badgeTMP.fontSizeMax = 28f;
            badgeTMP.fontStyle = FontStyles.Bold;
            badgeTMP.color = new Color(0.98f, 0.98f, 0.96f, 1.0f);
            badgeTMP.alignment = TextAlignmentOptions.Center;
            badgeTMP.characterSpacing = 1.5f;
            badgeTMP.textWrappingMode = TextWrappingModes.NoWrap;
            badgeTMP.overflowMode = TextOverflowModes.Ellipsis;
            badgeTMP.raycastTarget = false;

            // Hint Subtitle
            GameObject hintObj = new GameObject("Hint_Text", typeof(RectTransform));
            hintObj.transform.SetParent(cardObj.transform, false);
            RectTransform hintRT = hintObj.GetComponent<RectTransform>();
            hintRT.anchorMin = new Vector2(0.5f, 0f);
            hintRT.anchorMax = new Vector2(0.5f, 0f);
            hintRT.pivot = new Vector2(0.5f, 0f);
            hintRT.anchoredPosition = new Vector2(0f, 18f);
            hintRT.sizeDelta = new Vector2(560f, 44f);
            TextMeshProUGUI hintTMP = hintObj.AddComponent<TextMeshProUGUI>();
            hintTMP.font = font;
            hintTMP.text = "L: Auto-Snap  |  R: Far Attach";
            hintTMP.fontSize = 24f;
            hintTMP.enableAutoSizing = true;
            hintTMP.fontSizeMin = 16f;
            hintTMP.fontSizeMax = 24f;
            hintTMP.color = new Color(0.92f, 0.94f, 0.95f, 0.96f);
            hintTMP.alignment = TextAlignmentOptions.Center;
            hintTMP.textWrappingMode = TextWrappingModes.NoWrap;
            hintTMP.overflowMode = TextOverflowModes.Ellipsis;
            hintTMP.raycastTarget = false;

            SerializedObject soInfo = new SerializedObject(ctrl);
            soInfo.FindProperty("infoCanvas").objectReferenceValue = canvas;
            soInfo.FindProperty("cardTransform").objectReferenceValue = cardRT;
            soInfo.FindProperty("canvasGroup").objectReferenceValue = cg;
            soInfo.FindProperty("titleText").objectReferenceValue = titleTMP;
            soInfo.FindProperty("badgeBackground").objectReferenceValue = badgeImg;
            soInfo.FindProperty("badgeText").objectReferenceValue = badgeTMP;
            soInfo.FindProperty("hintText").objectReferenceValue = hintTMP;
            soInfo.ApplyModifiedPropertiesWithoutUndo();

            canvasObj.SetActive(false);
            EditorUtility.SetDirty(ctrl);
            EditorUtility.SetDirty(root);
        }

        private static Button CreateStyledButton(Transform parent, TMP_FontAsset font, string name, string labelText, Vector2 pos)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(840f, 92f);

            Image img = btnObj.AddComponent<Image>();
            img.color = ColorBtnNormal;

            Button btn = btnObj.AddComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = ColorBtnNormal;
            cb.highlightedColor = ColorBtnHighlight;
            cb.pressedColor = ColorBtnPressed;
            btn.colors = cb;

            CreateWireframeBorder(btnObj, ColorBtnBorder, 2.0f);
            btnObj.AddComponent<VRButtonAudioFeedback>();

            GameObject labelObj = new GameObject("Text", typeof(RectTransform));
            labelObj.transform.SetParent(btnObj.transform, false);
            RectTransform lblRT = labelObj.GetComponent<RectTransform>();
            lblRT.anchorMin = Vector2.zero;
            lblRT.anchorMax = Vector2.one;
            lblRT.sizeDelta = Vector2.zero;

            TextMeshProUGUI tmp = labelObj.AddComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.text = labelText;
            tmp.fontSize = 46f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = ColorBtnText;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.characterSpacing = 2f;

            return btn;
        }

        private static void CreateOptionRow(Transform parent, TMP_FontAsset font, string name, string labelText, string defaultValue,
            string prevBtnName, string nextBtnName, string valTextName,
            Vector2 localPos, out TextMeshProUGUI valueText, out Button prevBtn, out Button nextBtn)
        {
            GameObject rowObj = new GameObject(name, typeof(RectTransform));
            rowObj.transform.SetParent(parent, false);
            RectTransform rowRT = rowObj.GetComponent<RectTransform>();
            rowRT.anchorMin = new Vector2(0.5f, 0.5f);
            rowRT.anchorMax = new Vector2(0.5f, 0.5f);
            rowRT.pivot = new Vector2(0.5f, 0.5f);
            rowRT.anchoredPosition = localPos;
            rowRT.sizeDelta = new Vector2(1040f, 80f);

            Image rowImg = rowObj.AddComponent<Image>();
            rowImg.color = new Color(0f, 0f, 0f, 0f);

            // Left Label
            GameObject labelObj = new GameObject("Label", typeof(RectTransform));
            labelObj.transform.SetParent(rowObj.transform, false);
            RectTransform labelRT = labelObj.GetComponent<RectTransform>();
            labelRT.anchorMin = new Vector2(0f, 0.5f);
            labelRT.anchorMax = new Vector2(0f, 0.5f);
            labelRT.pivot = new Vector2(0f, 0.5f);
            labelRT.anchoredPosition = new Vector2(35f, 0f);
            labelRT.sizeDelta = new Vector2(480f, 70f);

            TextMeshProUGUI labelTMP = labelObj.AddComponent<TextMeshProUGUI>();
            labelTMP.font = font;
            labelTMP.text = labelText;
            labelTMP.fontSize = 46f;
            labelTMP.fontStyle = FontStyles.Bold;
            labelTMP.color = ColorOptionLabel;
            labelTMP.alignment = TextAlignmentOptions.MidlineLeft;

            // Selector Container
            GameObject selectorObj = new GameObject("Selector_Group", typeof(RectTransform));
            selectorObj.transform.SetParent(rowObj.transform, false);
            RectTransform selRT = selectorObj.GetComponent<RectTransform>();
            selRT.anchorMin = new Vector2(1f, 0.5f);
            selRT.anchorMax = new Vector2(1f, 0.5f);
            selRT.pivot = new Vector2(1f, 0.5f);
            selRT.anchoredPosition = new Vector2(-25f, 0f);
            selRT.sizeDelta = new Vector2(480f, 80f);

            Image selImg = selectorObj.AddComponent<Image>();
            selImg.color = new Color(0f, 0f, 0f, 0f);

            // Prev Button (<)
            GameObject prevBtnObj = new GameObject(prevBtnName, typeof(RectTransform));
            prevBtnObj.transform.SetParent(selectorObj.transform, false);
            RectTransform prevRT = prevBtnObj.GetComponent<RectTransform>();
            prevRT.anchorMin = new Vector2(0f, 0.5f);
            prevRT.anchorMax = new Vector2(0f, 0.5f);
            prevRT.pivot = new Vector2(0f, 0.5f);
            prevRT.anchoredPosition = new Vector2(36f, 0f);
            prevRT.sizeDelta = new Vector2(64f, 64f);

            Image prevImg = prevBtnObj.AddComponent<Image>();
            prevImg.color = new Color(0f, 0f, 0f, 0f);

            prevBtn = prevBtnObj.AddComponent<Button>();
            var cbPrev = prevBtn.colors;
            cbPrev.normalColor = new Color(0f, 0f, 0f, 0f);
            cbPrev.highlightedColor = new Color(1f, 1f, 1f, 0.15f);
            cbPrev.pressedColor = new Color(1f, 1f, 1f, 0.30f);
            prevBtn.colors = cbPrev;
            prevBtnObj.AddComponent<VRButtonAudioFeedback>();

            GameObject prevLabel = new GameObject("Arrow", typeof(RectTransform));
            prevLabel.transform.SetParent(prevBtnObj.transform, false);
            RectTransform prevLblRT = prevLabel.GetComponent<RectTransform>();
            prevLblRT.anchorMin = Vector2.zero;
            prevLblRT.anchorMax = Vector2.one;
            prevLblRT.sizeDelta = Vector2.zero;
            TextMeshProUGUI prevTMP = prevLabel.AddComponent<TextMeshProUGUI>();
            prevTMP.font = font;
            prevTMP.text = "<";
            prevTMP.fontSize = 50f;
            prevTMP.fontStyle = FontStyles.Bold;
            prevTMP.color = ColorArrow;
            prevTMP.alignment = TextAlignmentOptions.Center;

            // Value Text
            GameObject valObj = new GameObject(valTextName, typeof(RectTransform));
            valObj.transform.SetParent(selectorObj.transform, false);
            RectTransform valRT = valObj.GetComponent<RectTransform>();
            valRT.anchorMin = new Vector2(0.5f, 0.5f);
            valRT.anchorMax = new Vector2(0.5f, 0.5f);
            valRT.pivot = new Vector2(0.5f, 0.5f);
            valRT.anchoredPosition = Vector2.zero;
            valRT.sizeDelta = new Vector2(320f, 70f);

            valueText = valObj.AddComponent<TextMeshProUGUI>();
            valueText.font = font;
            valueText.text = defaultValue;
            valueText.fontSize = 44f;
            valueText.fontStyle = FontStyles.Bold;
            valueText.color = ColorOptionValue;
            valueText.alignment = TextAlignmentOptions.Center;

            // Next Button (>)
            GameObject nextBtnObj = new GameObject(nextBtnName, typeof(RectTransform));
            nextBtnObj.transform.SetParent(selectorObj.transform, false);
            RectTransform nextRT = nextBtnObj.GetComponent<RectTransform>();
            nextRT.anchorMin = new Vector2(1f, 0.5f);
            nextRT.anchorMax = new Vector2(1f, 0.5f);
            nextRT.pivot = new Vector2(1f, 0.5f);
            nextRT.anchoredPosition = new Vector2(-36f, 0f);
            nextRT.sizeDelta = new Vector2(64f, 64f);

            Image nextImg = nextBtnObj.AddComponent<Image>();
            nextImg.color = new Color(0f, 0f, 0f, 0f);

            nextBtn = nextBtnObj.AddComponent<Button>();
            var cbNext = nextBtn.colors;
            cbNext.normalColor = new Color(0f, 0f, 0f, 0f);
            cbNext.highlightedColor = new Color(1f, 1f, 1f, 0.15f);
            cbNext.pressedColor = new Color(1f, 1f, 1f, 0.30f);
            nextBtn.colors = cbNext;
            nextBtnObj.AddComponent<VRButtonAudioFeedback>();

            GameObject nextLabel = new GameObject("Arrow", typeof(RectTransform));
            nextLabel.transform.SetParent(nextBtnObj.transform, false);
            RectTransform nextLblRT = nextLabel.GetComponent<RectTransform>();
            nextLblRT.anchorMin = Vector2.zero;
            nextLblRT.anchorMax = Vector2.one;
            nextLblRT.sizeDelta = Vector2.zero;
            TextMeshProUGUI nextTMP = nextLabel.AddComponent<TextMeshProUGUI>();
            nextTMP.font = font;
            nextTMP.text = ">";
            nextTMP.fontSize = 50f;
            nextTMP.fontStyle = FontStyles.Bold;
            nextTMP.color = ColorArrow;
            nextTMP.alignment = TextAlignmentOptions.Center;
        }

        private static void CreateHorizontalDivider(Transform parent, Vector2 pos, float width)
        {
            GameObject div = new GameObject("Line_Divider", typeof(RectTransform), typeof(Image));
            div.transform.SetParent(parent, false);
            RectTransform rt = div.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(width, 1.5f);

            Image img = div.GetComponent<Image>();
            img.color = new Color(0.96f, 0.82f, 0.36f, 0.35f);
            img.raycastTarget = false;
        }

        private static void CreateWireframeBorder(GameObject parent, Color borderColor, float thickness = 3.5f)
        {
            Transform existing = parent.transform.Find("Wireframe_Border");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            GameObject borderRoot = new GameObject("Wireframe_Border", typeof(RectTransform));
            borderRoot.transform.SetParent(parent.transform, false);
            RectTransform rootRT = borderRoot.GetComponent<RectTransform>();
            rootRT.anchorMin = Vector2.zero;
            rootRT.anchorMax = Vector2.one;
            rootRT.sizeDelta = Vector2.zero;
            rootRT.anchoredPosition = Vector2.zero;

            // Top border line
            CreateBorderLine(borderRoot.transform, borderColor,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, thickness));

            // Bottom border line
            CreateBorderLine(borderRoot.transform, borderColor,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, thickness));

            // Left border line
            CreateBorderLine(borderRoot.transform, borderColor,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0f), new Vector2(thickness, 0f));

            // Right border line
            CreateBorderLine(borderRoot.transform, borderColor,
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(0f, 0f), new Vector2(thickness, 0f));
        }

        private static void CreateBorderLine(Transform parent, Color col, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            GameObject line = new GameObject("Line", typeof(RectTransform), typeof(Image));
            line.transform.SetParent(parent, false);
            RectTransform rt = line.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = line.GetComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
        }
    }
}
