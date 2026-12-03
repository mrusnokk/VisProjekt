using BikeShare.Domain.Common;
using BikeShare.Domain.Entities;
using BikeShare.Domain.Interfaces;
using BikeShare.Domain.Observers;
using BikeShare.Domain.Pricing;
using BikeShare.Domain.Security;

namespace BikeShare.Domain.Services;

public sealed record StanovistePrehledDto(
    int Id,
    string Nazev,
    string Adresa,
    int Kapacita,
    int VolnaKola,
    int VolnaMista,
    string? AktivniSlevaPopis);

public sealed record VypujckaPrehledDto(
    int Id,
    int KoloId,
    string KodKola,
    DateTime CasStart,
    DateTime? CasKonec,
    Money Cena,
    StavVypujcky Stav);

public sealed record VypujckaStartResult(
    bool Uspech,
    string Zprava,
    int? VypujckaId = null,
    string? KodKola = null,
    StanovistePrehledDto? DoporucenaStanice = null,
    double? VzdalenostKm = null);

public sealed record VypujckaKonecResult(
    bool Uspech,
    bool PlatbaSchvalena,
    string Zprava,
    Money VypoctenaCena,
    int DelkaMinuty,
    string PouzitaSleva);

public class VypujckaService
{
    private readonly Func<IUnitOfWork> _uowFactory;
    private readonly IXmlCatalogRepository _xmlCatalog;
    private readonly IPlatebniBranaGateway _platebniBrana;
    private readonly IZamekGateway _zamekGateway;
    private readonly IPricingStrategy _pricingStrategy;
    private readonly IAppLogger _logger;
    private readonly List<IBikeDefectObserver> _defectObservers = new();

    public VypujckaService(
        Func<IUnitOfWork> uowFactory,
        IXmlCatalogRepository xmlCatalog,
        IPlatebniBranaGateway platebniBrana,
        IZamekGateway zamekGateway,
        IPricingStrategy pricingStrategy,
        IAppLogger logger,
        IEnumerable<IBikeDefectObserver>? defectObservers = null)
    {
        _uowFactory = uowFactory;
        _xmlCatalog = xmlCatalog;
        _platebniBrana = platebniBrana;
        _zamekGateway = zamekGateway;
        _pricingStrategy = pricingStrategy;
        _logger = logger;
        if (defectObservers is not null)
        {
            _defectObservers.AddRange(defectObservers);
        }
    }

    public void RegisterDefectObserver(IBikeDefectObserver observer)
    {
        if (!_defectObservers.Contains(observer))
            _defectObservers.Add(observer);
    }

    public void UnregisterDefectObserver(IBikeDefectObserver observer) => _defectObservers.Remove(observer);

    public IReadOnlyList<StanovistePrehledDto> ZiskejPrehledStanovist()
    {
        using var uow = _uowFactory();
        var stanice = uow.Stanoviste.GetAll();
        var now = DateTime.UtcNow;
        var result = new List<StanovistePrehledDto>();

        foreach (var s in stanice)
        {
            var kola = uow.Kola.GetByStanoviste(s.Id);
            var volna = kola.Count(k => k.Stav == StavKola.Dostupne);
            var volnaMista = Math.Max(0, s.Kapacita - kola.Count);
            var sleva = _xmlCatalog.FindActiveDiscount(s.Id, now);
            var slevaPopis = sleva is not null ? $"{sleva.Nazev} (-{sleva.SlevaProcent:0.#} %)" : null;

            result.Add(new StanovistePrehledDto(s.Id, s.Nazev, s.Adresa, s.Kapacita, volna, volnaMista, slevaPopis));
        }

        return result;
    }

    public bool JeZakaznikZablokovan(UserContext user)
    {
        EnsureRole(user, RoleUzivatele.Zakaznik);
        using var uow = _uowFactory();
        return uow.Zakaznici.GetById(user.UserId)?.JeZablokovan ?? false;
    }

