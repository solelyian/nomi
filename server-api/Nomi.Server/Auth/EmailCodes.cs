using Microsoft.EntityFrameworkCore;
using Nomi.Server.Data;
using Nomi.Server.Email;

namespace Nomi.Server.Auth;

/// Codes envoyés par email : un seul actif par usage, 30 minutes, 5 essais.
public class EmailCodes(NomiDbContext db, IEmailSender sender, TimeProvider clock, ILogger<EmailCodes> logger)
{
    public const int Length = 10;
    public const int MaxAttempts = 5;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    public async Task IssueAsync(User user, CodePurpose purpose, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        await db.EmailCodes
            .Where(c => c.UserId == user.Id && c.Purpose == purpose && c.UsedAt == null)
            .ExecuteDeleteAsync(cancellationToken);
        var code = Codes.New(Length);
        db.EmailCodes.Add(new EmailCode
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Purpose = purpose,
            CodeHash = Codes.Hash(Scope(user, purpose), code),
            CreatedAt = now,
            ExpiresAt = now.Add(Lifetime),
        });
        await db.SaveChangesAsync(cancellationToken);
        var (subject, body) = EmailTemplates.Code(user.Locale, purpose, code);
        // Un relais SMTP en panne ne doit ni faire échouer l'inscription ni révéler, sur
        // « mot de passe oublié », qu'un compte existe : l'échec est journalisé, l'app propose de renvoyer.
        try
        {
            await sender.SendAsync(user.Email, subject, body, cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Envoi du code {Purpose} impossible pour le compte {UserId}", purpose, user.Id);
        }
    }

    public async Task<bool> ConsumeAsync(User user, CodePurpose purpose, string input, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var current = await db.EmailCodes
            .Where(c => c.UserId == user.Id && c.Purpose == purpose && c.UsedAt == null && c.ExpiresAt > now)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (current is null) return false;
        // Incrément atomique : deux essais simultanés ne peuvent pas partager un même essai.
        var counted = await db.EmailCodes
            .Where(c => c.Id == current.Id && c.Attempts < MaxAttempts && c.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Attempts, c => c.Attempts + 1), cancellationToken);
        if (counted == 0 || !Codes.Matches(Scope(user, purpose), input, current.CodeHash)) return false;
        var used = await db.EmailCodes
            .Where(c => c.Id == current.Id && c.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedAt, now), cancellationToken);
        if (used != 1) return false;
        // Deux émissions simultanées peuvent laisser un code plus ancien : il ne doit pas redevenir valable.
        await db.EmailCodes
            .Where(c => c.UserId == user.Id && c.Purpose == purpose && c.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedAt, now), cancellationToken);
        return true;
    }

    private static string Scope(User user, CodePurpose purpose) => $"{purpose}:{user.Id}";
}
