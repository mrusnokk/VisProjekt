using BikeShare.Domain.Common;
using BikeShare.Domain.Interfaces;
using BikeShare.Domain.Security;

namespace BikeShare.Domain.Services;

public class AuthService
{
    private readonly Func<IUnitOfWork> _uowFactory;
    private readonly IAppLogger _logger;

    public AuthService(Func<IUnitOfWork> uowFactory, IAppLogger logger)
    {
        _uowFactory = uowFactory;
        _logger = logger;
    }

    public UserContext? Prihlasit(string email, string heslo)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(heslo))
            return null;

        var normalized = email.Trim().ToLowerInvariant();
        using var uow = _uowFactory();

        var zakaznik = uow.Zakaznici.GetByEmail(normalized);
        if (zakaznik is not null && PasswordHasher.Verify(heslo, zakaznik.PasswordSalt, zakaznik.PasswordHash))
        {
            _logger.LogInfo("AuthService.Prihlasit", $"Úspěšné přihlášení zákazníka {zakaznik.Email}.");
            return new UserContext(zakaznik.Id, zakaznik.Jmeno, zakaznik.Email, RoleUzivatele.Zakaznik);
        }

        var zamestnanec = uow.Zamestnanci.GetByEmail(normalized);
        if (zamestnanec is not null && PasswordHasher.Verify(heslo, zamestnanec.PasswordSalt, zamestnanec.PasswordHash))
        {
            _logger.LogInfo("AuthService.Prihlasit", $"Úspěšné přihlášení zaměstnance {zamestnanec.Email} ({zamestnanec.Role}).");
            return new UserContext(zamestnanec.Id, zamestnanec.Jmeno, zamestnanec.Email, zamestnanec.Role);
        }

        _logger.LogInfo("AuthService.Prihlasit", $"Neúspěšný pokus o přihlášení pro {normalized}.");
        return null;
    }
}
