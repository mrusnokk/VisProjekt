using BikeShare.Domain.Common;
using BikeShare.Domain.Security;
using Microsoft.Data.Sqlite;

namespace BikeShare.Data.Sqlite;

public static class DatabaseInitializer
{
    public static void InitializeAndSeed(string connectionString)
    {

        using var mutex = new Mutex(false, "Local\\BikeShare_DbInit_Mutex");
        mutex.WaitOne();
        try
        {
            using var conn = new SqliteConnection(connectionString);
            conn.Open();

            using (var pragma = conn.CreateCommand())
            {
                pragma.CommandText = "PRAGMA foreign_keys = ON; PRAGMA journal_mode = WAL; PRAGMA busy_timeout = 5000;";
                pragma.ExecuteNonQuery();
            }

            CreateSchema(conn);

            using var checkCmd = conn.CreateCommand();
            checkCmd.CommandText = "SELECT COUNT(*) FROM Stanoviste;";
            var count = Convert.ToInt32(checkCmd.ExecuteScalar());
            if (count == 0)
            {
                SeedData(conn);
            }
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private static void CreateSchema(SqliteConnection conn)
    {
        const string sql = @"
CREATE TABLE IF NOT EXISTS Zakaznici (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Jmeno TEXT NOT NULL,
    Email TEXT NOT NULL UNIQUE,
    Telefon TEXT NOT NULL,
    PasswordHash TEXT NOT NULL,
    PasswordSalt TEXT NOT NULL,
    JeZablokovan INTEGER NOT NULL DEFAULT 0,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS PlatebniMetody (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ZakaznikId INTEGER NOT NULL,
    Typ TEXT NOT NULL,
    TokenBrany TEXT NOT NULL,
    PosledniCislice TEXT NOT NULL,
    JePlatna INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL,
    FOREIGN KEY (ZakaznikId) REFERENCES Zakaznici(Id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS Stanoviste (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Nazev TEXT NOT NULL,
    Kapacita INTEGER NOT NULL,
    Adresa TEXT NOT NULL,
    Lat REAL NOT NULL,
    Lon REAL NOT NULL,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS Kola (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    KodKola TEXT NOT NULL UNIQUE,
    MacAdresaZamku TEXT NOT NULL,
    Stav TEXT NOT NULL,
    StanovisteId INTEGER NULL,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL,
    FOREIGN KEY (StanovisteId) REFERENCES Stanoviste(Id) ON DELETE SET NULL
);

CREATE TABLE IF NOT EXISTS Vypujcky (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ZakaznikId INTEGER NOT NULL,
    KoloId INTEGER NOT NULL,
    StanovisteStartId INTEGER NOT NULL,
    StanovisteKonecId INTEGER NULL,
    CasStart TEXT NOT NULL,
    CasKonec TEXT NULL,
    CenaAmount REAL NOT NULL DEFAULT 0,
    CenaCurrency TEXT NOT NULL DEFAULT 'CZK',
    Stav TEXT NOT NULL,
    CenikId INTEGER NOT NULL,
    SlevovaAkceId INTEGER NULL,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL,
    FOREIGN KEY (ZakaznikId) REFERENCES Zakaznici(Id),
    FOREIGN KEY (KoloId) REFERENCES Kola(Id),
    FOREIGN KEY (StanovisteStartId) REFERENCES Stanoviste(Id),
    FOREIGN KEY (StanovisteKonecId) REFERENCES Stanoviste(Id)
);

CREATE TABLE IF NOT EXISTS Platby (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    VypujckaId INTEGER NOT NULL,
    PlatebniMetodaId INTEGER NOT NULL,
    CastkaAmount REAL NOT NULL,
    CastkaCurrency TEXT NOT NULL,
    Cas TEXT NOT NULL,
    Vysledek TEXT NOT NULL,
    ReferenceBrany TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL,
    FOREIGN KEY (VypujckaId) REFERENCES Vypujcky(Id),
    FOREIGN KEY (PlatebniMetodaId) REFERENCES PlatebniMetody(Id)
);

CREATE TABLE IF NOT EXISTS Zamestnanci (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Jmeno TEXT NOT NULL,
    Email TEXT NOT NULL UNIQUE,
    PasswordHash TEXT NOT NULL,
    PasswordSalt TEXT NOT NULL,
    Role TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ServisniUkoly (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    KoloId INTEGER NOT NULL,
    TechnikId INTEGER NULL,
    TypZavady TEXT NOT NULL,
    PopisZavady TEXT NOT NULL,
    Priorita TEXT NOT NULL,
    Stav TEXT NOT NULL,
    Dokoncen TEXT NULL,
    CreatedAt TEXT NOT NULL,
    UpdatedAt TEXT NOT NULL,
    FOREIGN KEY (KoloId) REFERENCES Kola(Id),
    FOREIGN KEY (TechnikId) REFERENCES Zamestnanci(Id)
);

CREATE TABLE IF NOT EXISTS AuditLogy (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Cas TEXT NOT NULL,
    UzivatelEmail TEXT NOT NULL,
    Role TEXT NOT NULL,
    Akce TEXT NOT NULL,
    Entita TEXT NOT NULL,
    EntitaId INTEGER NOT NULL,
    Detail TEXT NOT NULL
);";

        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static void SeedData(SqliteConnection conn)
    {
        using var tx = conn.BeginTransaction();
        var now = SqliteHelper.FormatDate(DateTime.UtcNow);

        Exec(conn, tx, "INSERT INTO Stanoviste (Nazev, Kapacita, Adresa, Lat, Lon, CreatedAt, UpdatedAt) VALUES ('Hlavní třída (Poruba)', 10, 'Hlavní třída 583, Ostrava', 49.8351, 18.1656, @t, @t);", now);
        Exec(conn, tx, "INSERT INTO Stanoviste (Nazev, Kapacita, Adresa, Lat, Lon, CreatedAt, UpdatedAt) VALUES ('VŠB-TUO Kampus', 12, '17. listopadu 2172, Ostrava', 49.8312, 18.1598, @t, @t);", now);
        Exec(conn, tx, "INSERT INTO Stanoviste (Nazev, Kapacita, Adresa, Lat, Lon, CreatedAt, UpdatedAt) VALUES ('Alšovo náměstí (Prázdná)', 8, 'Alšovo náměstí 1, Ostrava', 49.8330, 18.1630, @t, @t);", now);
        Exec(conn, tx, "INSERT INTO Stanoviste (Nazev, Kapacita, Adresa, Lat, Lon, CreatedAt, UpdatedAt) VALUES ('Havířov – Náměstí Republiky', 10, 'Náměstí Republiky 1, Havířov', 49.7798, 18.4369, @t, @t);", now);

        Exec(conn, tx, "INSERT INTO Kola (KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt) VALUES ('B-001', 'AA:BB:CC:00:00:01', 'Dostupne', 1, @t, @t);", now);
        Exec(conn, tx, "INSERT INTO Kola (KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt) VALUES ('B-002', 'AA:BB:CC:00:00:02', 'Dostupne', 1, @t, @t);", now);
        Exec(conn, tx, "INSERT INTO Kola (KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt) VALUES ('B-003', 'AA:BB:CC:00:00:03', 'Dostupne', 1, @t, @t);", now);
        Exec(conn, tx, "INSERT INTO Kola (KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt) VALUES ('B-004', 'AA:BB:CC:00:00:04', 'Dostupne', 2, @t, @t);", now);
        Exec(conn, tx, "INSERT INTO Kola (KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt) VALUES ('B-005', 'AA:BB:CC:00:00:05', 'Dostupne', 2, @t, @t);", now);
        Exec(conn, tx, "INSERT INTO Kola (KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt) VALUES ('B-006', 'AA:BB:CC:00:00:06', 'Dostupne', 4, @t, @t);", now);
        Exec(conn, tx, "INSERT INTO Kola (KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt) VALUES ('B-042', 'AA:BB:CC:00:00:42', 'MimoProvoz', 1, @t, @t);", now);
        Exec(conn, tx, "INSERT INTO Kola (KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt) VALUES ('B-031', 'AA:BB:CC:00:00:31', 'MimoProvoz', 4, @t, @t);", now);

        InsertZakaznik(conn, tx, "Petr Svoboda", "zakaznik@bikeshare.cz", "+420 777 111 222", "heslo123", now);
        InsertZakaznik(conn, tx, "Eva Novotná", "eva@bikeshare.cz", "+420 777 333 444", "heslo123", now);

        Exec(conn, tx, "INSERT INTO PlatebniMetody (ZakaznikId, Typ, TokenBrany, PosledniCislice, JePlatna, CreatedAt, UpdatedAt) VALUES (1, 'Visa', 'tok_visa_petr_1234', '1234', 1, @t, @t);", now);
        Exec(conn, tx, "INSERT INTO PlatebniMetody (ZakaznikId, Typ, TokenBrany, PosledniCislice, JePlatna, CreatedAt, UpdatedAt) VALUES (2, 'Mastercard', 'tok_mc_eva_5678', '5678', 1, @t, @t);", now);

        InsertZamestnanec(conn, tx, "Karel Dispečer", "dispecer@bikeshare.cz", "heslo123", RoleUzivatele.Dispecer, now);
        InsertZamestnanec(conn, tx, "Martina Manažerka", "manager@bikeshare.cz", "heslo123", RoleUzivatele.Management, now);
        InsertZamestnanec(conn, tx, "Jan Novák (Volný)", "technik1@bikeshare.cz", "heslo123", RoleUzivatele.Technik, now);
        InsertZamestnanec(conn, tx, "Tomáš Dvořák (Přetížený)", "technik2@bikeshare.cz", "heslo123", RoleUzivatele.Technik, now);

        for (int i = 1; i <= 5; i++)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO ServisniUkoly (KoloId, TechnikId, TypZavady, PopisZavady, Priorita, Stav, CreatedAt, UpdatedAt)
                                VALUES (8, 4, 'Pravidelná údržba', @Popis, 'Stredni', 'Probiha', @t, @t);";
            cmd.Parameters.AddWithValue("@Popis", $"Existující rozpracovaný úkol č. {i}");
            cmd.Parameters.AddWithValue("@t", now);
            cmd.ExecuteNonQuery();
        }

        tx.Commit();
    }

    private static void InsertZakaznik(SqliteConnection conn, SqliteTransaction tx, string jmeno, string email, string telefon, string heslo, string now)
    {
        var salt = PasswordHasher.GenerateSalt();
        var hash = PasswordHasher.ComputeHash(heslo, salt);

        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"INSERT INTO Zakaznici (Jmeno, Email, Telefon, PasswordHash, PasswordSalt, JeZablokovan, CreatedAt, UpdatedAt)
                            VALUES (@Jmeno, @Email, @Telefon, @Hash, @Salt, 0, @t, @t);";
        cmd.Parameters.AddWithValue("@Jmeno", jmeno);
        cmd.Parameters.AddWithValue("@Email", email);
        cmd.Parameters.AddWithValue("@Telefon", telefon);
        cmd.Parameters.AddWithValue("@Hash", hash);
        cmd.Parameters.AddWithValue("@Salt", salt);
        cmd.Parameters.AddWithValue("@t", now);
        cmd.ExecuteNonQuery();
    }

    private static void InsertZamestnanec(SqliteConnection conn, SqliteTransaction tx, string jmeno, string email, string heslo, RoleUzivatele role, string now)
    {
        var salt = PasswordHasher.GenerateSalt();
        var hash = PasswordHasher.ComputeHash(heslo, salt);

        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"INSERT INTO Zamestnanci (Jmeno, Email, PasswordHash, PasswordSalt, Role, CreatedAt, UpdatedAt)
                            VALUES (@Jmeno, @Email, @Hash, @Salt, @Role, @t, @t);";
        cmd.Parameters.AddWithValue("@Jmeno", jmeno);
        cmd.Parameters.AddWithValue("@Email", email);
        cmd.Parameters.AddWithValue("@Hash", hash);
        cmd.Parameters.AddWithValue("@Salt", salt);
        cmd.Parameters.AddWithValue("@Role", role.ToString());
        cmd.Parameters.AddWithValue("@t", now);
        cmd.ExecuteNonQuery();
    }

    private static void Exec(SqliteConnection conn, SqliteTransaction tx, string sql, string now)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@t", now);
        cmd.ExecuteNonQuery();
    }
}
