namespace BikeShare.Data.Sqlite;

public class IdentityMap
{
    private readonly Dictionary<(Type EntityType, int Id), object> _cache = new();

    public T? Get<T>(int id) where T : class
    {
        return _cache.TryGetValue((typeof(T), id), out var entity) ? (T)entity : null;
    }

    public void Add<T>(int id, T entity) where T : class
    {
        if (id > 0)
        {
            _cache[(typeof(T), id)] = entity;
        }
    }

    public void Clear() => _cache.Clear();
}