    public Money UhraditDluhAOdblokovat(UserContext user)
    {
        EnsureRole(user, RoleUzivatele.Zakaznik);

        using var uow = _uowFactory();
        var zakaznik = uow.Zakaznici.GetById(user.UserId)
            ?? throw new EntityNotFoundException("Zákazník nebyl nalezen.");

        var neuhrazene = uow.Vypujcky.GetByZakaznik(zakaznik.Id)
            .Where(v => v.Stav == StavVypujcky.Neuhrazeno)
            .ToList();

        var karta = zakaznik.ZiskejPlatnouKartu()
            ?? throw new DomainValidationException("Nemáte uloženou platnou platební kartu.");

        var celkem = Money.Zero();
        foreach (var v in neuhrazene)
            celkem = celkem.Add(v.Cena);

        if (celkem.Amount > 0)
        {
            var vysledek = _platebniBrana.StrhnoutCastku(karta.TokenBrany, celkem, simulovatSelhani: false);
            if (!vysledek.Uspech)
                throw new DomainValidationException($"Úhrada dluhu selhala: {vysledek.Zprava}");

            try
            {
                uow.BeginTransaction();
                foreach (var v in neuhrazene)
                {
                    v.UhraditDluh();
                    uow.Vypujcky.Update(v);
                    uow.Platby.Add(new Platba(v.Id, karta.Id, v.Cena, VysledekPlatby.Schvaleno, vysledek.Reference));
                }

                zakaznik.Odblokovat();
                uow.Zakaznici.Update(zakaznik);

                uow.AuditLogy.Add(new AuditLog
                {
                    UzivatelEmail = user.Email,
                    Role = user.Role.ToString(),
                    Akce = "UC06_PAY_DEBT_UNBLOCK",
                    Entita = "Zakaznik",
                    EntitaId = zakaznik.Id,
                    Detail = $"Uhrazen dluh {celkem} za {neuhrazene.Count} výpůjček. Účet zákazníka odblokován."
                });

                uow.Commit();
            }
            catch (Exception ex)
            {
                uow.Rollback();
                _logger.LogError("VypujckaService.UhraditDluhAOdblokovat", ex);
                throw;
            }
        }
        else if (zakaznik.JeZablokovan)
        {
            uow.BeginTransaction();
            zakaznik.Odblokovat();
            uow.Zakaznici.Update(zakaznik);
            uow.Commit();
        }

        return celkem;
    }

    public VypujckaPrehledDto? ZiskejAktivniVypujcku(UserContext user)
    {
        EnsureRole(user, RoleUzivatele.Zakaznik);
        using var uow = _uowFactory();
        var v = uow.Vypujcky.GetActiveByZakaznik(user.UserId);
        if (v is null) return null;

        var kodKola = v.Kolo?.KodKola ?? $"#{v.KoloId}";
        return new VypujckaPrehledDto(v.Id, v.KoloId, kodKola, v.CasStart, v.CasKonec, v.Cena, v.Stav);
    }

    public IReadOnlyList<VypujckaPrehledDto> ZiskejHistoriiVypujcek(UserContext user)
    {
        EnsureRole(user, RoleUzivatele.Zakaznik);
        using var uow = _uowFactory();
        return uow.Vypujcky.GetByZakaznik(user.UserId)
            .Select(v => new VypujckaPrehledDto(
                v.Id,
                v.KoloId,
                v.Kolo?.KodKola ?? $"#{v.KoloId}",
                v.CasStart,
                v.CasKonec,
                v.Cena,
                v.Stav))
            .ToList();
    }

