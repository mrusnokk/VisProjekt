using System.Globalization;
using System.Xml.Linq;
using BikeShare.Domain.Common;
using BikeShare.Domain.Entities;
using BikeShare.Domain.Interfaces;

namespace BikeShare.Data.Xml;

public sealed class XmlCatalogRepository : IXmlCatalogRepository
{
    private readonly string _xmlPath;
    private readonly object _lock = new();

    public XmlCatalogRepository(string xmlPath)
    {
        _xmlPath = xmlPath;
        EnsureInitialized();
    }

    private void EnsureInitialized()
    {
        using var mutex = new Mutex(false, "Local\\BikeShare_XmlCatalog_Mutex");
        mutex.WaitOne();
        try
        {
            lock (_lock)
            {
                var dir = Path.GetDirectoryName(_xmlPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                if (File.Exists(_xmlPath))
                    return;

                var now = DateTime.UtcNow;
                var doc = new XDocument(
                    new XDeclaration("1.0", "utf-8", "yes"),
                    new XElement("Katalog",
                        new XElement("Ceniky",
                            new XElement("Cenik",
                                new XAttribute("Id", 1),
                                new XElement("Nazev", "Základní ceník 2026"),
                                new XElement("CenaZaMinutu", "2.50"),
                                new XElement("Mena", "CZK"),
                                new XElement("PlatnostOd", now.AddYears(-1).ToString("O", CultureInfo.InvariantCulture)),
                                new XElement("PlatnostDo", now.AddYears(2).ToString("O", CultureInfo.InvariantCulture)))),
                        new XElement("SlevoveAkce",
                            new XElement("Akce",
                                new XAttribute("Id", 1),
                                new XElement("Nazev", "Studentská sleva VŠB-TUO"),
                                new XElement("SlevaProcent", "20"),
                                new XElement("PlatnostOd", now.AddDays(-10).ToString("O", CultureInfo.InvariantCulture)),
                                new XElement("PlatnostDo", now.AddDays(60).ToString("O", CultureInfo.InvariantCulture)),
                                new XElement("JeAktivni", "true"),
                                new XElement("StanovisteIds",
                                    new XElement("StanovisteId", 2))))));

                SaveAtomically(doc);
            }
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    public IReadOnlyList<Cenik> GetCeniky()
    {
        lock (_lock)
        {
            var doc = XDocument.Load(_xmlPath);
            return doc.Root!.Element("Ceniky")!.Elements("Cenik")
                .Select(e => new Cenik
                {
                    Id = (int)e.Attribute("Id")!,
                    Nazev = (string)e.Element("Nazev")!,
                    CenaZaMinutu = new Money(
                        decimal.Parse((string)e.Element("CenaZaMinutu")!, CultureInfo.InvariantCulture),
                        (string?)e.Element("Mena") ?? "CZK"),
                    PlatnostOd = DateTime.Parse((string)e.Element("PlatnostOd")!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                    PlatnostDo = DateTime.Parse((string)e.Element("PlatnostDo")!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
                }).ToList();
        }
    }

    public Cenik GetActiveCenik(DateTime cas)
    {
        var ceniky = GetCeniky();
        return ceniky.FirstOrDefault(c => c.JePlatny(cas))
            ?? ceniky.FirstOrDefault()
            ?? throw new EntityNotFoundException("V XML katalogu není definován žádný ceník.");
    }

    public IReadOnlyList<SlevovaAkce> GetSlevoveAkce()
    {
        lock (_lock)
        {
            var doc = XDocument.Load(_xmlPath);
            return doc.Root!.Element("SlevoveAkce")!.Elements("Akce")
                .Select(e => new SlevovaAkce
                {
                    Id = (int)e.Attribute("Id")!,
                    Nazev = (string)e.Element("Nazev")!,
                    SlevaProcent = decimal.Parse((string)e.Element("SlevaProcent")!, CultureInfo.InvariantCulture),
                    PlatnostOd = DateTime.Parse((string)e.Element("PlatnostOd")!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                    PlatnostDo = DateTime.Parse((string)e.Element("PlatnostDo")!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                    JeAktivni = bool.Parse((string)e.Element("JeAktivni")!),
                    StanovisteIds = e.Element("StanovisteIds")!.Elements("StanovisteId").Select(x => (int)x).ToList()
                }).OrderByDescending(a => a.Id).ToList();
        }
    }

    public SlevovaAkce? FindActiveDiscount(int stanovisteId, DateTime cas)
    {
        return GetSlevoveAkce()
            .Where(a => a.PlatiPro(stanovisteId, cas))
            .OrderByDescending(a => a.SlevaProcent)
            .FirstOrDefault();
    }

    public void AddSlevovaAkce(SlevovaAkce akce)
    {
        akce.Validate();
        using var mutex = new Mutex(false, "Local\\BikeShare_XmlCatalog_Mutex");
        mutex.WaitOne();
        try
        {
            lock (_lock)
            {
                var doc = XDocument.Load(_xmlPath);
                var akceRoot = doc.Root!.Element("SlevoveAkce")!;
                var nextId = akceRoot.Elements("Akce").Select(e => (int)e.Attribute("Id")!).DefaultIfEmpty(0).Max() + 1;
                akce.Id = nextId;

                var node = new XElement("Akce",
                    new XAttribute("Id", akce.Id),
                    new XElement("Nazev", akce.Nazev),
                    new XElement("SlevaProcent", akce.SlevaProcent.ToString(CultureInfo.InvariantCulture)),
                    new XElement("PlatnostOd", akce.PlatnostOd.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)),
                    new XElement("PlatnostDo", akce.PlatnostDo.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)),
                    new XElement("JeAktivni", akce.JeAktivni.ToString().ToLowerInvariant()),
                    new XElement("StanovisteIds",
                        akce.StanovisteIds.Select(id => new XElement("StanovisteId", id))));

                akceRoot.Add(node);
                SaveAtomically(doc);
            }
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private void SaveAtomically(XDocument doc)
    {
        var tempPath = _xmlPath + ".tmp";
        doc.Save(tempPath);
        File.Move(tempPath, _xmlPath, overwrite: true);
    }
}
