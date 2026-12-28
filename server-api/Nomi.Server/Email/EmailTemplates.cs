using Nomi.Server.Auth;
using Nomi.Server.Data;

namespace Nomi.Server.Email;

public static class EmailTemplates
{
    public static (string Subject, string Body) Code(string locale, CodePurpose purpose, string code)
    {
        var display = Codes.Display(code);
        var french = locale.StartsWith("fr", StringComparison.OrdinalIgnoreCase);
        return (purpose, french) switch
        {
            (CodePurpose.VerifyEmail, true) => ("Votre code de vérification Nomi",
                $"Bonjour,\n\nVoici le code pour confirmer votre adresse dans Nomi : {display}\n\nIl est valable 30 minutes. Si vous n'avez pas créé de compte Nomi, ignorez ce message.\n\nNomi"),
            (CodePurpose.VerifyEmail, false) => ("Your Nomi verification code",
                $"Hello,\n\nHere is the code to confirm your address in Nomi: {display}\n\nIt is valid for 30 minutes. If you did not create a Nomi account, ignore this message.\n\nNomi"),
            (_, true) => ("Réinitialiser votre mot de passe Nomi",
                $"Bonjour,\n\nVoici le code pour choisir un nouveau mot de passe dans Nomi : {display}\n\nIl est valable 30 minutes. Si vous n'avez rien demandé, ignorez ce message : votre mot de passe ne change pas.\n\nNomi"),
            _ => ("Reset your Nomi password",
                $"Hello,\n\nHere is the code to choose a new password in Nomi: {display}\n\nIt is valid for 30 minutes. If you did not ask for this, ignore this message: your password stays the same.\n\nNomi"),
        };
    }
}
