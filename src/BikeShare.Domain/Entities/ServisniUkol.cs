using BikeShare.Domain.Common;

namespace BikeShare.Domain.Entities;

public class ServisniUkol : BaseEntity
{
    public int KoloId { get; private set; }
    public int? TechnikId { get; private set; }
    public string TypZavady { get; private set; }
    public string PopisZavady { get; private set; }
    public PrioritaUkolu Priorita { get; private set; }
    public StavUkolu Stav { get; private set; }
    public DateTime? Dokoncen { get; private set; }

    public ServisniUkol(int koloId, string typZavady, string popisZavady, PrioritaUkolu priorita = PrioritaUkolu.Stredni, int? technikId = null)
    {
        if (koloId <= 0)
            throw new DomainValidationException("Servisní úkol musí odkazovat na existující kolo.");
        if (string.IsNullOrWhiteSpace(typZavady))
            throw new DomainValidationException("Vyberte prosím typ závady.");

        KoloId = koloId;
        TechnikId = technikId;
        TypZavady = typZavady.Trim();
        PopisZavady = popisZavady?.Trim() ?? string.Empty;
        Priorita = priorita;
        Stav = StavUkolu.Novy;
    }

    public ServisniUkol(
        int id,
        int koloId,
        int? technikId,
        string typZavady,
        string popisZavady,
        PrioritaUkolu priorita,
        StavUkolu stav,
        DateTime? dokoncen,
        DateTime createdAt,
        DateTime updatedAt)
        : base(id, createdAt, updatedAt)
    {
        KoloId = koloId;
        TechnikId = technikId;
        TypZavady = typZavady;
        PopisZavady = popisZavady;
        Priorita = priorita;
        Stav = stav;
        Dokoncen = dokoncen;
    }

    public void PriraditTechnikovi(int technikId, PrioritaUkolu priorita)
    {
        if (technikId <= 0)
            throw new DomainValidationException("Neplatný servisní technik.");
        if (Stav == StavUkolu.Dokoncen)
            throw new DomainValidationException("Dokončený úkol nelze znovu přiřadit.");

        TechnikId = technikId;
        Priorita = priorita;
        Stav = StavUkolu.Probiha;
        MarkUpdated();
    }

    public void Dokoncit()
    {
        Stav = StavUkolu.Dokoncen;
        Dokoncen = DateTime.UtcNow;
        MarkUpdated();
    }
}
