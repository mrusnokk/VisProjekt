using System.Globalization;
using BikeShare.Domain.Common;
using BikeShare.Domain.Entities;
using BikeShare.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace BikeShare.Data.Sqlite;

internal static class SqliteHelper
{
    public static SqliteCommand CreateCmd(SqliteConnection conn, Func<SqliteTransaction?> tx, string sql)
    {
        var cmd = conn.CreateCommand();
        cmd.Transaction = tx();
        cmd.CommandText = sql;
        return cmd;
    }

    public static DateTime ParseDate(string value) =>
        DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    public static string FormatDate(DateTime value) =>
        value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    public static int GetLastInsertId(SqliteConnection conn, Func<SqliteTransaction?> tx)
    {
        using var cmd = CreateCmd(conn, tx, "SELECT last_insert_rowid();");
        return Convert.ToInt32(cmd.ExecuteScalar());
    }
}

public sealed class SqliteZakaznikRepository : IZakaznikRepository
{
    private readonly SqliteConnection _conn;
    private readonly Func<SqliteTransaction?> _tx;
    private readonly IdentityMap _map;

    public SqliteZakaznikRepository(SqliteConnection conn, Func<SqliteTransaction?> tx, IdentityMap map)
    {
        _conn = conn;
        _tx = tx;
        _map = map;
    }

    public Zakaznik? GetById(int id)
    {
        var cached = _map.Get<Zakaznik>(id);
        if (cached is not null) return cached;

        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, Jmeno, Email, Telefon, PasswordHash, PasswordSalt, JeZablokovan, CreatedAt, UpdatedAt FROM Zakaznici WHERE Id = @Id;");
        cmd.Parameters.AddWithValue("@Id", id);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        var entity = Map(reader);
        _map.Add(entity.Id, entity);
        return entity;
    }

    public Zakaznik? GetByEmail(string email)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, Jmeno, Email, Telefon, PasswordHash, PasswordSalt, JeZablokovan, CreatedAt, UpdatedAt FROM Zakaznici WHERE LOWER(Email) = LOWER(@Email);");
        cmd.Parameters.AddWithValue("@Email", email);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        var id = reader.GetInt32(0);
        var cached = _map.Get<Zakaznik>(id);
        if (cached is not null) return cached;

        var entity = Map(reader);
        _map.Add(entity.Id, entity);
        return entity;
    }

    public IReadOnlyList<Zakaznik> GetAll()
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, Jmeno, Email, Telefon, PasswordHash, PasswordSalt, JeZablokovan, CreatedAt, UpdatedAt FROM Zakaznici ORDER BY Id;");
        using var reader = cmd.ExecuteReader();
        var list = new List<Zakaznik>();
        while (reader.Read())
        {
            var id = reader.GetInt32(0);
            var entity = _map.Get<Zakaznik>(id) ?? Map(reader);
            _map.Add(id, entity);
            list.Add(entity);
        }
        return list;
    }

    public void Update(Zakaznik zakaznik)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "UPDATE Zakaznici SET Jmeno = @Jmeno, Telefon = @Telefon, JeZablokovan = @JeZablokovan, UpdatedAt = @UpdatedAt WHERE Id = @Id;");
        cmd.Parameters.AddWithValue("@Jmeno", zakaznik.Jmeno);
        cmd.Parameters.AddWithValue("@Telefon", zakaznik.Telefon);
        cmd.Parameters.AddWithValue("@JeZablokovan", zakaznik.JeZablokovan ? 1 : 0);
        cmd.Parameters.AddWithValue("@UpdatedAt", SqliteHelper.FormatDate(zakaznik.UpdatedAt));
        cmd.Parameters.AddWithValue("@Id", zakaznik.Id);
        cmd.ExecuteNonQuery();
    }

    private List<PlatebniMetoda> LoadPlatebniMetody(int zakaznikId)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, ZakaznikId, Typ, TokenBrany, PosledniCislice, JePlatna, CreatedAt, UpdatedAt FROM PlatebniMetody WHERE ZakaznikId = @ZakaznikId;");
        cmd.Parameters.AddWithValue("@ZakaznikId", zakaznikId);

        using var reader = cmd.ExecuteReader();
        var list = new List<PlatebniMetoda>();
        while (reader.Read())
        {
            list.Add(new PlatebniMetoda(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetInt32(5) == 1,
                SqliteHelper.ParseDate(reader.GetString(6)),
                SqliteHelper.ParseDate(reader.GetString(7))));
        }
        return list;
    }

    private Zakaznik Map(SqliteDataReader r) =>
        new(
            r.GetInt32(0),
            r.GetString(1),
            r.GetString(2),
            r.GetString(3),
            r.GetString(4),
            r.GetString(5),
            r.GetInt32(6) == 1,
            SqliteHelper.ParseDate(r.GetString(7)),
            SqliteHelper.ParseDate(r.GetString(8)),
            LoadPlatebniMetody);
}

