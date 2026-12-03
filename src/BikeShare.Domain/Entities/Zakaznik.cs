using BikeShare.Domain.Common;

namespace BikeShare.Domain.Entities;

public class Zakaznik : BaseEntity
{
    private List<PlatebniMetoda>? _platebniMetody;
    private readonly Func<int, List<PlatebniMetoda>>? _metodyLoader;

    public string Jmeno { get; private set; }
    public string Email { get; private set; }
    public string Telefon { get; private set; }
    public string PasswordHash { get; private set; }
    public string PasswordSalt { get; private set; }
    public bool JeZablokovan { get; private set; }

    public IReadOnlyList<PlatebniMetoda> PlatebniMetody
    {
        get
        {
            if (_platebniMetody is null)
            {
                _platebniMetody = _metodyLoader is not null
                    ? _metodyLoader(Id)
                    : new List<PlatebniMetoda>();
            }
            return _platebniMetody;
        }
    }

    public Zakaznik(string jmeno, string email, string telefon, string passwordHash, string passwordSalt)
    {
        if (string.IsNullOrWhiteSpace(jmeno))
            throw new DomainValidationException("Jméno zákazníka nesmí být prázdné.");
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new DomainValidationException("E-mail zákazníka není platný.");

        Jmeno = jmeno.Trim();
        Email = email.Trim().ToLowerInvariant();
        Telefon = telefon?.Trim() ?? string.Empty;
        PasswordHash = passwordHash;
        PasswordSalt = passwordSalt;
        JeZablokovan = false;
    }

    public Zakaznik(
        int id,
        string jmeno,
        string email,
        string telefon,
        string passwordHash,
        string passwordSalt,
        bool jeZablokovan,
        DateTime createdAt,
        DateTime updatedAt,
        Func<int, List<PlatebniMetoda>>? metodyLoader = null)
        : base(id, createdAt, updatedAt)
    {
        Jmeno = jmeno;
        Email = email;
        Telefon = telefon;
        PasswordHash = passwordHash;
        PasswordSalt = passwordSalt;
        JeZablokovan = jeZablokovan;
        _metodyLoader = metodyLoader;
    }

    public void Zablokovat()
    {
        JeZablokovan = true;
        MarkUpdated();
    }

    public void Odblokovat()
    {
        JeZablokovan = false;
        MarkUpdated();
    }

    public PlatebniMetoda? ZiskejPlatnouKartu() =>
        PlatebniMetody.FirstOrDefault(m => m.JePlatna);
}
