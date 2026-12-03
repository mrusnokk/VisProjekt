using BikeShare.Domain.Common;

namespace BikeShare.Domain.Entities;

public class Vypujcka : BaseEntity
{
    private Zakaznik? _zakaznik;
    private Kolo? _kolo;
    private readonly Func<int, Zakaznik?>? _zakaznikLoader;
    private readonly Func<int, Kolo?>? _koloLoader;

    public int ZakaznikId { get; private set; }
    public int KoloId { get; private set; }
    public int StanovisteStartId { get; private set; }
    public int? StanovisteKonecId { get; private set; }
    public DateTime CasStart { get; private set; }
    public DateTime? CasKonec { get; private set; }
    public Money Cena { get; private set; }
    public StavVypujcky Stav { get; private set; }
    public int CenikId { get; private set; }
    public int? SlevovaAkceId { get; private set; }

    public Zakaznik? Zakaznik => _zakaznik ??= _zakaznikLoader?.Invoke(ZakaznikId);

    public Kolo? Kolo => _kolo ??= _koloLoader?.Invoke(KoloId);

    public Vypujcka(int zakaznikId, int koloId, int stanovisteStartId, int cenikId, DateTime? casStart = null)
    {
        if (zakaznikId <= 0 || koloId <= 0 || stanovisteStartId <= 0 || cenikId <= 0)
            throw new DomainValidationException("Výpůjčka musí mít platné odkazy na zákazníka, kolo, stanoviště a ceník.");

        ZakaznikId = zakaznikId;
        KoloId = koloId;
        StanovisteStartId = stanovisteStartId;
        CenikId = cenikId;
        CasStart = casStart ?? DateTime.UtcNow;
        Cena = Money.Zero();
        Stav = StavVypujcky.Probiha;
    }

    public Vypujcka(
        int id,
        int zakaznikId,
        int koloId,
        int stanovisteStartId,
        int? stanovisteKonecId,
        DateTime casStart,
        DateTime? casKonec,
        Money cena,
        StavVypujcky stav,
        int cenikId,
        int? slevovaAkceId,
        DateTime createdAt,
        DateTime updatedAt,
        Func<int, Zakaznik?>? zakaznikLoader = null,
        Func<int, Kolo?>? koloLoader = null)
        : base(id, createdAt, updatedAt)
    {
        ZakaznikId = zakaznikId;
        KoloId = koloId;
        StanovisteStartId = stanovisteStartId;
        StanovisteKonecId = stanovisteKonecId;
        CasStart = casStart;
        CasKonec = casKonec;
        Cena = cena;
        Stav = stav;
        CenikId = cenikId;
        SlevovaAkceId = slevovaAkceId;
        _zakaznikLoader = zakaznikLoader;
        _koloLoader = koloLoader;
    }

    public int VypocitejDelkuVMinutach(DateTime casKonec)
    {
        var minuty = (int)Math.Ceiling((casKonec - CasStart).TotalMinutes);
        return Math.Max(1, minuty);
    }

    public void UkoncitUspesne(int stanovisteKonecId, DateTime casKonec, Money vypoctenaCena, int? slevovaAkceId)
    {
        if (Stav != StavVypujcky.Probiha)
            throw new DomainValidationException("Ukončit lze pouze probíhající výpůjčku.");
        if (casKonec < CasStart)
            throw new DomainValidationException("Čas ukončení nemůže být dříve než čas zahájení.");

        StanovisteKonecId = stanovisteKonecId;
        CasKonec = casKonec;
        Cena = vypoctenaCena;
        SlevovaAkceId = slevovaAkceId;
        Stav = StavVypujcky.Dokonceno;
        MarkUpdated();
    }

    public void UkoncitJakoNeuhrazenou(int stanovisteKonecId, DateTime casKonec, Money vypoctenaCena, int? slevovaAkceId)
    {
        if (Stav != StavVypujcky.Probiha)
            throw new DomainValidationException("Ukončit lze pouze probíhající výpůjčku.");

        StanovisteKonecId = stanovisteKonecId;
        CasKonec = casKonec;
        Cena = vypoctenaCena;
        SlevovaAkceId = slevovaAkceId;
        Stav = StavVypujcky.Neuhrazeno;
        MarkUpdated();
    }

    public void UhraditDluh()
    {
        if (Stav != StavVypujcky.Neuhrazeno)
            throw new DomainValidationException("Uhradit dluh lze pouze u neuhrazené výpůjčky.");

        Stav = StavVypujcky.Dokonceno;
        MarkUpdated();
    }
}