public sealed class SqliteStanovisteRepository : IStanovisteRepository
{
    private readonly SqliteConnection _conn;
    private readonly Func<SqliteTransaction?> _tx;
    private readonly IdentityMap _map;
    private readonly IKoloRepository _koloRepo;

    public SqliteStanovisteRepository(SqliteConnection conn, Func<SqliteTransaction?> tx, IdentityMap map, IKoloRepository koloRepo)
    {
        _conn = conn;
        _tx = tx;
        _map = map;
        _koloRepo = koloRepo;
    }

    public Stanoviste? GetById(int id)
    {
        var cached = _map.Get<Stanoviste>(id);
        if (cached is not null) return cached;

        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, Nazev, Kapacita, Adresa, Lat, Lon, CreatedAt, UpdatedAt FROM Stanoviste WHERE Id = @Id;");
        cmd.Parameters.AddWithValue("@Id", id);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        var entity = Map(reader);
        _map.Add(entity.Id, entity);
        return entity;
    }

    public IReadOnlyList<Stanoviste> GetAll()
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, Nazev, Kapacita, Adresa, Lat, Lon, CreatedAt, UpdatedAt FROM Stanoviste ORDER BY Id;");
        using var reader = cmd.ExecuteReader();
        var list = new List<Stanoviste>();
        while (reader.Read())
        {
            var id = reader.GetInt32(0);
            var entity = _map.Get<Stanoviste>(id) ?? Map(reader);
            _map.Add(id, entity);
            list.Add(entity);
        }
        return list;
    }

    private Stanoviste Map(SqliteDataReader r) =>
        new(
            r.GetInt32(0),
            r.GetString(1),
            r.GetInt32(2),
            r.GetString(3),
            r.GetDouble(4),
            r.GetDouble(5),
            SqliteHelper.ParseDate(r.GetString(6)),
            SqliteHelper.ParseDate(r.GetString(7)),
            id => _koloRepo.GetByStanoviste(id).ToList());
}

public sealed class SqliteKoloRepository : IKoloRepository
{
    private readonly SqliteConnection _conn;
    private readonly Func<SqliteTransaction?> _tx;
    private readonly IdentityMap _map;

    public SqliteKoloRepository(SqliteConnection conn, Func<SqliteTransaction?> tx, IdentityMap map)
    {
        _conn = conn;
        _tx = tx;
        _map = map;
    }

    public Kolo? GetById(int id)
    {
        var cached = _map.Get<Kolo>(id);
        if (cached is not null) return cached;

        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt FROM Kola WHERE Id = @Id;");
        cmd.Parameters.AddWithValue("@Id", id);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        var entity = Map(reader);
        _map.Add(entity.Id, entity);
        return entity;
    }

    public IReadOnlyList<Kolo> GetAll() => QueryList("SELECT Id, KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt FROM Kola ORDER BY Id;");

