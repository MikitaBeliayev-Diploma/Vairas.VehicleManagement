namespace Vairas.VehicleManagement.Tests.Infrastructure;

/// <summary>
/// The PostgreSQL database of a test run: a Docker container by default, or a database in a disposable cluster
/// given in <c>VAIRAS_TEST_ADMIN_CONNECTION</c>. The schema belongs to a migration role; the service connects
/// with a restricted runtime role, as in production.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private readonly string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    private PostgreSqlContainer? container;
    private string adminConnection = "";
    private string database = "";
    private string ownerRole = "";
    private string runtimeRole = "";

    public string OwnerConnection { get; private set; } = "";
    public string RuntimeConnection { get; private set; } = "";
    public string ServerVersion { get; private set; } = "";

    public async Task StartAsync()
    {
        adminConnection = Environment.GetEnvironmentVariable("VAIRAS_TEST_ADMIN_CONNECTION") ?? "";
        if (adminConnection.Length == 0)
        {
            container = new PostgreSqlBuilder("postgres:17").WithPassword(password).Build();
            await container.StartAsync();
            adminConnection = container.GetConnectionString();
        }

        var suffix = Guid.NewGuid().ToString("N");
        database = "vm_test_" + suffix;
        ownerRole = "vm_owner_" + suffix;
        runtimeRole = "vm_runtime_" + suffix;
        await ExecuteAsync(
            adminConnection,
            $"CREATE ROLE {ownerRole} LOGIN PASSWORD '{password}' NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS; CREATE ROLE {runtimeRole} LOGIN PASSWORD '{password}' NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS"
        );
        await ExecuteAsync(adminConnection, $"CREATE DATABASE {database} OWNER {ownerRole}");
        OwnerConnection = new NpgsqlConnectionStringBuilder(adminConnection)
        {
            Database = database,
            Username = ownerRole,
            Password = password,
            Pooling = false,
        }.ConnectionString;
        RuntimeConnection = new NpgsqlConnectionStringBuilder(OwnerConnection)
        {
            Username = runtimeRole,
        }.ConnectionString;
        await using (var db = OwnerDb())
        {
            await db.Database.MigrateAsync();
            await db.Database.OpenConnectionAsync();
            await ((NpgsqlConnection)db.Database.GetDbConnection()).ReloadTypesAsync();
        }

        await ApplyGrantsAsync();
        ServerVersion = await ScalarAsync(OwnerConnection, "SELECT version()");
    }

    /// <summary>A context of the schema owner. Row-level security does not hide rows from it.</summary>
    public VehicleDbContext OwnerDb()
    {
        return new(new DbContextOptionsBuilder<VehicleDbContext>().UseNpgsql(OwnerConnection).Options);
    }

    /// <summary>Applies <c>database/runtime-grants.sql</c> with the role names of this run.</summary>
    public async Task ApplyGrantsAsync()
    {
        var grants = await File.ReadAllTextAsync(RepositoryFiles.RuntimeGrants);
        await ExecuteAsync(
            OwnerConnection,
            grants
                .Replace("v_vehicle_management_runtime", runtimeRole)
                .Replace("v_vehicle_management_migration", ownerRole)
        );
    }

    /// <summary>Empties every table, so the next test does not see the rows of the previous one.</summary>
    public Task ClearAsync()
    {
        return ExecuteAsync(
            OwnerConnection,
            "TRUNCATE outbox_message,vehicle_state_change_operation,command_request,vehicle_operation,maintenance,vehicle_teacher_assignment,vehicle_supported_category,vehicle"
        );
    }

    public static async Task ExecuteAsync(string connection, string sql)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        await command.ExecuteNonQueryAsync();
    }

    public static async Task<string> ScalarAsync(string connection, string sql)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        return (await command.ExecuteScalarAsync())?.ToString() ?? "";
    }

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        if (database.Length > 0)
        {
            await ExecuteAsync(adminConnection, $"DROP DATABASE IF EXISTS {database} WITH (FORCE)");
        }

        if (ownerRole.Length > 0)
        {
            await ExecuteAsync(adminConnection, $"DROP ROLE IF EXISTS {runtimeRole}; DROP ROLE IF EXISTS {ownerRole}");
        }

        if (container is not null)
        {
            await container.DisposeAsync();
        }
    }
}
