using BikeShare.Domain.Common;

namespace BikeShare.Domain.Entities;

public class Cenik
{
    public int Id { get; set; }
    public string Nazev { get; set; } = string.Empty;
    public Money CenaZaMinutu { get; set; } = new(2.50m, "CZK");
    public DateTime PlatnostOd { get; set; }
    public DateTime PlatnostDo { get; set; }

    public bool JePlatny(DateTime cas) => cas >= PlatnostOd && cas <= PlatnostDo;
}

public class SlevovaAkce
{
    public int Id { get; set; }
    public string Nazev { get; set; } = string.Empty;
    public decimal SlevaProcent { get; set; }
    public DateTime PlatnostOd { get; set; }
    public DateTime PlatnostDo { get; set; }
    public bool JeAktivni { get; set; } = true;
    public List<int> StanovisteIds { get; set; } = new();

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Nazev))
            throw new DomainValidationException("Název slevové akce musí být vyplněn.");
        if (SlevaProcent <= 0 || SlevaProcent > 100)
            throw new DomainValidationException("Sleva musí být v intervalu 1 až 100 %.");
        if (PlatnostDo <= PlatnostOd)
            throw new DomainValidationException("Konec akce musí být později než její začátek.");
        if (StanovisteIds.Count == 0)
            throw new DomainValidationException("Vyberte alespoň jedno stanoviště pro slevovou akci.");
    }

    public bool PlatiPro(int stanovisteId, DateTime cas) =>
        JeAktivni &&
        cas >= PlatnostOd &&
        cas <= PlatnostDo &&
        StanovisteIds.Contains(stanovisteId);
}
