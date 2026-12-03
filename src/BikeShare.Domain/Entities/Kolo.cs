using BikeShare.Domain.Common;

namespace BikeShare.Domain.Entities;

public class Kolo : BaseEntity
{
    public string KodKola { get; private set; }
    public string MacAdresaZamku { get; private set; }
    public StavKola Stav { get; private set; }
    public int? StanovisteId { get; private set; }

    public Kolo(string kodKola, string macAdresaZamku, int? stanovisteId, StavKola stav = StavKola.Dostupne)
    {
        if (string.IsNullOrWhiteSpace(kodKola))
            throw new DomainValidationException("Kód kola nesmí být prázdný.");
        if (string.IsNullOrWhiteSpace(macAdresaZamku))
            throw new DomainValidationException("MAC adresa zámku nesmí být prázdná.");

        KodKola = kodKola.Trim();
        MacAdresaZamku = macAdresaZamku.Trim();
        StanovisteId = stanovisteId;
        Stav = stav;
    }

    public Kolo(
        int id,
        string kodKola,
        string macAdresaZamku,
        StavKola stav,
        int? stanovisteId,
        DateTime createdAt,
        DateTime updatedAt)
        : base(id, createdAt, updatedAt)
    {
        KodKola = kodKola;
        MacAdresaZamku = macAdresaZamku;
        Stav = stav;
        StanovisteId = stanovisteId;
    }

    public void Vypujcit()
    {
        if (Stav != StavKola.Dostupne)
            throw new DomainValidationException($"Kolo {KodKola} nelze vypůjčit, protože má stav {Stav}.");

        Stav = StavKola.Vypujcene;
        StanovisteId = null;
        MarkUpdated();
    }

    public void VratitNaStanoviste(int stanovisteId)
    {
        if (stanovisteId <= 0)
            throw new DomainValidationException("Neplatné cílové stanoviště.");

        StanovisteId = stanovisteId;
        if (Stav == StavKola.Vypujcene)
        {
            Stav = StavKola.Dostupne;
        }
        MarkUpdated();
    }

    public void OznacitJakoPorouchane()
    {
        Stav = StavKola.MimoProvoz;
        MarkUpdated();
    }

    public void AktivovatPoOprave(int stanovisteId)
    {
        if (stanovisteId <= 0)
            throw new DomainValidationException("Po opravě musí být kolo přiřazeno ke stanovišti.");
        Stav = StavKola.Dostupne;
        StanovisteId = stanovisteId;
        MarkUpdated();
    }
}
