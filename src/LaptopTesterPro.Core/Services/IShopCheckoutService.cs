using LaptopTesterPro.Core.Models;

namespace LaptopTesterPro.Core.Services;

/// <summary>
/// Shop Checkout (v3.6) — orchestrates a short hardware suite for used-laptop buy/sell,
/// produces one overall score + risk bullets. Export UI is PR2–PR4.
/// </summary>
public interface IShopCheckoutService
{
    /// <summary>
    /// Run the checkout suite (hardware, anti-fake, drivers, startup, battery snapshot).
    /// Fail-soft: individual module failures do not abort the whole session.
    /// </summary>
    Task<ShopCheckoutSession> RunAsync(
        ShopCheckoutRequest request,
        IProgress<ShopCheckoutProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Sell = shop selling a machine; Buy = customer evaluating a purchase.</summary>
public enum ShopCheckoutMode
{
    Sell = 0,
    Buy = 1
}

public record ShopCheckoutRequest(
    ShopCheckoutMode Mode = ShopCheckoutMode.Sell,
    string? Note = null
);

public record ShopCheckoutProgress(
    string ModuleKey,
    string Message,
    int PercentComplete
);

public record ShopCheckoutSession(
    string SessionId,
    DateTime StartedAt,
    DateTime CompletedAt,
    ShopCheckoutMode Mode,
    string? Note,
    DriverHealthReport? Drivers,
    StartupAuditReport? Startup,
    AntiFakeReport? AntiFake,
    BatteryInfo? Battery,
    HardwareReport? Hardware,
    int OverallScore,
    string VerdictBand,
    string VerdictBrushKey,
    IReadOnlyList<string> RiskBullets,
    IReadOnlyList<string> ModuleErrors,
    StorageHealthInfo? Storage = null
);
