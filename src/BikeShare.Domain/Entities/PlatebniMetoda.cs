using BikeShare.Domain.Common;

namespace BikeShare.Domain.Entities;

public class PlatebniMetoda : BaseEntity
{
    public int ZakaznikId { get; private set; }
    public string Typ { get; private set; }
    public string TokenBrany { get; private set; }
    public string PosledniCislice { get; private set; }
    public bool JePlatna { get; private set; }

    public PlatebniMetoda(int zakaznikId, string typ, string tokenBrany, string posledniCislice, bool jePlatna = true)
    {
        if (zakaznikId <= 0)
            throw new DomainValidationException("Platební metoda musí patřit existujícímu zákazníkovi.");
        if (string.IsNullOrWhiteSpace(tokenBrany))
            throw new DomainValidationException("Token platební brány nesmí být prázdný.");

        ZakaznikId = zakaznikId;
        Typ = string.IsNullOrWhiteSpace(typ) ? "Karta" : typ.Trim();
        TokenBrany = tokenBrany.Trim();
        PosledniCislice = posledniCislice?.Trim() ?? "0000";
        JePlatna = jePlatna;
    }

    public PlatebniMetoda(
        int id,
        int zakaznikId,
        string typ,
        string tokenBrany,
        string posledniCislice,
        bool jePlatna,
        DateTime createdAt,
        DateTime updatedAt)
        : base(id, createdAt, updatedAt)
    {
        ZakaznikId = zakaznikId;
        Typ = typ;
        TokenBrany = tokenBrany;
        PosledniCislice = posledniCislice;
        JePlatna = jePlatna;
    }

    public string Popis => $"{Typ} **** {PosledniCislice}";
}
