using System;
using System.Collections.Generic;

namespace PerformanceCamshafts
{
    [Serializable]
    public class CamshaftEntrySave
    {
        public int StageId;
        public bool Purchased;
        public bool Installed;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float RotX;
        public float RotY;
        public float RotZ;
        public float RotW;
    }

    [Serializable]
    public class CamshaftModSaveData
    {
        public const int CurrentFormatVersion = 2;

        public int SaveFormatVersion;
        public long SavedAtUtcTicks;
        public bool HasMoneySnapshot;
        public float SavedPlayerMoney;

        public int ActiveSwappedStageId;
        public bool HasStockDummy;
        public float StockDummyPosX;
        public float StockDummyPosY;
        public float StockDummyPosZ;
        public float StockDummyRotX;
        public float StockDummyRotY;
        public float StockDummyRotZ;
        public float StockDummyRotW;
        public List<CamshaftEntrySave> Entries = new List<CamshaftEntrySave>();
    }
}