    public VypujckaStartResult VytvoritVypujcku(UserContext user, int stanovisteId)
    {
        EnsureRole(user, RoleUzivatele.Zakaznik);

        using var uow = _uowFactory();
        var zakaznik = uow.Zakaznici.GetById(user.UserId)
            ?? throw new EntityNotFoundException("Zákazník nebyl nalezen.");

        if (zakaznik.JeZablokovan)
            throw new DomainValidationException("Váš účet je dočasně zablokován kvůli neuhrazené výpůjčce.");

        if (uow.Vypujcky.GetActiveByZakaznik(zakaznik.Id) is not null)
            throw new DomainValidationException("Již máte jednu probíhající výpůjčku.");

        var vybraneStanoviste = uow.Stanoviste.GetById(stanovisteId)
            ?? throw new EntityNotFoundException("Zvolené stanoviště neexistuje.");

        var volneKolo = uow.Kola.GetFirstAvailableAtStation(stanovisteId);
        if (volneKolo is null)
        {

            var alternativa = NajdiNejblizsiAlternativu(uow, vybraneStanoviste);
            if (alternativa is not null)
            {
                return new VypujckaStartResult(
                    Uspech: false,
                    Zprava: $"Nedostatek volných kol na stanici {vybraneStanoviste.Nazev}. Nejbližší dostupná stanice je {alternativa.Value.Dto.Nazev} ({alternativa.Value.VzdalenostKm:0.00} km).",
                    DoporucenaStanice: alternativa.Value.Dto,
                    VzdalenostKm: alternativa.Value.VzdalenostKm);
            }

            return new VypujckaStartResult(
                Uspech: false,
                Zprava: $"Nedostatek volných kol na stanici {vybraneStanoviste.Nazev} a v okruhu 2 km není jiná dostupná stanice.");
        }

        var karta = zakaznik.ZiskejPlatnouKartu();
        if (karta is null || !_platebniBrana.OveritKartu(karta.TokenBrany))
            throw new DomainValidationException("Nemáte uloženou platnou platební kartu.");

        var cenik = _xmlCatalog.GetActiveCenik(DateTime.UtcNow);

        try
        {
            uow.BeginTransaction();

            volneKolo.Vypujcit();
            uow.Kola.Update(volneKolo);

            var vypujcka = new Vypujcka(zakaznik.Id, volneKolo.Id, stanovisteId, cenik.Id);
            uow.Vypujcky.Add(vypujcka);

            var odemceno = _zamekGateway.OdemknoutKolo(volneKolo.MacAdresaZamku);
            if (!odemceno)
                throw new InvalidOperationException("Nepodařilo se odemknout elektronický zámek kola.");

            uow.AuditLogy.Add(new AuditLog
            {
                UzivatelEmail = user.Email,
                Role = user.Role.ToString(),
                Akce = "UC05_START_RENTAL",
                Entita = "Vypujcka",
                EntitaId = vypujcka.Id,
                Detail = $"Vypůjčeno kolo {volneKolo.KodKola} ze stanice {vybraneStanoviste.Nazev}."
            });

            uow.Commit();

            return new VypujckaStartResult(
                Uspech: true,
                Zprava: $"Výpůjčka byla zahájena. Zámek kola {volneKolo.KodKola} je odemčen.",
                VypujckaId: vypujcka.Id,
                KodKola: volneKolo.KodKola);
        }
        catch (Exception ex)
        {
            uow.Rollback();
            _logger.LogError("VypujckaService.VytvoritVypujcku", ex);
            throw;
        }
    }

