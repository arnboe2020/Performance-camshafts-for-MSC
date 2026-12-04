using UnityEngine;

namespace PerformanceCamshafts
{
    /// <summary>
    /// Available camshaft performance tiers.
    /// </summary>
    public enum CamshaftStage
    {
        Stock = 0,
        Stage1 = 1,
        Stage2 = 2
    }

    /// <summary>
    /// Immutable specification for a purchasable performance camshaft.
    /// </summary>
    public sealed class CamshaftSpec
    {
        public CamshaftStage Stage { get; private set; }
        public string PartId { get; private set; }
        public string DisplayName { get; private set; }
        public float Price { get; private set; }
        public float HorsepowerMultiplier { get; private set; }
        public float TorqueMultiplier { get; private set; }
        public float PeakPowerRpmBonus { get; private set; }
        public float PeakTorqueRpmBonus { get; private set; }
        public float TargetRevLimiterRpm { get; private set; }
        public float TargetMaxRpm { get; private set; }
        public Color TintColor { get; private set; }

        public CamshaftSpec(
            CamshaftStage stage,
            string partId,
            string displayName,
            float price,
            float hpMultiplier,
            float torqueMultiplier,
            float peakPowerRpmBonus,
            float peakTorqueRpmBonus,
            float targetRevLimiterRpm,
            float targetMaxRpm,
            Color tintColor)
        {
            Stage = stage;
            PartId = partId;
            DisplayName = displayName;
            Price = price;
            HorsepowerMultiplier = hpMultiplier;
            TorqueMultiplier = torqueMultiplier;
            PeakPowerRpmBonus = peakPowerRpmBonus;
            PeakTorqueRpmBonus = peakTorqueRpmBonus;
            TargetRevLimiterRpm = targetRevLimiterRpm;
            TargetMaxRpm = targetMaxRpm;
            TintColor = tintColor;
        }
    }

    /// <summary>
    /// Central catalog defining Stage 1 (moderate HP) and Stage 2 (high-rev / high-HP) camshafts.
    /// </summary>
    public static class CamshaftCatalog
    {
        public static readonly CamshaftSpec Stage1 = new CamshaftSpec(
            stage: CamshaftStage.Stage1,
            partId: "camshaft_stage1",
            displayName: "STAGE 1 STREET CAMSHAFT",
            price: 1950f,
            hpMultiplier: 1.18f,          // Moderate +18% HP gain
            torqueMultiplier: 1.12f,      // +12% torque gain
            peakPowerRpmBonus: 650f,      // Power band shifts slightly higher
            peakTorqueRpmBonus: 450f,
            targetRevLimiterRpm: 8300f,   // Higher rev ceiling than stock
            targetMaxRpm: 8600f,
            tintColor: new Color(0.55f, 0.72f, 0.92f, 1f) // Brushed blue-steel tint
        );

        public static readonly CamshaftSpec Stage2 = new CamshaftSpec(
            stage: CamshaftStage.Stage2,
            partId: "camshaft_stage2",
            displayName: "STAGE 2 RACING CAMSHAFT",
            price: 3850f,
            hpMultiplier: 1.45f,          // Significant +45% HP gain
            torqueMultiplier: 1.28f,      // +28% torque gain
            peakPowerRpmBonus: 1500f,     // Aggressive top-end power band
            peakTorqueRpmBonus: 1100f,
            targetRevLimiterRpm: 9400f,   // High-revving racing limiter
            targetMaxRpm: 9800f,
            tintColor: new Color(0.92f, 0.30f, 0.24f, 1f) // Anodized crimson billet tint
        );

        public static CamshaftSpec GetSpec(CamshaftStage stage)
        {
            switch (stage)
            {
                case CamshaftStage.Stage1:
                    return Stage1;
                case CamshaftStage.Stage2:
                    return Stage2;
                default:
                    return null;
            }
        }
    }
}