    public IReadOnlyList<Kolo> GetByStanoviste(int stanovisteId) =>
        QueryList("SELECT Id, KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt FROM Kola WHERE StanovisteId = @StanovisteId ORDER BY Id;",
            cmd => cmd.Parameters.AddWithValue("@StanovisteId", stanovisteId));

    public IReadOnlyList<Kolo> GetByStav(StavKola stav) =>
        QueryList("SELECT Id, KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt FROM Kola WHERE Stav = @Stav ORDER BY Id;",
            cmd => cmd.Parameters.AddWithValue("@Stav", stav.ToString()));

    public Kolo? GetFirstAvailableAtStation(int stanovisteId)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, KodKola, MacAdresaZamku, Stav, StanovisteId, CreatedAt, UpdatedAt FROM Kola WHERE StanovisteId = @StanovisteId AND Stav = @Stav ORDER BY Id LIMIT 1;");
        cmd.Parameters.AddWithValue("@StanovisteId", stanovisteId);
        cmd.Parameters.AddWithValue("@Stav", StavKola.Dostupne.ToString());

        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        var id = reader.GetInt32(0);
        var entity = _map.Get<Kolo>(id) ?? Map(reader);
        _map.Add(id, entity);
        return entity;
    }

    public void Update(Kolo kolo)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "UPDATE Kola SET Stav = @Stav, StanovisteId = @StanovisteId, UpdatedAt = @UpdatedAt WHERE Id = @Id;");
        cmd.Parameters.AddWithValue("@Stav", kolo.Stav.ToString());
        cmd.Parameters.AddWithValue("@StanovisteId", (object?)kolo.StanovisteId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@UpdatedAt", SqliteHelper.FormatDate(kolo.UpdatedAt));
        cmd.Parameters.AddWithValue("@Id", kolo.Id);
        cmd.ExecuteNonQuery();
    }

    private IReadOnlyList<Kolo> QueryList(string sql, Action<SqliteCommand>? bind = null)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx, sql);
        bind?.Invoke(cmd);
        using var reader = cmd.ExecuteReader();
        var list = new List<Kolo>();
        while (reader.Read())
        {
            var id = reader.GetInt32(0);
            var entity = _map.Get<Kolo>(id) ?? Map(reader);
            _map.Add(id, entity);
            list.Add(entity);
        }
        return list;
    }

    private static Kolo Map(SqliteDataReader r) =>
        new(
            r.GetInt32(0),
            r.GetString(1),
            r.GetString(2),
            Enum.Parse<StavKola>(r.GetString(3)),
            r.IsDBNull(4) ? null : r.GetInt32(4),
            SqliteHelper.ParseDate(r.GetString(5)),
            SqliteHelper.ParseDate(r.GetString(6)));
}

public sealed class SqliteVypujckaRepository : IVypujckaRepository
{
    private readonly SqliteConnection _conn;
    private readonly Func<SqliteTransaction?> _tx;
    private readonly IdentityMap _map;
    private readonly IZakaznikRepository _zakaznikRepo;
    private readonly IKoloRepository _koloRepo;

    public SqliteVypujckaRepository(
        SqliteConnection conn,
        Func<SqliteTransaction?> tx,
        IdentityMap map,
        IZakaznikRepository zakaznikRepo,
        IKoloRepository koloRepo)
    {
        _conn = conn;
        _tx = tx;
        _map = map;
        _zakaznikRepo = zakaznikRepo;
        _koloRepo = koloRepo;
    }

    public Vypujcka? GetById(int id)
    {
        var cached = _map.Get<Vypujcka>(id);
        if (cached is not null) return cached;

        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, ZakaznikId, KoloId, StanovisteStartId, StanovisteKonecId, CasStart, CasKonec, CenaAmount, CenaCurrency, Stav, CenikId, SlevovaAkceId, CreatedAt, UpdatedAt FROM Vypujcky WHERE Id = @Id;");
        cmd.Parameters.AddWithValue("@Id", id);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        var entity = Map(reader);
        _map.Add(entity.Id, entity);
        return entity;
    }

