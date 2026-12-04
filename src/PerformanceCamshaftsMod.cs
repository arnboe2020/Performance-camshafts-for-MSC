using System;
using System.Collections.Generic;
using System.IO;
using HutongGames.PlayMaker;
using MSCLoader;
using UnityEngine;

namespace PerformanceCamshafts
{
    /// <summary>
    /// MSCLoader entry point for Performance Camshafts (Stage 1 & Stage 2).
    /// Manages role-swapping between purchased performance camshafts and MSC's native camshaft(Clone).
    /// </summary>
    public sealed class PerformanceCamshaftsMod : Mod
    {
        public override string ID { get { return "PerformanceCamshafts"; } }
        public override string Name { get { return "Performance Camshafts"; } }
        public override string Author { get { return "YourName"; } }
        public override string Version { get { return "1.0.0"; } }
        public override string Description { get { return "Adds purchasable Stage 1 and Stage 2 performance camshafts at Fleetari's."; } }
        public override Game SupportedGames { get { return Game.MySummerCar; } }

        private const string SaveFileName = "PerformanceCamshafts_save.json";

        private readonly Dictionary<CamshaftStage, CamshaftPart> _ownedCams = new Dictionary<CamshaftStage, CamshaftPart>();
        private EnginePerformanceController _engineController;
        private FleetariCamShop _shop;
        private GameObject _stockDummyProp;

        public CamshaftStage ActiveSwappedStage { get; private set; }

        public override void ModSetup()
        {
            SetupFunction(Setup.OnNewGame, OnNewGame);
            SetupFunction(Setup.OnLoad, OnLoad);
            SetupFunction(Setup.OnSave, OnSave);
        }

        private void OnNewGame()
        {
            SaveLoad.SerializeSaveFile(this, CreateCleanSaveData(), SaveFileName);
        }

        private void OnLoad()
        {
            _ownedCams.Clear();
            _stockDummyProp = null;
            ActiveSwappedStage = CamshaftStage.Stock;
            _engineController = new EnginePerformanceController();

            GameObject shopRoot = new GameObject("PerformanceCamshafts_Shop");
            _shop = shopRoot.AddComponent<FleetariCamShop>();
            _shop.Initialize(this);

            LoadSavedCamshafts();
            SyncEnginePerformance();

            bool stockCamFound = CamshaftPart.FindStockCamshaft() != null;
            ModConsole.Log(string.Format(
                "[PerformanceCamshafts] Check-In OK | Version: {0} | ActiveCam: {1} | StockMesh: {2} | {3}",
                Version,
                ActiveSwappedStage,
                stockCamFound ? "OK" : "Fallback",
                MscModApiShopBridge.StatusMessage
            ));

            ModRuntimeBehaviour runner = shopRoot.AddComponent<ModRuntimeBehaviour>();
            runner.Initialize(this, _engineController);
        }

        private void OnSave()
        {
            CamshaftModSaveData saveData = new CamshaftModSaveData();
            saveData.SaveFormatVersion = CamshaftModSaveData.CurrentFormatVersion;
            saveData.SavedAtUtcTicks = DateTime.UtcNow.Ticks;

            float money;
            if (TryGetPlayerMoney(out money))
            {
                saveData.HasMoneySnapshot = true;
                saveData.SavedPlayerMoney = money;
            }

            saveData.ActiveSwappedStageId = (int)ActiveSwappedStage;

            if (_stockDummyProp != null)
            {
                saveData.HasStockDummy = true;
                saveData.StockDummyPosX = _stockDummyProp.transform.position.x;
                saveData.StockDummyPosY = _stockDummyProp.transform.position.y;
                saveData.StockDummyPosZ = _stockDummyProp.transform.position.z;
                saveData.StockDummyRotX = _stockDummyProp.transform.rotation.x;
                saveData.StockDummyRotY = _stockDummyProp.transform.rotation.y;
                saveData.StockDummyRotZ = _stockDummyProp.transform.rotation.z;
                saveData.StockDummyRotW = _stockDummyProp.transform.rotation.w;
            }

            foreach (KeyValuePair<CamshaftStage, CamshaftPart> kvp in _ownedCams)
            {
                CamshaftPart part = kvp.Value;
                if (part == null) continue;

                saveData.Entries.Add(new CamshaftEntrySave
                {
                    StageId = (int)kvp.Key,
                    Purchased = true,
                    Installed = part.IsSwappedIntoEngine,
                    PosX = part.transform.position.x,
                    PosY = part.transform.position.y,
                    PosZ = part.transform.position.z,
                    RotX = part.transform.rotation.x,
                    RotY = part.transform.rotation.y,
                    RotZ = part.transform.rotation.z,
                    RotW = part.transform.rotation.w
                });
            }

            SaveLoad.SerializeSaveFile(this, saveData, SaveFileName);
        }

