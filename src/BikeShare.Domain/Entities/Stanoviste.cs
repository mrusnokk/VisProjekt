using BikeShare.Domain.Common;

namespace BikeShare.Domain.Entities;

public class Stanoviste : BaseEntity
{
    private List<Kolo>? _kola;
    private readonly Func<int, List<Kolo>>? _kolaLoader;

    public string Nazev { get; private set; }
    public int Kapacita { get; private set; }
    public string Adresa { get; private set; }
    public double Lat { get; private set; }
    public double Lon { get; private set; }

    public IReadOnlyList<Kolo> Kola
    {
        get
        {
            if (_kola is null)
            {
                _kola = _kolaLoader is not null ? _kolaLoader(Id) : new List<Kolo>();
            }
            return _kola;
        }
    }

    public Stanoviste(string nazev, int kapacita, string adresa, double lat, double lon)
    {
        if (string.IsNullOrWhiteSpace(nazev))
            throw new DomainValidationException("Název stanoviště nesmí být prázdný.");
        if (kapacita <= 0)
            throw new DomainValidationException("Kapacita stanoviště musí být kladné číslo.");

        Nazev = nazev.Trim();
        Kapacita = kapacita;
        Adresa = adresa?.Trim() ?? string.Empty;
        Lat = lat;
        Lon = lon;
    }

    public Stanoviste(
        int id,
        string nazev,
        int kapacita,
        string adresa,
        double lat,
        double lon,
        DateTime createdAt,
        DateTime updatedAt,
        Func<int, List<Kolo>>? kolaLoader = null)
        : base(id, createdAt, updatedAt)
    {
        Nazev = nazev;
        Kapacita = kapacita;
        Adresa = adresa;
        Lat = lat;
        Lon = lon;
        _kolaLoader = kolaLoader;
    }

    public double VypocitejVzdalenostKm(Stanoviste jine)
    {
        const double R = 6371.0;
        var dLat = ToRad(jine.Lat - Lat);
        var dLon = ToRad(jine.Lon - Lon);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRad(Lat)) * Math.Cos(ToRad(jine.Lat)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return Math.Round(R * c, 2);
    }

    private static double ToRad(double deg) => deg * Math.PI / 180.0;
}