    public Vypujcka? GetActiveByZakaznik(int zakaznikId)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, ZakaznikId, KoloId, StanovisteStartId, StanovisteKonecId, CasStart, CasKonec, CenaAmount, CenaCurrency, Stav, CenikId, SlevovaAkceId, CreatedAt, UpdatedAt FROM Vypujcky WHERE ZakaznikId = @ZakaznikId AND Stav = @Stav LIMIT 1;");
        cmd.Parameters.AddWithValue("@ZakaznikId", zakaznikId);
        cmd.Parameters.AddWithValue("@Stav", StavVypujcky.Probiha.ToString());

        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        var id = reader.GetInt32(0);
        var entity = _map.Get<Vypujcka>(id) ?? Map(reader);
        _map.Add(id, entity);
        return entity;
    }

    public IReadOnlyList<Vypujcka> GetByZakaznik(int zakaznikId)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, ZakaznikId, KoloId, StanovisteStartId, StanovisteKonecId, CasStart, CasKonec, CenaAmount, CenaCurrency, Stav, CenikId, SlevovaAkceId, CreatedAt, UpdatedAt FROM Vypujcky WHERE ZakaznikId = @ZakaznikId ORDER BY Id DESC;");
        cmd.Parameters.AddWithValue("@ZakaznikId", zakaznikId);

        using var reader = cmd.ExecuteReader();
        var list = new List<Vypujcka>();
        while (reader.Read())
        {
            var id = reader.GetInt32(0);
            var entity = _map.Get<Vypujcka>(id) ?? Map(reader);
            _map.Add(id, entity);
            list.Add(entity);
        }
        return list;
    }

    public void Add(Vypujcka v)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            @"INSERT INTO Vypujcky (ZakaznikId, KoloId, StanovisteStartId, StanovisteKonecId, CasStart, CasKonec, CenaAmount, CenaCurrency, Stav, CenikId, SlevovaAkceId, CreatedAt, UpdatedAt)
              VALUES (@ZakaznikId, @KoloId, @StanovisteStartId, @StanovisteKonecId, @CasStart, @CasKonec, @CenaAmount, @CenaCurrency, @Stav, @CenikId, @SlevovaAkceId, @CreatedAt, @UpdatedAt);");
        cmd.Parameters.AddWithValue("@ZakaznikId", v.ZakaznikId);
        cmd.Parameters.AddWithValue("@KoloId", v.KoloId);
        cmd.Parameters.AddWithValue("@StanovisteStartId", v.StanovisteStartId);
        cmd.Parameters.AddWithValue("@StanovisteKonecId", (object?)v.StanovisteKonecId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CasStart", SqliteHelper.FormatDate(v.CasStart));
        cmd.Parameters.AddWithValue("@CasKonec", v.CasKonec.HasValue ? SqliteHelper.FormatDate(v.CasKonec.Value) : DBNull.Value);
        cmd.Parameters.AddWithValue("@CenaAmount", (double)v.Cena.Amount);
        cmd.Parameters.AddWithValue("@CenaCurrency", v.Cena.Currency);
        cmd.Parameters.AddWithValue("@Stav", v.Stav.ToString());
        cmd.Parameters.AddWithValue("@CenikId", v.CenikId);
        cmd.Parameters.AddWithValue("@SlevovaAkceId", (object?)v.SlevovaAkceId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedAt", SqliteHelper.FormatDate(v.CreatedAt));
        cmd.Parameters.AddWithValue("@UpdatedAt", SqliteHelper.FormatDate(v.UpdatedAt));
        cmd.ExecuteNonQuery();

        v.SetId(SqliteHelper.GetLastInsertId(_conn, _tx));
        _map.Add(v.Id, v);
    }

    public void Update(Vypujcka v)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            @"UPDATE Vypujcky
              SET StanovisteKonecId = @StanovisteKonecId, CasKonec = @CasKonec, CenaAmount = @CenaAmount,
                  CenaCurrency = @CenaCurrency, Stav = @Stav, SlevovaAkceId = @SlevovaAkceId, UpdatedAt = @UpdatedAt
              WHERE Id = @Id;");
        cmd.Parameters.AddWithValue("@StanovisteKonecId", (object?)v.StanovisteKonecId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@CasKonec", v.CasKonec.HasValue ? SqliteHelper.FormatDate(v.CasKonec.Value) : DBNull.Value);
        cmd.Parameters.AddWithValue("@CenaAmount", (double)v.Cena.Amount);
        cmd.Parameters.AddWithValue("@CenaCurrency", v.Cena.Currency);
        cmd.Parameters.AddWithValue("@Stav", v.Stav.ToString());
        cmd.Parameters.AddWithValue("@SlevovaAkceId", (object?)v.SlevovaAkceId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@UpdatedAt", SqliteHelper.FormatDate(v.UpdatedAt));
        cmd.Parameters.AddWithValue("@Id", v.Id);
        cmd.ExecuteNonQuery();
    }

    private Vypujcka Map(SqliteDataReader r) =>
        new(
            r.GetInt32(0),
            r.GetInt32(1),
            r.GetInt32(2),
            r.GetInt32(3),
            r.IsDBNull(4) ? null : r.GetInt32(4),
            SqliteHelper.ParseDate(r.GetString(5)),
            r.IsDBNull(6) ? null : SqliteHelper.ParseDate(r.GetString(6)),
            new Money(Convert.ToDecimal(r.GetDouble(7)), r.GetString(8)),
            Enum.Parse<StavVypujcky>(r.GetString(9)),
            r.GetInt32(10),
            r.IsDBNull(11) ? null : r.GetInt32(11),
            SqliteHelper.ParseDate(r.GetString(12)),
            SqliteHelper.ParseDate(r.GetString(13)),
            id => _zakaznikRepo.GetById(id),
            id => _koloRepo.GetById(id));
}

public sealed class SqlitePlatbaRepository : IPlatbaRepository
{
    private readonly SqliteConnection _conn;
    private readonly Func<SqliteTransaction?> _tx;

    public SqlitePlatbaRepository(SqliteConnection conn, Func<SqliteTransaction?> tx)
    {
        _conn = conn;
        _tx = tx;
    }

    public void Add(Platba p)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            @"INSERT INTO Platby (VypujckaId, PlatebniMetodaId, CastkaAmount, CastkaCurrency, Cas, Vysledek, ReferenceBrany, CreatedAt, UpdatedAt)
              VALUES (@VypujckaId, @PlatebniMetodaId, @CastkaAmount, @CastkaCurrency, @Cas, @Vysledek, @ReferenceBrany, @CreatedAt, @UpdatedAt);");
        cmd.Parameters.AddWithValue("@VypujckaId", p.VypujckaId);
        cmd.Parameters.AddWithValue("@PlatebniMetodaId", p.PlatebniMetodaId);
        cmd.Parameters.AddWithValue("@CastkaAmount", (double)p.Castka.Amount);
        cmd.Parameters.AddWithValue("@CastkaCurrency", p.Castka.Currency);
        cmd.Parameters.AddWithValue("@Cas", SqliteHelper.FormatDate(p.Cas));
        cmd.Parameters.AddWithValue("@Vysledek", p.Vysledek.ToString());
        cmd.Parameters.AddWithValue("@ReferenceBrany", p.ReferenceBrany);
        cmd.Parameters.AddWithValue("@CreatedAt", SqliteHelper.FormatDate(p.CreatedAt));
        cmd.Parameters.AddWithValue("@UpdatedAt", SqliteHelper.FormatDate(p.UpdatedAt));
        cmd.ExecuteNonQuery();

        p.SetId(SqliteHelper.GetLastInsertId(_conn, _tx));
    }

    public IReadOnlyList<Platba> GetByVypujcka(int vypujckaId)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, VypujckaId, PlatebniMetodaId, CastkaAmount, CastkaCurrency, Cas, Vysledek, ReferenceBrany, CreatedAt, UpdatedAt FROM Platby WHERE VypujckaId = @VypujckaId;");
        cmd.Parameters.AddWithValue("@VypujckaId", vypujckaId);

        using var reader = cmd.ExecuteReader();
        var list = new List<Platba>();
        while (reader.Read())
        {
            list.Add(new Platba(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetInt32(2),
                new Money(Convert.ToDecimal(reader.GetDouble(3)), reader.GetString(4)),
                SqliteHelper.ParseDate(reader.GetString(5)),
                Enum.Parse<VysledekPlatby>(reader.GetString(6)),
                reader.GetString(7),
                SqliteHelper.ParseDate(reader.GetString(8)),
                SqliteHelper.ParseDate(reader.GetString(9))));
        }
        return list;
    }
}

