using BikeShare.Domain.Common;
using BikeShare.Domain.Entities;
using BikeShare.Domain.Interfaces;
using BikeShare.Domain.Security;

namespace BikeShare.Domain.Services;

public sealed record TechnikVytizeniDto(int Id, string Jmeno, string Email, int AktivniUkoly, bool JePretizen);

public sealed record ServisniUkolPrehledDto(
    int Id,
    int KoloId,
    string KodKola,
    string TypZavady,
    string PopisZavady,
    PrioritaUkolu Priorita,
    StavUkolu Stav,
    string TechnikJmeno,
    DateTime Vytvoreno);

public class ServisService
{
    public const int MaxAktivnichUkoluNaTechnika = 5;

    private readonly Func<IUnitOfWork> _uowFactory;
    private readonly IAppLogger _logger;

    public ServisService(Func<IUnitOfWork> uowFactory, IAppLogger logger)
    {
        _uowFactory = uowFactory;
        _logger = logger;
    }

    public IReadOnlyList<Kolo> ZiskejPorouchanaKola(UserContext user)
    {
        EnsureDispecer(user);
        using var uow = _uowFactory();
        return uow.Kola.GetByStav(StavKola.MimoProvoz);
    }

    public IReadOnlyList<TechnikVytizeniDto> ZiskejTechnikySVytizenim(UserContext user)
    {
        EnsureDispecer(user);
        using var uow = _uowFactory();
        var technici = uow.Zamestnanci.GetByRole(RoleUzivatele.Technik);
        var list = new List<TechnikVytizeniDto>();

        foreach (var t in technici)
        {
            var aktivni = uow.ServisniUkoly.CountActiveByTechnik(t.Id);
            list.Add(new TechnikVytizeniDto(t.Id, t.Jmeno, t.Email, aktivni, aktivni >= MaxAktivnichUkoluNaTechnika));
        }

        return list;
    }

    public IReadOnlyList<ServisniUkolPrehledDto> ZiskejPrehledUkolu(UserContext user)
    {
        EnsureDispecer(user);
        using var uow = _uowFactory();
        var ukoly = uow.ServisniUkoly.GetAll();
        var technici = uow.Zamestnanci.GetByRole(RoleUzivatele.Technik).ToDictionary(t => t.Id, t => t.Jmeno);
        var kola = uow.Kola.GetAll().ToDictionary(k => k.Id, k => k.KodKola);

        return ukoly.Select(u => new ServisniUkolPrehledDto(
            u.Id,
            u.KoloId,
            kola.TryGetValue(u.KoloId, out var kod) ? kod : $"Kolo #{u.KoloId}",
            u.TypZavady,
            u.PopisZavady,
            u.Priorita,
            u.Stav,
            u.TechnikId.HasValue && technici.TryGetValue(u.TechnikId.Value, out var jmeno) ? jmeno : "(nepřiřazeno)",
            u.CreatedAt)).ToList();
    }

    public IReadOnlyList<AuditLog> ZiskejAuditLogy(UserContext user, int count = 50)
    {
        EnsureDispecer(user);
        using var uow = _uowFactory();
        return uow.AuditLogy.GetLatest(count);
    }

    public ServisniUkol VytvoritAPriraditUkol(
        UserContext user,
        int koloId,
        int technikId,
        string typZavady,
        string popisZavady,
        PrioritaUkolu priorita)
    {
        EnsureDispecer(user);

        using var uow = _uowFactory();
        var kolo = uow.Kola.GetById(koloId)
            ?? throw new EntityNotFoundException("Vybrané kolo neexistuje.");

        var technik = uow.Zamestnanci.GetById(technikId);
        if (technik is null || technik.Role != RoleUzivatele.Technik)
            throw new EntityNotFoundException("Vybraný servisní technik neexistuje.");

        var aktivniUkoly = uow.ServisniUkoly.CountActiveByTechnik(technik.Id);
        if (aktivniUkoly >= MaxAktivnichUkoluNaTechnika)
            throw new DomainValidationException(
                $"Technik {technik.Jmeno} je plně vytížen ({aktivniUkoly}/{MaxAktivnichUkoluNaTechnika} aktivních úkolů), vyberte prosím jiného.");

        try
        {
            uow.BeginTransaction();

            if (kolo.Stav != StavKola.MimoProvoz)
            {
                kolo.OznacitJakoPorouchane();
                uow.Kola.Update(kolo);
            }

            var ukol = new ServisniUkol(kolo.Id, typZavady, popisZavady, priorita, technik.Id);
            uow.ServisniUkoly.Add(ukol);

            uow.AuditLogy.Add(new AuditLog
            {
                UzivatelEmail = user.Email,
                Role = user.Role.ToString(),
                Akce = "UC15_ASSIGN_SERVICE_TASK",
                Entita = "ServisniUkol",
                EntitaId = ukol.Id,
                Detail = $"Úkol '{typZavady}' pro kolo {kolo.KodKola} přiřazen technikovi {technik.Jmeno} (priorita {priorita})."
            });

            uow.Commit();
            return ukol;
        }
        catch (Exception ex)
        {
            uow.Rollback();
            _logger.LogError("ServisService.VytvoritAPriraditUkol", ex);
            throw;
        }
    }

    private static void EnsureDispecer(UserContext user)
    {
        if (user is null || user.Role != RoleUzivatele.Dispecer)
            throw new UnauthorizedDomainException("Operace je povolena pouze pro roli Dispečer.");
    }
}