        public bool HasPurchasedCam(CamshaftStage stage)
        {
            return _ownedCams.ContainsKey(stage) && _ownedCams[stage] != null;
        }

        public CamshaftPart SpawnPurchasedCamshaft(CamshaftStage stage, Vector3 position, Quaternion rotation)
        {
            if (HasPurchasedCam(stage))
            {
                return _ownedCams[stage];
            }

            CamshaftSpec spec = CamshaftCatalog.GetSpec(stage);
            if (spec == null) return null;

            CamshaftPart part = CamshaftPart.Spawn(spec, position, rotation, this);
            if (part != null)
            {
                _ownedCams[stage] = part;
            }
            return part;
        }

        /// <summary>
        /// Called when the player installs a Stage 1 or Stage 2 cam onto block(Clone).
        /// Spawns a visual Stock Camshaft dummy where the real stock cam was, and hides the Stage part while swapped.
        /// </summary>
        public void ActivateSwappedCamshaft(CamshaftPart part, Vector3 stockOldPos, Quaternion stockOldRot)
        {
            if (part == null) return;

            ActiveSwappedStage = part.Spec.Stage;
            part.SetSwappedInstalledState(true);

            if (_stockDummyProp == null)
            {
                _stockDummyProp = CamshaftPart.SpawnStockVisualDummy(stockOldPos, stockOldRot);
            }

            SyncEnginePerformance();
        }

        /// <summary>
        /// Polled every frame by ModRuntimeBehaviour to detect when the player uninstalls the swapped camshaft
        /// from block(Clone) and to keep Drivetrain HP/RPM synced with MSC's native bolt state.
        /// </summary>
        public void TickSwapAndEngineState()
        {
            if (ActiveSwappedStage != CamshaftStage.Stock)
            {
                if (!CamshaftPart.IsStockCamInstalled())
                {
                    DeactivateSwappedCamshaft();
                }
                else
                {
                    // Ensure swapped tint persists on stock cam
                    CamshaftSpec spec = CamshaftCatalog.GetSpec(ActiveSwappedStage);
                    if (spec != null)
                    {
                        CamshaftPart.ApplyTintToStockCam(spec.TintColor);
                    }
                }
            }

            SyncEnginePerformance();
        }

        private void DeactivateSwappedCamshaft()
        {
            CamshaftPart swappedPart;
            _ownedCams.TryGetValue(ActiveSwappedStage, out swappedPart);

            GameObject stockCam = CamshaftPart.FindStockCamshaft();
            Vector3 removedWorldPos = stockCam != null ? stockCam.transform.position : Vector3.zero;
            Quaternion removedWorldRot = stockCam != null ? stockCam.transform.rotation : Quaternion.identity;

            // Restore real stock cam back to the shelf dummy's spot and revert its original color
            CamshaftPart.RestoreStockCamTint();
            if (_stockDummyProp != null)
            {
                CamshaftPart.MoveStockCamTo(_stockDummyProp.transform.position, _stockDummyProp.transform.rotation);
                UnityEngine.Object.Destroy(_stockDummyProp);
                _stockDummyProp = null;
            }

            // Pop the Stage 1/Stage 2 part out right where the player just removed the cam from the engine
            if (swappedPart != null)
            {
                swappedPart.transform.position = removedWorldPos + Vector3.up * 0.08f;
                swappedPart.transform.rotation = removedWorldRot;
                swappedPart.SetSwappedInstalledState(false);
            }

            ActiveSwappedStage = CamshaftStage.Stock;
            SyncEnginePerformance();
        }

        private void SyncEnginePerformance()
        {
            if (_engineController == null) return;

            CamshaftStage targetStage = (ActiveSwappedStage != CamshaftStage.Stock && CamshaftPart.IsStockCamBolted())
                ? ActiveSwappedStage
                : CamshaftStage.Stock;

            _engineController.SetActiveStage(targetStage);
        }