public sealed class SqliteServisniUkolRepository : IServisniUkolRepository
{
    private readonly SqliteConnection _conn;
    private readonly Func<SqliteTransaction?> _tx;
    private readonly IdentityMap _map;

    public SqliteServisniUkolRepository(SqliteConnection conn, Func<SqliteTransaction?> tx, IdentityMap map)
    {
        _conn = conn;
        _tx = tx;
        _map = map;
    }

    public ServisniUkol? GetById(int id)
    {
        var cached = _map.Get<ServisniUkol>(id);
        if (cached is not null) return cached;

        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, KoloId, TechnikId, TypZavady, PopisZavady, Priorita, Stav, Dokoncen, CreatedAt, UpdatedAt FROM ServisniUkoly WHERE Id = @Id;");
        cmd.Parameters.AddWithValue("@Id", id);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        var entity = Map(reader);
        _map.Add(entity.Id, entity);
        return entity;
    }

    public IReadOnlyList<ServisniUkol> GetAll()
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, KoloId, TechnikId, TypZavady, PopisZavady, Priorita, Stav, Dokoncen, CreatedAt, UpdatedAt FROM ServisniUkoly ORDER BY Id DESC;");
        using var reader = cmd.ExecuteReader();
        var list = new List<ServisniUkol>();
        while (reader.Read())
        {
            var id = reader.GetInt32(0);
            var entity = _map.Get<ServisniUkol>(id) ?? Map(reader);
            _map.Add(id, entity);
            list.Add(entity);
        }
        return list;
    }

    public IReadOnlyList<ServisniUkol> GetByKolo(int koloId)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, KoloId, TechnikId, TypZavady, PopisZavady, Priorita, Stav, Dokoncen, CreatedAt, UpdatedAt FROM ServisniUkoly WHERE KoloId = @KoloId ORDER BY Id DESC;");
        cmd.Parameters.AddWithValue("@KoloId", koloId);

        using var reader = cmd.ExecuteReader();
        var list = new List<ServisniUkol>();
        while (reader.Read())
        {
            var id = reader.GetInt32(0);
            var entity = _map.Get<ServisniUkol>(id) ?? Map(reader);
            _map.Add(id, entity);
            list.Add(entity);
        }
        return list;
    }

    public int CountActiveByTechnik(int technikId)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT COUNT(*) FROM ServisniUkoly WHERE TechnikId = @TechnikId AND Stav != @Dokoncen;");
        cmd.Parameters.AddWithValue("@TechnikId", technikId);
        cmd.Parameters.AddWithValue("@Dokoncen", StavUkolu.Dokoncen.ToString());
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public void Add(ServisniUkol u)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            @"INSERT INTO ServisniUkoly (KoloId, TechnikId, TypZavady, PopisZavady, Priorita, Stav, Dokoncen, CreatedAt, UpdatedAt)
              VALUES (@KoloId, @TechnikId, @TypZavady, @PopisZavady, @Priorita, @Stav, @Dokoncen, @CreatedAt, @UpdatedAt);");
        cmd.Parameters.AddWithValue("@KoloId", u.KoloId);
        cmd.Parameters.AddWithValue("@TechnikId", (object?)u.TechnikId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@TypZavady", u.TypZavady);
        cmd.Parameters.AddWithValue("@PopisZavady", u.PopisZavady);
        cmd.Parameters.AddWithValue("@Priorita", u.Priorita.ToString());
        cmd.Parameters.AddWithValue("@Stav", u.Stav.ToString());
        cmd.Parameters.AddWithValue("@Dokoncen", u.Dokoncen.HasValue ? SqliteHelper.FormatDate(u.Dokoncen.Value) : DBNull.Value);
        cmd.Parameters.AddWithValue("@CreatedAt", SqliteHelper.FormatDate(u.CreatedAt));
        cmd.Parameters.AddWithValue("@UpdatedAt", SqliteHelper.FormatDate(u.UpdatedAt));
        cmd.ExecuteNonQuery();

        u.SetId(SqliteHelper.GetLastInsertId(_conn, _tx));
        _map.Add(u.Id, u);
    }

    public void Update(ServisniUkol u)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "UPDATE ServisniUkoly SET TechnikId = @TechnikId, Priorita = @Priorita, Stav = @Stav, Dokoncen = @Dokoncen, UpdatedAt = @UpdatedAt WHERE Id = @Id;");
        cmd.Parameters.AddWithValue("@TechnikId", (object?)u.TechnikId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Priorita", u.Priorita.ToString());
        cmd.Parameters.AddWithValue("@Stav", u.Stav.ToString());
        cmd.Parameters.AddWithValue("@Dokoncen", u.Dokoncen.HasValue ? SqliteHelper.FormatDate(u.Dokoncen.Value) : DBNull.Value);
        cmd.Parameters.AddWithValue("@UpdatedAt", SqliteHelper.FormatDate(u.UpdatedAt));
        cmd.Parameters.AddWithValue("@Id", u.Id);
        cmd.ExecuteNonQuery();
    }

    private static ServisniUkol Map(SqliteDataReader r) =>
        new(
            r.GetInt32(0),
            r.GetInt32(1),
            r.IsDBNull(2) ? null : r.GetInt32(2),
            r.GetString(3),
            r.GetString(4),
            Enum.Parse<PrioritaUkolu>(r.GetString(5)),
            Enum.Parse<StavUkolu>(r.GetString(6)),
            r.IsDBNull(7) ? null : SqliteHelper.ParseDate(r.GetString(7)),
            SqliteHelper.ParseDate(r.GetString(8)),
            SqliteHelper.ParseDate(r.GetString(9)));
}

