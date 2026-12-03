using BikeShare.Domain.Interfaces;
using Microsoft.Data.Sqlite;

namespace BikeShare.Data.Sqlite;

public sealed class SqliteUnitOfWork : IUnitOfWork
{
    private readonly SqliteConnection _connection;
    private SqliteTransaction? _transaction;
    private readonly IdentityMap _identityMap = new();

    public IZakaznikRepository Zakaznici { get; }
    public IStanovisteRepository Stanoviste { get; }
    public IKoloRepository Kola { get; }
    public IVypujckaRepository Vypujcky { get; }
    public IPlatbaRepository Platby { get; }
    public IServisniUkolRepository ServisniUkoly { get; }
    public IZamestnanecRepository Zamestnanci { get; }
    public IAuditLogRepository AuditLogy { get; }

    public SqliteUnitOfWork(string connectionString)
    {
        _connection = new SqliteConnection(connectionString);
        _connection.Open();

        using var pragma = _connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        pragma.ExecuteNonQuery();

        Func<SqliteTransaction?> txProvider = () => _transaction;

        Zakaznici = new SqliteZakaznikRepository(_connection, txProvider, _identityMap);
        Kola = new SqliteKoloRepository(_connection, txProvider, _identityMap);
        Stanoviste = new SqliteStanovisteRepository(_connection, txProvider, _identityMap, Kola);
        Vypujcky = new SqliteVypujckaRepository(_connection, txProvider, _identityMap, Zakaznici, Kola);
        Platby = new SqlitePlatbaRepository(_connection, txProvider);
        ServisniUkoly = new SqliteServisniUkolRepository(_connection, txProvider, _identityMap);
        Zamestnanci = new SqliteZamestnanecRepository(_connection, txProvider, _identityMap);
        AuditLogy = new SqliteAuditLogRepository(_connection, txProvider);
    }

    public void BeginTransaction()
    {
        _transaction ??= _connection.BeginTransaction();
    }

    public void Commit()
    {
        if (_transaction is not null)
        {
            _transaction.Commit();
            _transaction.Dispose();
            _transaction = null;
        }
    }

    public void Rollback()
    {
        if (_transaction is not null)
        {
            _transaction.Rollback();
            _transaction.Dispose();
            _transaction = null;
        }
        _identityMap.Clear();
    }

    public void Dispose()
    {
        _transaction?.Dispose();
        _connection.Dispose();
        _identityMap.Clear();
    }
}
