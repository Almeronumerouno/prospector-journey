using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using ProspectorJourney.Room;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace ProspectorJourney.Tutorial
{
    /// <summary>
    /// End-to-end automated PlayMode test suite for the Tutorial gold panning loop:
    /// verifies prefabs, XR grip/collider rules, physical scooping, pouring,
    /// water & circular gesture discrimination, guaranteed rarity weights, auto-collect stacking,
    /// spill fails, and anti-softlock recovery.
    /// </summary>
    public class TutorialGoldLoopPlayModeTest : MonoBehaviour
    {
        public const string RESULT_PREF_KEY = "ProspectorJourney_GoldLoopTestResult";
        public const string PASSED_PREF_KEY = "ProspectorJourney_GoldLoopTestPassed";

        private readonly StringBuilder m_Report = new StringBuilder();
        private int m_PassCount;
        private int m_FailCount;
        private int m_UnexpectedRuntimeErrors;

        private readonly List<MonoBehaviour> m_DisabledPoseDrivers = new List<MonoBehaviour>();
        private bool m_PrevRunInBackground;

        private void Awake()
        {
            m_PrevRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            Application.logMessageReceived += OnLogMessageReceived;
        }

        private void OnDestroy()
        {
            Application.runInBackground = m_PrevRunInBackground;
            Application.logMessageReceived -= OnLogMessageReceived;
            RestorePoseDrivers();
        }

        private void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (condition != null &&
                (condition.StartsWith("[GoldLoopTest]", StringComparison.Ordinal) ||
                 condition.StartsWith("connection.state_change", StringComparison.Ordinal)))
                return;

            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                m_UnexpectedRuntimeErrors++;
                m_Report.AppendLine($"[RUNTIME {type}] {condition}");
            }
        }

        private IEnumerator Start()
        {
            yield return null;
            yield return null;
            yield return null;

            yield return RunAllTestsCoroutine();
            FinishAndExitPlayMode();
        }

        private void AssertTrue(bool condition, string name, string detail = "")
        {
            if (condition)
            {
                m_PassCount++;
                string msg = $"[PASS] {name}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})");
                m_Report.AppendLine(msg);
                Debug.Log($"[GoldLoopTest] {msg}");
            }
            else
            {
                m_FailCount++;
                string msg = $"[FAIL] {name}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})");
                m_Report.AppendLine(msg);
                Debug.LogError($"[GoldLoopTest] {msg}");
            }
        }

        private IEnumerator RunAllTestsCoroutine()
        {
            // ==================== 1. SCENE & PREFAB WIRING ====================
            ProspectorInventory inventory = FindFirstObjectByType<ProspectorInventory>(FindObjectsInactive.Include);
            XRInteractionManager xrMgr = FindFirstObjectByType<XRInteractionManager>(FindObjectsInactive.Include);
            CharacterController cc = FindFirstObjectByType<CharacterController>(FindObjectsInactive.Include);

            GameObject pierShovelGo = GameObject.Find("Tutorial_Pier_Shovel");
            GameObject pierPanGo = GameObject.Find("Tutorial_Pier_GoldPan");
            GameObject waterGo = GameObject.Find("Pond_Water_Surface");

            ShovelScoopController shovel = pierShovelGo != null ? pierShovelGo.GetComponent<ShovelScoopController>() : null;
            GoldPanController pan = pierPanGo != null ? pierPanGo.GetComponent<GoldPanController>() : null;
            XRGrabInteractable shovelGrab = pierShovelGo != null ? pierShovelGo.GetComponent<XRGrabInteractable>() : null;
            XRGrabInteractable panGrab = pierPanGo != null ? pierPanGo.GetComponent<XRGrabInteractable>() : null;

            AssertTrue(inventory != null && xrMgr != null && cc != null, "Scene Core Managers Present");
            AssertTrue(shovel != null && shovel.Config != null && pan != null && pan.Config != null && waterGo != null,
                "Pier Spare Tools & Config Wired");

            if (shovel == null || pan == null || inventory == null || xrMgr == null)
                yield break;

            Transform storedContainer = inventory.transform.Find("Stored_Items_Container");
            Transform slot0 = storedContainer != null && storedContainer.childCount > 0 ? storedContainer.GetChild(0) : null;
            Transform slot1 = storedContainer != null && storedContainer.childCount > 1 ? storedContainer.GetChild(1) : null;
            AssertTrue(slot0 != null && slot0.name == "tool-shovel" && slot0.GetComponent<ShovelScoopController>() != null,
                "Inventory Slot 0 Is Upgraded tool-shovel");
            AssertTrue(slot1 != null && slot1.name == "Gold_Pan" && slot1.GetComponent<GoldPanController>() != null,
                "Inventory Slot 1 Is Upgraded Gold_Pan");

            Transform shovelAttach1 = pierShovelGo.transform.Find("attach1");
            float dotRightFwd = shovelAttach1 != null ? Vector3.Dot(Quaternion.Inverse(shovelAttach1.localRotation) * Vector3.up, Vector3.forward) : 0f;
            AssertTrue(shovelAttach1 != null && dotRightFwd > 0.7f,
                "Shovel Grip Forward Orientation Preserved After Awake",
                $"bladeDotHandFwd={dotRightFwd:F2}, localEuler={shovelAttach1?.localEulerAngles}");

            bool allIgnored = true;
            string unignoredName = "";
            foreach (var grab in FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                foreach (var col in grab.GetComponentsInChildren<Collider>(true))
                {
                    if (!Physics.GetIgnoreCollision(cc, col))
                    {
                        allIgnored = false;
                        unignoredName = $"{grab.name}/{col.name}";
                        break;
                    }
                }
            }
            AssertTrue(allIgnored, "PlayerBodyCollision Ignores All Tool Colliders (incl. triggers)", unignoredName);

            GameObject rightCtrlGo = GameObject.Find("Right Controller");
            GameObject leftCtrlGo = GameObject.Find("Left Controller");
            NearFarInteractor rightInteractor = rightCtrlGo != null ? rightCtrlGo.GetComponentInChildren<NearFarInteractor>(true) : null;
            NearFarInteractor leftInteractor = leftCtrlGo != null ? leftCtrlGo.GetComponentInChildren<NearFarInteractor>(true) : null;
            AssertTrue(rightInteractor != null && leftInteractor != null && rightCtrlGo != null && leftCtrlGo != null,
                "VR Hand Near-Far Interactors Located");
            if (rightInteractor == null || leftInteractor == null)
                yield break;

            DisablePoseDrivers(rightCtrlGo);
            DisablePoseDrivers(leftCtrlGo);

            Vector3 dirtTestSpot = FindScoopableGroundPoint(new Vector3(12.0f, 3.0f, 2.0f), new Vector3(12.0f, 0.35f, 2.0f));
            Collider pierCol = GameObject.Find("Pond_Pier")?.GetComponent<Collider>();
            AssertTrue(pierCol != null && !ScoopableGround.IsScoopableCollider(pierCol), "Wooden Pond_Pier Rejected as Non-Scoopable");

            // ==================== 2. HOVER / TOUCH REJECTION & PHYSICAL SCOOP ====================
            AssertTrue(!shovel.HasDirt, "Ungrabbed Shovel Starts Clean Without Auto-Scoop");

            Quaternion scoopRot = Quaternion.Euler(-22f, 0f, 0f);
            Vector3 groundHandTarget = ComputeHandPoseForBlade(rightCtrlGo.transform, dirtTestSpot + Vector3.up * 0.045f, shovelAttach1, scoopRot);
            Vector3 hoverHandTarget = groundHandTarget + Vector3.up * 0.70f;

            // Grab right beside Pier Shovel above the pier so VelocityTracking doesn't whip 4m through terrain on attach
            rightCtrlGo.transform.position = pierShovelGo.transform.position + new Vector3(0f, 0.35f, -0.25f);
            rightCtrlGo.transform.rotation = scoopRot;
            xrMgr.SelectEnter((IXRSelectInteractor)rightInteractor, (IXRSelectInteractable)shovelGrab);
            yield return WaitPhysicsSteps(18);
            AssertTrue(shovelGrab.isSelected, "Shovel Grabbed via XRInteractionManager");

            yield return MoveTransformSmoothly(rightCtrlGo.transform, hoverHandTarget, scoopRot, 0.65f);
            yield return WaitPhysicsSteps(15);

            // Hover moving horizontally well above ground -> MUST NOT scoop
            yield return MoveTransformSmoothly(rightCtrlGo.transform, hoverHandTarget - Vector3.right * 0.20f, scoopRot, 0.35f);
            yield return MoveTransformSmoothly(rightCtrlGo.transform, hoverHandTarget + Vector3.right * 0.20f, scoopRot, 0.45f);
            yield return MoveTransformSmoothly(rightCtrlGo.transform, hoverHandTarget, scoopRot, 0.30f);
            yield return WaitPhysicsSteps(15);
            AssertTrue(!shovel.HasDirt, "Hovering Above Ground While Moving Does Not Scoop");

            // Gently touch ground & hold stationary 0.50s -> touch alone MUST NOT scoop
            yield return MoveTransformSmoothly(rightCtrlGo.transform, groundHandTarget, scoopRot, 0.50f);
            yield return WaitPhysicsSteps(25);
            AssertTrue(shovel.IsBladeInGround && !shovel.HasDirt,
                "Stationary Ground Touch Rejected Without Scooping Motion",
                $"inGround={shovel.IsBladeInGround}, hasDirt={shovel.HasDirt}, spot={dirtTestSpot:F3}, tip={shovel.BladeTipWorldPos:F3}");

            // Sweep blade horizontally ~0.30m along ground -> MUST scoop
            yield return MoveTransformSmoothly(rightCtrlGo.transform, groundHandTarget + Vector3.forward * 0.30f, scoopRot, 0.55f);
            yield return WaitPhysicsSteps(5);
            Vector3 endGroundSpot = FindScoopableGroundPoint(shovel.BladeTipWorldPos + Vector3.up * 2f, Vector3.zero);
            AssertTrue(shovel.HasDirt,
                "Physical Scooping Motion Collects Dirt Mound",
                $"inGround={shovel.IsBladeInGround}, tip={shovel.BladeTipWorldPos:F3}, center={shovel.BladeWorldCenter:F3}, endGround={endGroundSpot:F3}, hand={rightCtrlGo.transform.position:F3}");

            Transform dirtVis = pierShovelGo.transform.Find("DirtMoundVisual");
            AssertTrue(dirtVis != null && dirtVis.gameObject.activeSelf, "Shovel DirtMoundVisual Activated");

            // Extra scoop while full -> stays true without error
            yield return MoveTransformSmoothly(rightCtrlGo.transform, groundHandTarget + Vector3.forward * 0.48f, scoopRot, 0.25f);
            AssertTrue(shovel.HasDirt, "Extra Scoop Ignored While Shovel Full");

            // ==================== 3. POURING (UPRIGHT REJECTED -> TILTED SUCCEEDS -> OCCUPIED BLOCKED) ====================
            Vector3 pourZoneCenter = new Vector3(5.21f, 0.72f, -2.12f);
            leftCtrlGo.transform.position = pourZoneCenter + new Vector3(-0.20f, -0.05f, 0f);
            leftCtrlGo.transform.rotation = Quaternion.identity;
            xrMgr.SelectEnter((IXRSelectInteractor)leftInteractor, (IXRSelectInteractable)panGrab);
            yield return WaitPhysicsSteps(20);
            AssertTrue(panGrab.isSelected, "Pan Grabbed via Left XRInteractionManager");

            // Hold upright (+Z up) 0.34m above pan -> MUST NOT pour (carry high across pond first so VelocityTracking settles)
            Vector3 panCenter = pan.BowlWorldCenter;
            Quaternion uprightRot = Quaternion.identity;
            Vector3 uprightHand = ComputeHandPoseForBlade(rightCtrlGo.transform, panCenter + new Vector3(0f, 0.34f, 0f), shovelAttach1, uprightRot);
            yield return MoveTransformSmoothly(rightCtrlGo.transform, rightCtrlGo.transform.position + Vector3.up * 0.80f, uprightRot, 0.30f);
            yield return MoveTransformSmoothly(rightCtrlGo.transform, uprightHand + Vector3.up * 0.45f, uprightRot, 0.85f);
            yield return WaitPhysicsSteps(12);
            yield return MoveTransformSmoothly(rightCtrlGo.transform, uprightHand, uprightRot, 0.35f);
            yield return WaitPhysicsSteps(15);
            AssertTrue(shovel.HasDirt && pan.CurrentState == PanState.Empty, "Upright Shovel Over Pan Does Not Pour");

            // Tilt shovel smoothly sideways (>85 deg) cleanly above pan -> MUST pour without colliding pan rim
            Quaternion tiltedRot = Quaternion.Euler(0f, 0f, 110f);
            Vector3 tiltedHand = ComputeHandPoseForBlade(rightCtrlGo.transform, pan.BowlWorldCenter + new Vector3(0f, 0.35f, 0f), shovelAttach1, tiltedRot);
            yield return MoveTransformSmoothly(rightCtrlGo.transform, tiltedHand, tiltedRot, 0.45f);
            yield return WaitPhysicsSteps(20);
            AssertTrue(!shovel.HasDirt && pan.CurrentState == PanState.HasSand && Mathf.Abs(pan.SandProgress - 1f) < 0.01f,
                "Tilted Shovel Over Pan Transfers Sand & Empties Shovel",
                $"shovelHasDirt={shovel.HasDirt}, panState={pan.CurrentState}, sand={pan.SandProgress:F2}, tip={shovel.BladeTipWorldPos:F3}, panBowl={pan.BowlWorldCenter:F3}");
            AssertTrue(!dirtVis.gameObject.activeSelf && !pan.CanAcceptPour,
                "Shovel Visual Hidden & Full Pan Rejects Second Pour");

            // Lift shovel high clear before returning across pond to ground spot (avoids prop collision / velocity overshoot)
            yield return MoveTransformSmoothly(rightCtrlGo.transform, rightCtrlGo.transform.position + Vector3.up * 0.80f, scoopRot, 0.30f);
            yield return MoveTransformSmoothly(rightCtrlGo.transform, hoverHandTarget, scoopRot, 0.85f);
            yield return WaitPhysicsSteps(15);
            yield return MoveTransformSmoothly(rightCtrlGo.transform, groundHandTarget, scoopRot, 0.65f);
            yield return WaitPhysicsSteps(25);
            yield return MoveTransformSmoothly(rightCtrlGo.transform, groundHandTarget + Vector3.forward * 0.30f, scoopRot, 0.55f);
            yield return WaitPhysicsSteps(5);
            Vector3 reEndSpot = FindScoopableGroundPoint(shovel.BladeTipWorldPos + Vector3.up * 2f, Vector3.zero);
            AssertTrue(shovel.HasDirt, "Re-Scooped Fresh Dirt Successfully", $"inGround={shovel.IsBladeInGround}, tip={shovel.BladeTipWorldPos:F3}, endGround={reEndSpot:F3}");

            // Try pouring into HasSand pan -> MUST be blocked
            Vector3 panNow = pan.BowlWorldCenter;
            Vector3 tiltedHand2 = ComputeHandPoseForBlade(rightCtrlGo.transform, panNow + new Vector3(0f, 0.35f, 0f), shovelAttach1, tiltedRot);
            yield return MoveTransformSmoothly(rightCtrlGo.transform, rightCtrlGo.transform.position + Vector3.up * 0.80f, scoopRot, 0.25f);
            yield return MoveTransformSmoothly(rightCtrlGo.transform, tiltedHand2 + Vector3.up * 0.45f, tiltedRot, 0.85f);
            yield return WaitPhysicsSteps(10);
            yield return MoveTransformSmoothly(rightCtrlGo.transform, tiltedHand2, tiltedRot, 0.35f);
            yield return WaitPhysicsSteps(15);
            AssertTrue(shovel.HasDirt && pan.CurrentState == PanState.HasSand, "Second Pour Blocked While Pan Has Sand");

            yield return MoveTransformSmoothly(rightCtrlGo.transform, rightCtrlGo.transform.position + Vector3.up * 0.40f, Quaternion.identity, 0.15f);
            xrMgr.SelectExit((IXRSelectInteractor)rightInteractor, (IXRSelectInteractable)shovelGrab);

            // ==================== 4. OUTSIDE WATER & LINEAR SHAKE REJECTED -> SMOOTH CIRCLE REVEAL ====================
            // 4A. Smooth circular motion OUTSIDE water (y = 0.85m) for 1.1s -> MUST NOT drain sand
            Vector3 airOrbitCenter = new Vector3(5.21f, 0.85f, -2.12f);
            yield return MoveTransformSmoothly(leftCtrlGo.transform, airOrbitCenter + new Vector3(0.14f, 0f, 0f), Quaternion.identity, 0.65f);
            yield return WaitPhysicsSteps(8);
            float sandBeforeAir = pan.SandProgress;
            yield return OrbitControllerCoroutine(leftCtrlGo.transform, airOrbitCenter, radius: 0.14f, omegaRad: 3.8f, duration: 1.1f);
            AssertTrue(!pan.IsInWater && Mathf.Abs(pan.SandProgress - sandBeforeAir) < 0.005f && pan.CurrentState == PanState.HasSand,
                "Circular Panning Outside Water Does Not Drain Sand",
                $"inWater={pan.IsInWater}, state={pan.CurrentState}, sandBefore={sandBeforeAir:F2}, sandAfter={pan.SandProgress:F2}");

            // 4B. Smoothly lower INTO water (y = 0.21m) without exceeding speed limit & shake back-and-forth gently for 1.1s -> MUST NOT drain sand meaningfully or spill
            Vector3 waterCenter = new Vector3(5.21f, 0.21f, -2.12f);
            yield return MoveTransformSmoothly(leftCtrlGo.transform, waterCenter, Quaternion.identity, 1.05f);
            yield return WaitPhysicsSteps(6);
            float sandBeforeShake = pan.SandProgress;
            yield return ShakeLinearCoroutine(leftCtrlGo.transform, waterCenter, amplitude: 0.13f, freqHz: 0.9f, duration: 1.1f);
            AssertTrue(pan.IsInWater && pan.CurrentState == PanState.HasSand && pan.SandProgress > sandBeforeShake - 0.10f,
                "Linear Back-And-Forth Shaking Does Not Clear Sand",
                $"inWater={pan.IsInWater}, state={pan.CurrentState}, sandDelta={sandBeforeShake - pan.SandProgress:F3}");

            // 4C. Smooth circular panning INSIDE water until sand reaches 0 & metal reveals (using non-empty clone for deterministic metal reveal check)
            GoldPanningConfig originalConfig = pan.Config;
            GoldPanningConfig metalOnlyConfig = Instantiate(originalConfig);
            if (metalOnlyConfig.materialDrops != null)
            {
                for (int i = 0; i < metalOnlyConfig.materialDrops.Length; i++)
                {
                    if (metalOnlyConfig.materialDrops[i].materialType == PanningMaterialType.Empty)
                        metalOnlyConfig.materialDrops[i].weight = 0f;
                }
            }
            pan.SetConfig(metalOnlyConfig);

            yield return MoveTransformSmoothly(leftCtrlGo.transform, waterCenter + new Vector3(0.15f, 0f, 0f), Quaternion.identity, 0.40f);
            int initialMaterialCount = inventory.TotalMaterialsCollected;
            GoldRarityTier? revealedDrop = null;
            Action<GoldRarityTier> revealHandler = tier => revealedDrop = tier;
            pan.OnGoldRevealed += revealHandler;

            float washElapsed = 0f;
            float angle = 0f;
            bool sandWasDraining = false;
            while (pan.CurrentState == PanState.HasSand && washElapsed < 14.0f)
            {
                yield return new WaitForFixedUpdate();
                float dt = Time.fixedDeltaTime;
                washElapsed += dt;
                angle += 4.0f * dt;
                leftCtrlGo.transform.rotation = Quaternion.identity;
                leftCtrlGo.transform.position = waterCenter + new Vector3(Mathf.Cos(angle) * 0.15f, 0f, Mathf.Sin(angle) * 0.15f);
                if (pan.SandProgress < 0.85f && pan.LastWashEffectiveness > 0.25f)
                    sandWasDraining = true;
            }
            pan.OnGoldRevealed -= revealHandler;

            AssertTrue(pan.CurrentState == PanState.GoldRevealed && revealedDrop.HasValue && !revealedDrop.Value.IsEmpty && sandWasDraining,
                "Smooth Circular Panning In Water Clears Sand & Reveals Metal Drop",
                $"elapsed={washElapsed:F2}s, mat={revealedDrop?.materialType}, size={revealedDrop?.size}, draining={sandWasDraining}");
            AssertTrue(!pan.CanAcceptPour, "Pouring Blocked While Revealed Metal Is Still On Pan");

            // Wait for auto-collect delay + flight into inventory
            float collectWait = 0f;
            while ((pan.CurrentState != PanState.Empty || inventory.TotalMaterialsCollected <= initialMaterialCount) && collectWait < 3.5f)
            {
                collectWait += Time.deltaTime;
                yield return null;
            }
            AssertTrue(pan.CurrentState == PanState.Empty && inventory.TotalMaterialsCollected == initialMaterialCount + 1,
                "Metal Auto-Collected Into Inventory & Pan Reset Empty",
                $"totalMaterials={inventory.TotalMaterialsCollected}, wait={collectWait:F2}s");

            // 4D. Zonk (Empty) panning outcome clears sand cleanly without adding any inventory item
            GoldPanningConfig emptyOnlyConfig = Instantiate(originalConfig);
            emptyOnlyConfig.materialDrops = new MaterialDropEntry[]
            {
                new MaterialDropEntry { materialType = PanningMaterialType.Empty, displayName = "Kosong (Zonk)", weight = 100f }
            };
            pan.SetConfig(emptyOnlyConfig);
            AssertTrue(pan.TryReceiveDirtPour(), "Pan Accepts Sand For Zonk (Empty) Outcome Test");
            yield return WaitPhysicsSteps(6);

            bool zonkTriggered = false;
            Action zonkHandler = () => zonkTriggered = true;
            pan.OnEmptyPanRevealed += zonkHandler;
            int countBeforeZonk = inventory.TotalMaterialsCollected;
            float zonkElapsed = 0f;
            float zonkAngle = 0f;
            while (pan.CurrentState == PanState.HasSand && zonkElapsed < 14.0f)
            {
                yield return new WaitForFixedUpdate();
                float dt = Time.fixedDeltaTime;
                zonkElapsed += dt;
                zonkAngle += 4.0f * dt;
                leftCtrlGo.transform.rotation = Quaternion.identity;
                leftCtrlGo.transform.position = waterCenter + new Vector3(Mathf.Cos(zonkAngle) * 0.15f, 0f, Mathf.Sin(zonkAngle) * 0.15f);
            }
            pan.OnEmptyPanRevealed -= zonkHandler;
            AssertTrue(zonkTriggered && pan.CurrentState == PanState.Empty && inventory.TotalMaterialsCollected == countBeforeZonk,
                "Zonk (Empty) Panning Outcome Resets Pan Cleanly With Zero Loot",
                $"zonk={zonkTriggered}, state={pan.CurrentState}, total={inventory.TotalMaterialsCollected}");

            pan.SetConfig(originalConfig);
            Destroy(emptyOnlyConfig);

            // ==================== 5. MULTI-METAL STACKING OVER 4 SLOTS + RARITY DISTRIBUTION ====================
            int countBeforeStack = inventory.TotalMaterialsCollected;
            for (int i = 0; i < 4; i++)
            {
                var tier = originalConfig.goldRarities[i];
                AssertTrue(inventory.AddCollectedGold(tier.size.ToString(), tier.displayName, tier.mesh, tier.material, tier.scaleMultiplier),
                    $"Stack Gold {tier.size} In Inventory");
            }
            for (int i = 0; i < originalConfig.materialDrops.Length; i++)
            {
                var entry = originalConfig.materialDrops[i];
                if (entry.materialType == PanningMaterialType.Empty || entry.materialType == PanningMaterialType.Gold)
                    continue;
                AssertTrue(inventory.AddCollectedMaterial(entry.materialType.ToString(), "S", entry.displayName, entry.mesh, entry.material, entry.scaleMultiplier),
                    $"Stack Non-Gold Metal {entry.materialType} In Inventory");
            }
            AssertTrue(
                inventory.TotalMaterialsCollected == countBeforeStack + 7 &&
                inventory.CopperCount >= 1 && inventory.NickelCount >= 1 && inventory.SilverCount >= 1 && inventory.TotalGoldCollected >= 4,
                "Inventory Stacked Copper, Nickel, Silver & Gold S/M/L/XL Without 'Tas Penuh!'",
                $"total={inventory.TotalMaterialsCollected}, Au={inventory.TotalGoldCollected}, Ag={inventory.SilverCount}, Ni={inventory.NickelCount}, Cu={inventory.CopperCount}");

            int emptyCnt = 0, copperCnt = 0, nickelCnt = 0, silverCnt = 0, goldCnt = 0;
            for (int i = 0; i < 2000; i++)
            {
                switch (originalConfig.RollPanningDrop().materialType)
                {
                    case PanningMaterialType.Empty: emptyCnt++; break;
                    case PanningMaterialType.Copper: copperCnt++; break;
                    case PanningMaterialType.Nickel: nickelCnt++; break;
                    case PanningMaterialType.Silver: silverCnt++; break;
                    case PanningMaterialType.Gold: goldCnt++; break;
                }
            }
            AssertTrue(emptyCnt > 0 && copperCnt > 0 && nickelCnt > 0 && silverCnt > 0 && goldCnt > 0 &&
                       copperCnt > nickelCnt && nickelCnt > silverCnt && silverCnt > goldCnt,
                "Material Drop Distribution Follows Empty/Copper > Nickel > Silver > Gold Across 2000 Rolls",
                $"Empty={emptyCnt}, Copper={copperCnt}, Nickel={nickelCnt}, Silver={silverCnt}, Gold={goldCnt}");

            int sCnt = 0, mCnt = 0, lCnt = 0, xlCnt = 0;
            for (int i = 0; i < 1000; i++)
            {
                switch (originalConfig.RollGoldTier().size)
                {
                    case GoldRaritySize.S: sCnt++; break;
                    case GoldRaritySize.M: mCnt++; break;
                    case GoldRaritySize.L: lCnt++; break;
                    case GoldRaritySize.XL: xlCnt++; break;
                }
            }
            AssertTrue(sCnt > mCnt && mCnt > lCnt && lCnt > xlCnt && xlCnt > 0,
                "Gold Rarity Sub-Weights Follow S > M > L > XL Across 1000 Rolls",
                $"S={sCnt}, M={mCnt}, L={lCnt}, XL={xlCnt}");

            // ==================== 6. SPILL TESTS (EXCESS SPEED & EXCESS TILT) ====================
            int spilledCount = 0;
            pan.OnSandSpilled += () => spilledCount++;

            Vector3 spikeOrigin = new Vector3(5.21f, 0.70f, -2.12f);
            leftCtrlGo.transform.SetPositionAndRotation(spikeOrigin, Quaternion.identity);
            yield return WaitPhysicsSteps(8);

            AssertTrue(pan.TryReceiveDirtPour(), "Pan Accepts Fresh Sand After Gold Collected");
            yield return WaitPhysicsSteps(3);

            int goldBeforeSpill = inventory.TotalGoldCollected;
            yield return WaitPhysicsSteps(12); // deterministic > 0.15s pour grace
            float tSpike = 0f;
            while (pan.CurrentState == PanState.HasSand && tSpike < 0.85f)
            {
                yield return new WaitForFixedUpdate();
                tSpike += Time.fixedDeltaTime;
                leftCtrlGo.transform.rotation = Quaternion.identity;
                leftCtrlGo.transform.position = spikeOrigin + Vector3.right * (tSpike * 3.0f);
            }
            AssertTrue(pan.CurrentState == PanState.Empty && spilledCount >= 1 && inventory.TotalGoldCollected == goldBeforeSpill,
                "Excess Pan Speed Triggers Spill With Zero Gold",
                $"state={pan.CurrentState}, spilled={spilledCount}");

            leftCtrlGo.transform.SetPositionAndRotation(spikeOrigin, Quaternion.identity);
            yield return WaitPhysicsSteps(10);
            AssertTrue(pan.TryReceiveDirtPour(), "Pan Accepts Fresh Sand After Speed Spill Recovery");
            yield return WaitPhysicsSteps(12);
            leftCtrlGo.transform.rotation = Quaternion.Euler(75f, 0f, 0f);
            float tTilt = 0f;
            while (pan.CurrentState == PanState.HasSand && tTilt < 0.85f)
            {
                yield return new WaitForFixedUpdate();
                tTilt += Time.fixedDeltaTime;
            }
            AssertTrue(pan.CurrentState == PanState.Empty && spilledCount >= 2 && inventory.TotalGoldCollected == goldBeforeSpill,
                "Excess Pan Tilt Triggers Spill With Zero Gold & Re-Usable Loop",
                $"state={pan.CurrentState}, spilled={spilledCount}");

            xrMgr.SelectExit((IXRSelectInteractor)leftInteractor, (IXRSelectInteractable)panGrab);

            // ==================== 7. ANTI-SOFTLOCK TESTS ====================
            AssertTrue(pan.TryReceiveDirtPour(), "Refill Pan Before Below-World Fall Test");
            Transform panAnchor = GameObject.Find("Tutorial_Pan_RecoveryAnchor")?.transform;
            Transform shovelAnchor = GameObject.Find("Tutorial_Shovel_RecoveryAnchor")?.transform;

            Rigidbody panRb = pierPanGo.GetComponent<Rigidbody>();
            panRb.position = new Vector3(5.21f, -5.0f, -2.12f);
            pierPanGo.transform.position = new Vector3(5.21f, -5.0f, -2.12f);
            Physics.SyncTransforms();

            yield return WaitPhysicsSteps(6);
            yield return new WaitForSeconds(0.25f);
            float panRecoverDist = panAnchor != null ? Vector3.Distance(pierPanGo.transform.position, panAnchor.position) : 99f;
            AssertTrue(panRecoverDist < 0.35f && pan.CurrentState == PanState.Empty && panRb.constraints == RigidbodyConstraints.FreezeAll,
                "Out-Of-Bounds Pan Respawns At Pier Anchor, Cleans Sand & Restores FreezeAll",
                $"dist={panRecoverDist:F3}m, pos={pierPanGo.transform.position}");

            Rigidbody shovelRb = pierShovelGo.GetComponent<Rigidbody>();
            shovelRb.position = new Vector3(5.21f, 0.08f, -2.12f);
            pierShovelGo.transform.position = new Vector3(5.21f, 0.08f, -2.12f);
            shovelRb.constraints = RigidbodyConstraints.None;
            Physics.SyncTransforms();

            float delay = shovel.Config.waterAbandonRespawnDelay;
            yield return new WaitForSeconds(delay + 0.65f);
            float shovelRecoverDist = shovelAnchor != null ? Vector3.Distance(pierShovelGo.transform.position, shovelAnchor.position) : 99f;
            AssertTrue(shovelRecoverDist < 0.35f && shovelRb.constraints == RigidbodyConstraints.FreezeAll,
                "Submerged Ungrabbed Shovel Auto-Respawns At Pier Anchor",
                $"dist={shovelRecoverDist:F3}m, pos={pierShovelGo.transform.position}");

            // 7C. Retrieve stored inventory pan (slot 1), grab with hand, pan to GoldRevealed, then pocket mid-reveal -> still auto-collects cleanly
            GoldPanController invPan = slot1.GetComponent<GoldPanController>();
            XRGrabInteractable invPanGrab = slot1.GetComponent<XRGrabInteractable>();
            inventory.RetrieveItem(1);
            yield return null;
            while (invPanGrab.isSelected && invPanGrab.interactorsSelecting.Count > 0)
                xrMgr.SelectExit(invPanGrab.interactorsSelecting[0], (IXRSelectInteractable)invPanGrab);

            Vector3 invStartHandPos = waterCenter + new Vector3(0.15f, 0f, 0f);
            leftCtrlGo.transform.SetPositionAndRotation(invStartHandPos, Quaternion.identity);
            slot1.SetPositionAndRotation(invStartHandPos + new Vector3(-0.20f, 0.10f, 0f), Quaternion.identity);
            Rigidbody invPanRb = slot1.GetComponent<Rigidbody>();
            if (invPanRb != null)
            {
                invPanRb.position = slot1.position;
                invPanRb.rotation = Quaternion.identity;
                invPanRb.linearVelocity = Vector3.zero;
                invPanRb.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();

            xrMgr.SelectEnter((IXRSelectInteractor)leftInteractor, (IXRSelectInteractable)invPanGrab);
            yield return WaitPhysicsSteps(12);
            invPan.SetConfig(metalOnlyConfig);
            AssertTrue(invPan.TryReceiveDirtPour(), "Stored Gold_Pan Retrieved & Accepts Pour");

            float w = 0f;
            float a = 0f;
            while (invPan.CurrentState == PanState.HasSand && w < 14.0f)
            {
                yield return new WaitForFixedUpdate();
                float dt = Time.fixedDeltaTime;
                w += dt;
                a += 4.0f * dt;
                leftCtrlGo.transform.rotation = Quaternion.identity;
                leftCtrlGo.transform.position = waterCenter + new Vector3(Mathf.Cos(a) * 0.15f, 0f, Mathf.Sin(a) * 0.15f);
            }
            AssertTrue(invPan.CurrentState == PanState.GoldRevealed, "Stored Gold_Pan Reached GoldRevealed Before Pocketing", $"state={invPan.CurrentState}, w={w:F2}s, sand={invPan.SandProgress:F2}");

            int materialsBeforePocket = inventory.TotalMaterialsCollected;
            xrMgr.SelectExit((IXRSelectInteractor)leftInteractor, (IXRSelectInteractable)invPanGrab);
            slot1.gameObject.SetActive(false); // simulate pocketing into inventory mid-reveal
            yield return new WaitForSeconds(invPan.Config.goldFlyDuration + 0.35f);
            AssertTrue(inventory.TotalMaterialsCollected == materialsBeforePocket + 1 && invPan.CurrentState == PanState.Empty,
                "Pocketing Pan Mid-Reveal Safely Auto-Collects Metal & Resets Pan",
                $"before={materialsBeforePocket}, after={inventory.TotalMaterialsCollected}");
            invPan.SetConfig(originalConfig);
            Destroy(metalOnlyConfig);

            AssertTrue(m_UnexpectedRuntimeErrors == 0, "Zero Unexpected Runtime Console Errors/Exceptions", $"errors={m_UnexpectedRuntimeErrors}");
        }

        private Vector3 FindScoopableGroundPoint(Vector3 origin, Vector3 fallback)
        {
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;
                if (hit.collider.GetComponentInParent<ShovelScoopController>() != null ||
                    hit.collider.GetComponentInParent<GoldPanController>() != null)
                    continue;

                if (ScoopableGround.IsScoopableCollider(hit.collider))
                    return hit.point;
                return fallback;
            }
            return fallback;
        }

        private Vector3 ComputeHandPoseForBlade(Transform hand, Vector3 bladeWorldTarget, Transform shovelAttach1, Quaternion handRotation)
        {
            Quaternion heldShovelRot = handRotation * Quaternion.Inverse(shovelAttach1.localRotation);
            Vector3 attachToBladeScaled = (new Vector3(0f, 0.245f, 0.008f) - shovelAttach1.localPosition) * 3f;
            Vector3 attachTarget = bladeWorldTarget - (heldShovelRot * attachToBladeScaled);
            var nf = hand.GetComponentInChildren<NearFarInteractor>();
            Vector3 localDelta = Vector3.zero;
            if (nf != null && nf.attachTransform != null)
                localDelta = Quaternion.Inverse(hand.rotation) * (nf.attachTransform.position - hand.position);
            return attachTarget - (handRotation * localDelta);
        }

        private IEnumerator MoveTransformSmoothly(Transform target, Vector3 endPos, Quaternion endRot, float duration)
        {
            Vector3 startPos = target.position;
            Quaternion startRot = target.rotation;
            float elapsed = 0f;
            float dur = Mathf.Max(Time.fixedDeltaTime, duration);
            while (elapsed < dur)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float smooth = u * u * (3f - 2f * u);
                target.SetPositionAndRotation(Vector3.Lerp(startPos, endPos, smooth), Quaternion.Slerp(startRot, endRot, smooth));
            }
            target.SetPositionAndRotation(endPos, endRot);
        }

        private IEnumerator OrbitControllerCoroutine(Transform hand, Vector3 center, float radius, float omegaRad, float duration)
        {
            float elapsed = 0f;
            float ang = 0f;
            while (elapsed < duration)
            {
                yield return new WaitForFixedUpdate();
                float dt = Time.fixedDeltaTime;
                elapsed += dt;
                ang += omegaRad * dt;
                hand.rotation = Quaternion.identity;
                hand.position = center + new Vector3(Mathf.Cos(ang) * radius, 0f, Mathf.Sin(ang) * radius);
            }
        }

        private IEnumerator ShakeLinearCoroutine(Transform hand, Vector3 center, float amplitude, float freqHz, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
                hand.rotation = Quaternion.identity;
                float ramp = Mathf.Clamp01(elapsed / 0.22f);
                float x = Mathf.Sin(elapsed * Mathf.PI * 2f * freqHz) * amplitude * ramp;
                hand.position = center + new Vector3(x, 0f, 0f);
            }
        }

        private IEnumerator WaitPhysicsSteps(int steps)
        {
            for (int i = 0; i < steps; i++)
                yield return new WaitForFixedUpdate();
        }

        private void DisablePoseDrivers(GameObject go)
        {
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                string typeName = mb.GetType().Name;
                if (typeName.IndexOf("TrackedPoseDriver", StringComparison.OrdinalIgnoreCase) >= 0 && mb.enabled)
                {
                    mb.enabled = false;
                    m_DisabledPoseDrivers.Add(mb);
                }
            }
        }

        private void RestorePoseDrivers()
        {
            foreach (var mb in m_DisabledPoseDrivers)
            {
                if (mb != null)
                    mb.enabled = true;
            }
            m_DisabledPoseDrivers.Clear();
        }

        private void FinishAndExitPlayMode()
        {
            bool allPassed = m_FailCount == 0 && m_PassCount >= 22 && m_UnexpectedRuntimeErrors == 0;
            string summary = $"GoldLoopPlayModeTest COMPLETE: {m_PassCount} PASSED, {m_FailCount} FAILED, RuntimeErrors={m_UnexpectedRuntimeErrors}\n" + m_Report;
            Debug.Log($"[GoldLoopTest] {summary}");

#if UNITY_EDITOR
            EditorPrefs.SetString(RESULT_PREF_KEY, summary);
            EditorPrefs.SetBool(PASSED_PREF_KEY, allPassed);
            EditorApplication.isPlaying = false;
#endif
        }
    }
}