    public VypujckaKonecResult UkoncitVypujcku(
        UserContext user,
        int vypujckaId,
        int ciloveStanovisteId,
        bool simulovatSelhaniPlatby = false)
    {
        EnsureRole(user, RoleUzivatele.Zakaznik);

        using var uow = _uowFactory();
        var vypujcka = uow.Vypujcky.GetById(vypujckaId)
            ?? throw new EntityNotFoundException("Výpůjčka nebyla nalezena.");

        if (vypujcka.ZakaznikId != user.UserId)
            throw new UnauthorizedDomainException("Nemáte oprávnění ukončit výpůjčku jiného zákazníka.");

        if (vypujcka.Stav != StavVypujcky.Probiha)
            throw new DomainValidationException("Tato výpůjčka již byla ukončena.");

        var ciloveStanoviste = uow.Stanoviste.GetById(ciloveStanovisteId)
            ?? throw new EntityNotFoundException("Cílové stanoviště neexistuje.");

        var kolo = uow.Kola.GetById(vypujcka.KoloId)
            ?? throw new EntityNotFoundException("Kolo nebylo nalezeno.");

        var zakaznik = uow.Zakaznici.GetById(vypujcka.ZakaznikId)
            ?? throw new EntityNotFoundException("Zákazník nebyl nalezen.");

        if (!_zamekGateway.OveritUzamceni(kolo.MacAdresaZamku))
            throw new DomainValidationException("Kolo není bezpečně uzamčeno ve stojanu.");

        var casKonec = DateTime.UtcNow;
        var minuty = vypujcka.VypocitejDelkuVMinutach(casKonec);
        var cenik = _xmlCatalog.GetActiveCenik(casKonec);
        var sleva = _xmlCatalog.FindActiveDiscount(vypujcka.StanovisteStartId, vypujcka.CasStart);

        IDiscountPolicy discountPolicy = sleva is not null
            ? new PercentageDiscountPolicy(sleva.Id, sleva.Nazev, sleva.SlevaProcent)
            : NoDiscountPolicy.Instance;

        var vyslednaCena = _pricingStrategy.Calculate(minuty, cenik.CenaZaMinutu, discountPolicy);

        var karta = zakaznik.ZiskejPlatnouKartu()
            ?? throw new DomainValidationException("Zákazník nemá přiřazenou platební kartu.");

        var vysledekBrany = _platebniBrana.StrhnoutCastku(karta.TokenBrany, vyslednaCena, simulovatSelhaniPlatby);

        try
        {
            uow.BeginTransaction();

            kolo.VratitNaStanoviste(ciloveStanoviste.Id);
            uow.Kola.Update(kolo);

            if (vysledekBrany.Uspech)
            {
                vypujcka.UkoncitUspesne(ciloveStanoviste.Id, casKonec, vyslednaCena, discountPolicy.SlevovaAkceId);
                uow.Vypujcky.Update(vypujcka);

                var platba = new Platba(vypujcka.Id, karta.Id, vyslednaCena, VysledekPlatby.Schvaleno, vysledekBrany.Reference);
                uow.Platby.Add(platba);

                uow.AuditLogy.Add(new AuditLog
                {
                    UzivatelEmail = user.Email,
                    Role = user.Role.ToString(),
                    Akce = "UC06_FINISH_RENTAL_PAID",
                    Entita = "Vypujcka",
                    EntitaId = vypujcka.Id,
                    Detail = $"Vráceno kolo {kolo.KodKola} na {ciloveStanoviste.Nazev}. Cena: {vyslednaCena} ({discountPolicy.Nazev})."
                });

                uow.Commit();

                return new VypujckaKonecResult(
                    Uspech: true,
                    PlatbaSchvalena: true,
                    Zprava: $"Výpůjčka ukončena a uhrazena ({vyslednaCena}, délka {minuty} min, sleva: {discountPolicy.Nazev}).",
                    VypoctenaCena: vyslednaCena,
                    DelkaMinuty: minuty,
                    PouzitaSleva: discountPolicy.Nazev);
            }
            else
            {

                vypujcka.UkoncitJakoNeuhrazenou(ciloveStanoviste.Id, casKonec, vyslednaCena, discountPolicy.SlevovaAkceId);
                uow.Vypujcky.Update(vypujcka);

                zakaznik.Zablokovat();
                uow.Zakaznici.Update(zakaznik);

                var platba = new Platba(vypujcka.Id, karta.Id, vyslednaCena, VysledekPlatby.Zamitnuto, vysledekBrany.Reference);
                uow.Platby.Add(platba);

                uow.AuditLogy.Add(new AuditLog
                {
                    UzivatelEmail = user.Email,
                    Role = user.Role.ToString(),
                    Akce = "UC06_FINISH_RENTAL_PAYMENT_FAILED",
                    Entita = "Vypujcka",
                    EntitaId = vypujcka.Id,
                    Detail = $"Platba {vyslednaCena} zamítnuta ({vysledekBrany.Zprava}). Zákazník dočasně zablokován."
                });

                uow.Commit();

                return new VypujckaKonecResult(
                    Uspech: true,
                    PlatbaSchvalena: false,
                    Zprava: $"Platba selhala ({vysledekBrany.Zprava}), prosím uhraďte dluh {vyslednaCena} manuálně. Další výpůjčky jsou dočasně zablokovány.",
                    VypoctenaCena: vyslednaCena,
                    DelkaMinuty: minuty,
                    PouzitaSleva: discountPolicy.Nazev);
            }
        }
        catch (Exception ex)
        {
            uow.Rollback();
            _logger.LogError("VypujckaService.UkoncitVypujcku", ex);
            throw;
        }
    }

