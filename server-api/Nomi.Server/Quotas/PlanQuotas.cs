using Nomi.Server.Data;

namespace Nomi.Server.Quotas;

/// Frontières d'usage par forfait — production_freemium_design.md §2.
/// Ultra = illimité (null). Pro = 10× le gratuit, par construction.
public static class PlanQuotas
{
    public enum Period
    {
        Day,
        Month,
        Fixed
    }

    public record Meter(string Name, long FreeLimit, Period Period);

    public static readonly Meter[] Meters =
    [
        new("chat_requests", 20, Period.Day),
        new("transcription_minutes", 30, Period.Month),
        new("revision_sheets", 5, Period.Month),
        new("documents", 3, Period.Month),
        new("routines", 3, Period.Fixed),
    ];

    /// null = illimité (Ultra).
    public static long? Limit(PlanTier plan, Meter meter) => plan switch
    {
        PlanTier.Ultra => null,
        PlanTier.Pro => meter.FreeLimit * 10,
        _ => meter.FreeLimit,
    };

    public static string PeriodKey(Meter meter, DateTimeOffset now) => meter.Period switch
    {
        Period.Day => now.UtcDateTime.ToString("yyyy-MM-dd"),
        Period.Month => now.UtcDateTime.ToString("yyyy-MM"),
        _ => "fixed",
    };

    public static Meter? Find(string name) => Meters.FirstOrDefault(m => m.Name == name);
}