        private void LoadSavedCamshafts()
        {
            CamshaftModSaveData saveData = null;
            try
            {
                saveData = SaveLoad.DeserializeSaveFile<CamshaftModSaveData>(this, SaveFileName);
            }
            catch
            {
                return;
            }
            if (saveData == null) return;

            if (saveData.SaveFormatVersion != CamshaftModSaveData.CurrentFormatVersion)
            {
                ModConsole.Log("[PerformanceCamshafts] Reset old mod save data to STOCK for clean save binding.");
                SaveLoad.SerializeSaveFile(this, CreateCleanSaveData(), SaveFileName);
                return;
            }

            string mismatchReason;
            if (!IsSaveMatchingCurrentEs2(saveData, out mismatchReason))
            {
                ModConsole.Log(string.Format(
                    "[PerformanceCamshafts] Different MSC save file detected ({0}) - resetting camshaft state to STOCK.",
                    mismatchReason
                ));
                SaveLoad.SerializeSaveFile(this, CreateCleanSaveData(), SaveFileName);
                return;
            }

            ActiveSwappedStage = (CamshaftStage)saveData.ActiveSwappedStageId;

            if (saveData.HasStockDummy && ActiveSwappedStage != CamshaftStage.Stock)
            {
                Vector3 dPos = new Vector3(saveData.StockDummyPosX, saveData.StockDummyPosY, saveData.StockDummyPosZ);
                Quaternion dRot = new Quaternion(saveData.StockDummyRotX, saveData.StockDummyRotY, saveData.StockDummyRotZ, saveData.StockDummyRotW);
                _stockDummyProp = CamshaftPart.SpawnStockVisualDummy(dPos, dRot);
            }

            if (saveData.Entries != null)
            {
                foreach (CamshaftEntrySave entry in saveData.Entries)
                {
                    if (!entry.Purchased) continue;

                    CamshaftStage stage = (CamshaftStage)entry.StageId;
                    Vector3 pos = new Vector3(entry.PosX, entry.PosY, entry.PosZ);
                    Quaternion rot = new Quaternion(entry.RotX, entry.RotY, entry.RotZ, entry.RotW);

                    CamshaftPart part = SpawnPurchasedCamshaft(stage, pos, rot);
                    if (part != null && entry.Installed && stage == ActiveSwappedStage && CamshaftPart.IsStockCamInstalled())
                    {
                        part.SetSwappedInstalledState(true);
                        CamshaftPart.ApplyTintToStockCam(part.Spec.TintColor);
                    }
                }
            }

            if (ActiveSwappedStage != CamshaftStage.Stock && !CamshaftPart.IsStockCamInstalled())
            {
                ActiveSwappedStage = CamshaftStage.Stock;
            }
        }

        private static CamshaftModSaveData CreateCleanSaveData()
        {
            float money;
            bool hasMoney = TryGetPlayerMoney(out money);
            return new CamshaftModSaveData
            {
                SaveFormatVersion = CamshaftModSaveData.CurrentFormatVersion,
                SavedAtUtcTicks = DateTime.UtcNow.Ticks,
                HasMoneySnapshot = hasMoney,
                SavedPlayerMoney = money,
                ActiveSwappedStageId = (int)CamshaftStage.Stock
            };
        }

        private static bool IsSaveMatchingCurrentEs2(CamshaftModSaveData saveData, out string reason)
        {
            reason = string.Empty;

            if (saveData.HasMoneySnapshot)
            {
                float curMoney;
                if (TryGetPlayerMoney(out curMoney) && Mathf.Abs(curMoney - saveData.SavedPlayerMoney) > 1f)
                {
                    reason = "PlayerMoney changed";
                    return false;
                }
            }

            string es2Path = Path.Combine(Application.persistentDataPath, "defaultES2File.txt");
            if (File.Exists(es2Path) && saveData.SavedAtUtcTicks > 0)
            {
                long es2WriteTicks = File.GetLastWriteTimeUtc(es2Path).Ticks;
                if (Math.Abs(es2WriteTicks - saveData.SavedAtUtcTicks) > TimeSpan.FromSeconds(45).Ticks)
                {
                    reason = "defaultES2File timestamp mismatch";
                    return false;
                }
            }

            return true;
        }

        private static bool TryGetPlayerMoney(out float money)
        {
            money = 0f;
            if (PlayMakerGlobals.Instance == null) return false;

            FsmFloat moneyVar = PlayMakerGlobals.Instance.Variables.FindFsmFloat("PlayerMoney");
            if (moneyVar == null) return false;

            money = moneyVar.Value;
            return true;
        }
    }

    internal sealed class ModRuntimeBehaviour : MonoBehaviour
    {
        private PerformanceCamshaftsMod _mod;
        private EnginePerformanceController _controller;

        public void Initialize(PerformanceCamshaftsMod mod, EnginePerformanceController controller)
        {
            _mod = mod;
            _controller = controller;
        }

        private void FixedUpdate()
        {
            if (_controller != null)
            {
                _controller.ApplyTick();
            }
        }

        private void Update()
        {
            if (_mod != null)
            {
                _mod.TickSwapAndEngineState();
            }
        }

        private void LateUpdate()
        {
            if (_controller != null)
            {
                _controller.ApplyTick();
            }
        }
    }
}
