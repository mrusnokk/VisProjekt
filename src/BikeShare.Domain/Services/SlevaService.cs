using BikeShare.Domain.Common;
using BikeShare.Domain.Entities;
using BikeShare.Domain.Interfaces;
using BikeShare.Domain.Security;

namespace BikeShare.Domain.Services;

public class SlevaService
{
    private readonly IXmlCatalogRepository _xmlCatalog;
    private readonly Func<IUnitOfWork> _uowFactory;
    private readonly IAppLogger _logger;

    public SlevaService(IXmlCatalogRepository xmlCatalog, Func<IUnitOfWork> uowFactory, IAppLogger logger)
    {
        _xmlCatalog = xmlCatalog;
        _uowFactory = uowFactory;
        _logger = logger;
    }

    public IReadOnlyList<SlevovaAkce> ZiskejVsechnyAkce() => _xmlCatalog.GetSlevoveAkce();

    public Cenik ZiskejAktivniCenik() => _xmlCatalog.GetActiveCenik(DateTime.UtcNow);

    public SlevovaAkce VytvoritSlevovouAkci(
        UserContext user,
        string nazev,
        decimal slevaProcent,
        DateTime platnostOd,
        DateTime platnostDo,
        IEnumerable<int> stanovisteIds)
    {
        if (user is null || user.Role != RoleUzivatele.Management)
            throw new UnauthorizedDomainException("Tvorba slevových akcí je povolena pouze pro roli Management.");

        var akce = new SlevovaAkce
        {
            Nazev = nazev?.Trim() ?? string.Empty,
            SlevaProcent = slevaProcent,
            PlatnostOd = platnostOd,
            PlatnostDo = platnostDo,
            JeAktivni = true,
            StanovisteIds = stanovisteIds.Distinct().ToList()
        };

        akce.Validate();

        try
        {
            _xmlCatalog.AddSlevovaAkce(akce);

            using var uow = _uowFactory();
            uow.BeginTransaction();
            uow.AuditLogy.Add(new AuditLog
            {
                UzivatelEmail = user.Email,
                Role = user.Role.ToString(),
                Akce = "UC21_CREATE_DISCOUNT",
                Entita = "SlevovaAkce",
                EntitaId = akce.Id,
                Detail = $"Vytvořena slevová akce '{akce.Nazev}' ({akce.SlevaProcent:0.#} %, {akce.PlatnostOd:dd.MM.yyyy}–{akce.PlatnostDo:dd.MM.yyyy})."
            });
            uow.Commit();

            return akce;
        }
        catch (Exception ex)
        {
            _logger.LogError("SlevaService.VytvoritSlevovouAkci", ex);
            throw;
        }
    }
}
