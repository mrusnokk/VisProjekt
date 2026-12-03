namespace BikeShare.Domain.Entities;

public class AuditLog
{
    public int Id { get; set; }
    public DateTime Cas { get; set; } = DateTime.UtcNow;
    public string UzivatelEmail { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Akce { get; set; } = string.Empty;
    public string Entita { get; set; } = string.Empty;
    public int EntitaId { get; set; }
    public string Detail { get; set; } = string.Empty;
}