public sealed class SqliteZamestnanecRepository : IZamestnanecRepository
{
    private readonly SqliteConnection _conn;
    private readonly Func<SqliteTransaction?> _tx;
    private readonly IdentityMap _map;

    public SqliteZamestnanecRepository(SqliteConnection conn, Func<SqliteTransaction?> tx, IdentityMap map)
    {
        _conn = conn;
        _tx = tx;
        _map = map;
    }

    public Zamestnanec? GetById(int id)
    {
        var cached = _map.Get<Zamestnanec>(id);
        if (cached is not null) return cached;

        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, Jmeno, Email, PasswordHash, PasswordSalt, Role, CreatedAt, UpdatedAt FROM Zamestnanci WHERE Id = @Id;");
        cmd.Parameters.AddWithValue("@Id", id);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        var entity = Map(reader);
        _map.Add(entity.Id, entity);
        return entity;
    }

    public Zamestnanec? GetByEmail(string email)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, Jmeno, Email, PasswordHash, PasswordSalt, Role, CreatedAt, UpdatedAt FROM Zamestnanci WHERE LOWER(Email) = LOWER(@Email);");
        cmd.Parameters.AddWithValue("@Email", email);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;

        var id = reader.GetInt32(0);
        var entity = _map.Get<Zamestnanec>(id) ?? Map(reader);
        _map.Add(id, entity);
        return entity;
    }

    public IReadOnlyList<Zamestnanec> GetByRole(RoleUzivatele role)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, Jmeno, Email, PasswordHash, PasswordSalt, Role, CreatedAt, UpdatedAt FROM Zamestnanci WHERE Role = @Role ORDER BY Id;");
        cmd.Parameters.AddWithValue("@Role", role.ToString());

        using var reader = cmd.ExecuteReader();
        var list = new List<Zamestnanec>();
        while (reader.Read())
        {
            var id = reader.GetInt32(0);
            var entity = _map.Get<Zamestnanec>(id) ?? Map(reader);
            _map.Add(id, entity);
            list.Add(entity);
        }
        return list;
    }

    private static Zamestnanec Map(SqliteDataReader r) =>
        new(
            r.GetInt32(0),
            r.GetString(1),
            r.GetString(2),
            r.GetString(3),
            r.GetString(4),
            Enum.Parse<RoleUzivatele>(r.GetString(5)),
            SqliteHelper.ParseDate(r.GetString(6)),
            SqliteHelper.ParseDate(r.GetString(7)));
}

