using BikeShare.Domain.Common;

namespace BikeShare.Domain.Entities;

public class Zamestnanec : BaseEntity
{
    public string Jmeno { get; private set; }
    public string Email { get; private set; }
    public string PasswordHash { get; private set; }
    public string PasswordSalt { get; private set; }
    public RoleUzivatele Role { get; private set; }

    public Zamestnanec(string jmeno, string email, string passwordHash, string passwordSalt, RoleUzivatele role)
    {
        if (string.IsNullOrWhiteSpace(jmeno))
            throw new DomainValidationException("Jméno zaměstnance nesmí být prázdné.");
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new DomainValidationException("E-mail zaměstnance není platný.");
        if (role == RoleUzivatele.Zakaznik)
            throw new DomainValidationException("Zaměstnanec nemůže mít roli Zakaznik.");

        Jmeno = jmeno.Trim();
        Email = email.Trim().ToLowerInvariant();
        PasswordHash = passwordHash;
        PasswordSalt = passwordSalt;
        Role = role;
    }

    public Zamestnanec(
        int id,
        string jmeno,
        string email,
        string passwordHash,
        string passwordSalt,
        RoleUzivatele role,
        DateTime createdAt,
        DateTime updatedAt)
        : base(id, createdAt, updatedAt)
    {
        Jmeno = jmeno;
        Email = email;
        PasswordHash = passwordHash;
        PasswordSalt = passwordSalt;
        Role = role;
    }
}
