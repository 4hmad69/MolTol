using System.Reflection;
using System.Text.RegularExpressions;
using Dapper;
using MolTol.Interfaces;

namespace MolTol.Data;

public class Repository<T> : IRepository<T> where T : class
{
    private readonly SqlConnectionFactory _connectionFactory;
    private readonly string _tableName;
    private readonly string _keyColumn;
    private readonly PropertyInfo _keyProperty;
    private readonly PropertyInfo[] _properties;

    public Repository(
        SqlConnectionFactory connectionFactory,
        string tableName,
        string keyColumn)
    {
        if (!Regex.IsMatch(tableName, @"^[A-Za-z_][A-Za-z0-9_]*$"))
        {
            throw new ArgumentException("Invalid table name.", nameof(tableName));
        }

        if (!Regex.IsMatch(keyColumn, @"^[A-Za-z_][A-Za-z0-9_]*$"))
        {
            throw new ArgumentException("Invalid key column.", nameof(keyColumn));
        }

        _connectionFactory = connectionFactory;
        _tableName = tableName;
        _keyColumn = keyColumn;

        _properties = typeof(T)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property =>
                property.CanRead &&
                property.CanWrite &&
                property.GetIndexParameters().Length == 0)
            .ToArray();

        _keyProperty = _properties.FirstOrDefault(property =>
            property.Name.Equals(keyColumn, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException(
                $"Key property '{keyColumn}' was not found on {typeof(T).Name}.");
    }

    public async Task<IReadOnlyList<T>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT * FROM [dbo].[{_tableName}]";

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql,
            cancellationToken: cancellationToken);

        var results = await connection.QueryAsync<T>(command);
        return results.ToList();
    }

    public async Task<T?> GetByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var sql = $"SELECT * FROM [dbo].[{_tableName}] WHERE [{_keyColumn}] = @Id";

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql,
            new { Id = id },
            cancellationToken: cancellationToken);

        return await connection.QueryFirstOrDefaultAsync<T>(command);
    }

    public async Task<int> AddAsync(
        T entity,
        CancellationToken cancellationToken = default)
    {
        var properties = _properties
            .Where(property => property != _keyProperty)
            .ToArray();

        var columns = string.Join(", ", properties.Select(property => $"[{property.Name}]"));
        var parameters = string.Join(", ", properties.Select(property => $"@{property.Name}"));

        var sql = $"""
            INSERT INTO [dbo].[{_tableName}] ({columns})
            VALUES ({parameters});
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """;

        var values = properties.ToDictionary(
            property => property.Name,
            property => property.GetValue(entity));

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql,
            values,
            cancellationToken: cancellationToken);

        return await connection.QuerySingleAsync<int>(command);
    }

    public async Task<bool> UpdateAsync(
        T entity,
        CancellationToken cancellationToken = default)
    {
        var properties = _properties
            .Where(property => property != _keyProperty)
            .ToArray();

        var assignments = string.Join(
            ", ",
            properties.Select(property => $"[{property.Name}] = @{property.Name}"));

        var sql = $"""
            UPDATE [dbo].[{_tableName}]
            SET {assignments}
            WHERE [{_keyColumn}] = @Id
            """;

        var values = properties.ToDictionary(
            property => property.Name,
            property => property.GetValue(entity));

        values["Id"] = _keyProperty.GetValue(entity);

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql,
            values,
            cancellationToken: cancellationToken);

        return await connection.ExecuteAsync(command) > 0;
    }

    public async Task<bool> DeleteAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var sql = $"DELETE FROM [dbo].[{_tableName}] WHERE [{_keyColumn}] = @Id";

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql,
            new { Id = id },
            cancellationToken: cancellationToken);

        return await connection.ExecuteAsync(command) > 0;
    }
}