public sealed class SqliteAuditLogRepository : IAuditLogRepository
{
    private readonly SqliteConnection _conn;
    private readonly Func<SqliteTransaction?> _tx;

    public SqliteAuditLogRepository(SqliteConnection conn, Func<SqliteTransaction?> tx)
    {
        _conn = conn;
        _tx = tx;
    }

    public void Add(AuditLog log)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            @"INSERT INTO AuditLogy (Cas, UzivatelEmail, Role, Akce, Entita, EntitaId, Detail)
              VALUES (@Cas, @UzivatelEmail, @Role, @Akce, @Entita, @EntitaId, @Detail);");
        cmd.Parameters.AddWithValue("@Cas", SqliteHelper.FormatDate(log.Cas));
        cmd.Parameters.AddWithValue("@UzivatelEmail", log.UzivatelEmail);
        cmd.Parameters.AddWithValue("@Role", log.Role);
        cmd.Parameters.AddWithValue("@Akce", log.Akce);
        cmd.Parameters.AddWithValue("@Entita", log.Entita);
        cmd.Parameters.AddWithValue("@EntitaId", log.EntitaId);
        cmd.Parameters.AddWithValue("@Detail", log.Detail);
        cmd.ExecuteNonQuery();

        log.Id = SqliteHelper.GetLastInsertId(_conn, _tx);
    }

    public IReadOnlyList<AuditLog> GetLatest(int count = 50)
    {
        using var cmd = SqliteHelper.CreateCmd(_conn, _tx,
            "SELECT Id, Cas, UzivatelEmail, Role, Akce, Entita, EntitaId, Detail FROM AuditLogy ORDER BY Id DESC LIMIT @Count;");
        cmd.Parameters.AddWithValue("@Count", count);

        using var reader = cmd.ExecuteReader();
        var list = new List<AuditLog>();
        while (reader.Read())
        {
            list.Add(new AuditLog
            {
                Id = reader.GetInt32(0),
                Cas = SqliteHelper.ParseDate(reader.GetString(1)),
                UzivatelEmail = reader.GetString(2),
                Role = reader.GetString(3),
                Akce = reader.GetString(4),
                Entita = reader.GetString(5),
                EntitaId = reader.GetInt32(6),
                Detail = reader.GetString(7)
            });
        }
        return list;
    }
}
