using Microsoft.EntityFrameworkCore;
using Nomi.Server.Auth;

namespace Nomi.Server.Data;

/// Commandes d'exploitation : `migrate` (job de déploiement) et `invite` (bêta privée).
public static class Commands
{
    public static async Task<int?> RunAsync(WebApplication app, string[] args)
    {
        if (args.Length == 0) return null;
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NomiDbContext>();
        switch (args[0])
        {
            case "migrate":
                await db.Database.MigrateAsync();
                Console.WriteLine("Migrations appliquées.");
                return 0;
            case "invite":
                var uses = Option(args, "--uses", 1);
                var days = Option(args, "--days", 30);
                if (uses is < 1 or > 10000 || days is < 1 or > 365)
                {
                    Console.Error.WriteLine("invite [--uses 1-10000] [--days 1-365]");
                    return 2;
                }
                var code = Codes.New(16);
                var now = DateTimeOffset.UtcNow;
                db.BetaInvites.Add(new BetaInvite
                {
                    Id = Guid.NewGuid(),
                    CodeHash = Codes.Hash("invite", code),
                    MaxUses = uses,
                    CreatedAt = now,
                    ExpiresAt = now.AddDays(days),
                });
                await db.SaveChangesAsync();
                Console.WriteLine($"{code[..4]}-{code[4..8]}-{code[8..12]}-{code[12..]}");
                return 0;
            default:
                return null;
        }
    }

    private static int Option(string[] args, string name, int fallback)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out var value) ? value : fallback;
    }
}