    public ServisniUkol NahlasitDefekt(UserContext user, int vypujckaId, string typZavady, string popisZavady)
    {
        EnsureRole(user, RoleUzivatele.Zakaznik);

        if (string.IsNullOrWhiteSpace(typZavady))
            throw new DomainValidationException("Vyberte prosím typ závady.");

        using var uow = _uowFactory();
        var vypujcka = uow.Vypujcky.GetById(vypujckaId)
            ?? throw new EntityNotFoundException("Výpůjčka nebyla nalezena.");

        if (vypujcka.ZakaznikId != user.UserId)
            throw new UnauthorizedDomainException("Nemáte oprávnění nahlásit defekt u cizí výpůjčky.");

        var kolo = uow.Kola.GetById(vypujcka.KoloId)
            ?? throw new EntityNotFoundException("Kolo nebylo nalezeno.");

        ServisniUkol ukol;
        try
        {
            uow.BeginTransaction();

            kolo.OznacitJakoPorouchane();
            uow.Kola.Update(kolo);

            if (vypujcka.Stav == StavVypujcky.Probiha)
            {
                vypujcka.UkoncitUspesne(vypujcka.StanovisteStartId, DateTime.UtcNow, Money.Zero(), null);
                uow.Vypujcky.Update(vypujcka);
            }

            ukol = new ServisniUkol(kolo.Id, typZavady, popisZavady, PrioritaUkolu.Vysoka);
            uow.ServisniUkoly.Add(ukol);

            uow.AuditLogy.Add(new AuditLog
            {
                UzivatelEmail = user.Email,
                Role = user.Role.ToString(),
                Akce = "UC07_REPORT_DEFECT",
                Entita = "Kolo",
                EntitaId = kolo.Id,
                Detail = $"Nahlášen defekt '{typZavady}' na kole {kolo.KodKola}. Kolo přepnuto na Mimo provoz, výpůjčka #{vypujcka.Id} bezplatně ukončena."
            });

            uow.Commit();
        }
        catch (Exception ex)
        {
            uow.Rollback();
            _logger.LogError("VypujckaService.NahlasitDefekt", ex);
            throw;
        }

        var defectEvent = new BikeDefectEvent(
            kolo.Id, kolo.KodKola, ukol.Id, ukol.TypZavady, ukol.PopisZavady, user.Email, DateTime.UtcNow);
        foreach (var observer in _defectObservers)
        {
            observer.OnDefectReported(defectEvent);
        }

        return ukol;
    }

    private (StanovistePrehledDto Dto, double VzdalenostKm)? NajdiNejblizsiAlternativu(IUnitOfWork uow, Stanoviste zdroj)
    {
        var vsechny = uow.Stanoviste.GetAll().Where(s => s.Id != zdroj.Id);
        (StanovistePrehledDto Dto, double VzdalenostKm)? nejlepsi = null;

        foreach (var s in vsechny)
        {
            var vzdalenost = zdroj.VypocitejVzdalenostKm(s);
            if (vzdalenost > 2.0)
                continue;

            var kola = uow.Kola.GetByStanoviste(s.Id);
            var volna = kola.Count(k => k.Stav == StavKola.Dostupne);
            if (volna <= 0)
                continue;

            if (nejlepsi is null || vzdalenost < nejlepsi.Value.VzdalenostKm)
            {
                var dto = new StanovistePrehledDto(s.Id, s.Nazev, s.Adresa, s.Kapacita, volna, Math.Max(0, s.Kapacita - kola.Count), null);
                nejlepsi = (dto, vzdalenost);
            }
        }

        return nejlepsi;
    }

    private static void EnsureRole(UserContext user, RoleUzivatele required)
    {
        if (user is null || user.Role != required)
            throw new UnauthorizedDomainException($"Operace vyžaduje roli {required}.");
    }
}
