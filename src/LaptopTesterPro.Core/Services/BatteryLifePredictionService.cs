using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Service for predicting battery lifespan based on health and usage patterns
/// </summary>
public class BatteryLifePredictionService : IBatteryLifePredictionService
{
    /// <summary>
    /// Predicts remaining battery lifespan using Li-ion degradation model.
    /// Based on Battery University: capacity drops ~20% per 500 cycles.
    /// Formula: adjustedHealth = healthRatio × (1 - 0.2 × cycleCount / 500)
    /// Remaining months = adjustedHealth × 36 (3-year lifespan baseline)
    /// </summary>
    public BatteryLifePrediction PredictLifespan(BatteryInfo batteryInfo)
    {
        if (batteryInfo.HealthPercent < 0)
        {
            return new BatteryLifePrediction(
                RemainingMonths: 0,
                IsCritical: true,
                WarningMessage: "Unknown battery capacity",
                ConfidenceLevel: 0);
        }

        var healthPercent = Math.Min(batteryInfo.HealthPercent, 100.0); // Cap at 100%
        var cycleCount = Math.Max(0, batteryInfo.CycleCount);
        
        // Li-ion degradation model (Battery University)
        // healthRatio: current capacity / design capacity (0.0 to 1.0)
        var healthRatio = healthPercent / 100.0;
        
        // cycleImpact: degradation from charge cycles
        // ~20% capacity loss per 500 full cycles (standard Li-ion)
        var cycleImpact = Math.Max(0, 1.0 - 0.2 * cycleCount / 500.0);
        
        // Combined adjusted health factor
        var adjustedHealth = healthRatio * cycleImpact;
        
        // Remaining months: 36 months (3 years) × adjusted health
        // Below 20% adjusted health = effectively 0 months (unreliable)
        var remainingMonths = adjustedHealth > 0.2 
            ? (int)Math.Round(adjustedHealth * 36) 
            : adjustedHealth > 0.1 ? 1 : 0;
        
        // Critical: health < 40% OR cycles > 800 OR adjusted health < 30%
        var isCritical = healthPercent < 40 || cycleCount > 800 || adjustedHealth < 0.3;
        
        // Warning message using localization keys
        string? warningMessage = null;
        if (isCritical)
        {
            warningMessage = healthPercent < 40
                ? "battery.criticalHealth"
                : "battery.exceededCycles";
        }
        
        // Confidence: based on data quality (newer = more predictable)
        // Uses exponential decay: confidence = 0.9 × e^(-cycles/1500)
        var confidenceLevel = Math.Max(0.5, 0.9 * Math.Exp(-cycleCount / 1500.0));
        
        return new BatteryLifePrediction(
            RemainingMonths: remainingMonths,
            IsCritical: isCritical,
            WarningMessage: warningMessage,
            ConfidenceLevel: Math.Round(confidenceLevel, 2)
        );
    }
}

/// <summary>
/// Result of battery lifespan prediction
/// </summary>
public record BatteryLifePrediction(
    int RemainingMonths,
    bool IsCritical,
    string? WarningMessage,
    double ConfidenceLevel
);
