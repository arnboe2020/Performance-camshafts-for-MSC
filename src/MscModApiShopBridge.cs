using System;
using MscModApi.Shopping;
using MSCLoader;
using UnityEngine;

namespace PerformanceCamshafts
{
    /// <summary>
    /// Integrates Stage 1 and Stage 2 camshafts directly into MscModApi's global Fleetari shop
    /// using the exact MscModApi.Shopping signatures.
    /// </summary>
    public static class MscModApiShopBridge
    {
        public static bool IsRegisteredInMscModApi { get; private set; }
        public static string StatusMessage { get; private set; }

        public static bool TryRegisterAll(PerformanceCamshaftsMod mod, Vector3 fleetariSpawnPoint)
        {
            IsRegisteredInMscModApi = false;
            StatusMessage = "Not initialized";

            try
            {
                ShopBaseInfo baseInfo = new ShopBaseInfo(mod, null);

                ShopItem stage1Item = new ShopItem(
                    CamshaftCatalog.Stage1.DisplayName,
                    CamshaftCatalog.Stage1.Price,
                    fleetariSpawnPoint,
                    delegate
                    {
                        mod.SpawnPurchasedCamshaft(CamshaftStage.Stage1, fleetariSpawnPoint, Quaternion.identity);
                    },
                    string.Empty,
                    false
                );

                ShopItem stage2Item = new ShopItem(
                    CamshaftCatalog.Stage2.DisplayName,
                    CamshaftCatalog.Stage2.Price,
                    fleetariSpawnPoint,
                    delegate
                    {
                        mod.SpawnPurchasedCamshaft(CamshaftStage.Stage2, fleetariSpawnPoint, Quaternion.identity);
                    },
                    string.Empty,
                    false
                );

                Shop.Add(baseInfo, Shop.ShopLocation.Fleetari, new ShopItem[] { stage1Item, stage2Item });

                IsRegisteredInMscModApi = true;
                StatusMessage = "MscModApi Shop: OK";
                ModConsole.Log("[PerformanceCamshafts] Registered Stage 1 & Stage 2 in MscModApi Fleetari Shop.");
                return true;
            }
            catch (Exception ex)
            {
                IsRegisteredInMscModApi = false;
                StatusMessage = "Standalone Table Shop (MscModApi fallback)";
                ModConsole.Warning("[PerformanceCamshafts] MscModApi Shop.Add fallback (" + ex.Message + "); spawning counter tray instead.");
                return false;
            }
        }
    }
}
