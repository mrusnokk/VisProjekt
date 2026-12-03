using BikeShare.Domain.Common;
using BikeShare.Domain.Entities;

namespace BikeShare.Domain.Interfaces;

public interface IZakaznikRepository
{
    Zakaznik? GetById(int id);
    Zakaznik? GetByEmail(string email);
    IReadOnlyList<Zakaznik> GetAll();
    void Update(Zakaznik zakaznik);
}

public interface IStanovisteRepository
{
    Stanoviste? GetById(int id);
    IReadOnlyList<Stanoviste> GetAll();
}

public interface IKoloRepository
{
    Kolo? GetById(int id);
    IReadOnlyList<Kolo> GetAll();
    IReadOnlyList<Kolo> GetByStanoviste(int stanovisteId);
    IReadOnlyList<Kolo> GetByStav(StavKola stav);
    Kolo? GetFirstAvailableAtStation(int stanovisteId);
    void Update(Kolo kolo);
}

public interface IVypujckaRepository
{
    Vypujcka? GetById(int id);
    Vypujcka? GetActiveByZakaznik(int zakaznikId);
    IReadOnlyList<Vypujcka> GetByZakaznik(int zakaznikId);
    void Add(Vypujcka vypujcka);
    void Update(Vypujcka vypujcka);
}

public interface IPlatbaRepository
{
    void Add(Platba platba);
    IReadOnlyList<Platba> GetByVypujcka(int vypujckaId);
}

public interface IServisniUkolRepository
{
    ServisniUkol? GetById(int id);
    IReadOnlyList<ServisniUkol> GetAll();
    IReadOnlyList<ServisniUkol> GetByKolo(int koloId);
    int CountActiveByTechnik(int technikId);
    void Add(ServisniUkol ukol);
    void Update(ServisniUkol ukol);
}

public interface IZamestnanecRepository
{
    Zamestnanec? GetById(int id);
    Zamestnanec? GetByEmail(string email);
    IReadOnlyList<Zamestnanec> GetByRole(RoleUzivatele role);
}

public interface IAuditLogRepository
{
    void Add(AuditLog log);
    IReadOnlyList<AuditLog> GetLatest(int count = 50);
}

public interface IUnitOfWork : IDisposable
{
    IZakaznikRepository Zakaznici { get; }
    IStanovisteRepository Stanoviste { get; }
    IKoloRepository Kola { get; }
    IVypujckaRepository Vypujcky { get; }
    IPlatbaRepository Platby { get; }
    IServisniUkolRepository ServisniUkoly { get; }
    IZamestnanecRepository Zamestnanci { get; }
    IAuditLogRepository AuditLogy { get; }

    void BeginTransaction();
    void Commit();
    void Rollback();
}

public interface IXmlCatalogRepository
{
    IReadOnlyList<Cenik> GetCeniky();
    Cenik GetActiveCenik(DateTime cas);
    IReadOnlyList<SlevovaAkce> GetSlevoveAkce();
    SlevovaAkce? FindActiveDiscount(int stanovisteId, DateTime cas);
    void AddSlevovaAkce(SlevovaAkce akce);
}

public interface IPlatebniBranaGateway
{
    bool OveritKartu(string tokenBrany);
    PaymentGatewayResult StrhnoutCastku(string tokenBrany, Money castka, bool simulovatSelhani = false);
}

public sealed record PaymentGatewayResult(bool Uspech, string Reference, string Zprava);

public interface IZamekGateway
{
    bool OdemknoutKolo(string macAdresaZamku);
    bool OveritUzamceni(string macAdresaZamku);
}

public interface IAppLogger
{
    void LogInfo(string operace, string zprava);
    void LogError(string operace, Exception ex);
}
