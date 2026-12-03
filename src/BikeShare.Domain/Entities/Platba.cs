using BikeShare.Domain.Common;

namespace BikeShare.Domain.Entities;

public class Platba : BaseEntity
{
    public int VypujckaId { get; private set; }
    public int PlatebniMetodaId { get; private set; }
    public Money Castka { get; private set; }
    public DateTime Cas { get; private set; }
    public VysledekPlatby Vysledek { get; private set; }
    public string ReferenceBrany { get; private set; }

    public Platba(int vypujckaId, int platebniMetodaId, Money castka, VysledekPlatby vysledek, string referenceBrany)
    {
        if (vypujckaId <= 0 || platebniMetodaId <= 0)
            throw new DomainValidationException("Platba musí odkazovat na platnou výpůjčku a platební metodu.");

        VypujckaId = vypujckaId;
        PlatebniMetodaId = platebniMetodaId;
        Castka = castka;
        Cas = DateTime.UtcNow;
        Vysledek = vysledek;
        ReferenceBrany = referenceBrany ?? string.Empty;
    }

    public Platba(
        int id,
        int vypujckaId,
        int platebniMetodaId,
        Money castka,
        DateTime cas,
        VysledekPlatby vysledek,
        string referenceBrany,
        DateTime createdAt,
        DateTime updatedAt)
        : base(id, createdAt, updatedAt)
    {
        VypujckaId = vypujckaId;
        PlatebniMetodaId = platebniMetodaId;
        Castka = castka;
        Cas = cas;
        Vysledek = vysledek;
        ReferenceBrany = referenceBrany;
    }
}
