using Oracle.ManagedDataAccess.Client;
using System.Globalization;
using RL.API.Features.Identidad.Contracts;
using RL.API.Features.Identidad.Persistence;
using RL.API.Infrastructure.Database;
using RL.API.Tests.Support;
using Xunit;

namespace RL.API.Tests.Features.Identidad;

[Collection("MatricesRiesgosOracle")]
public sealed partial class UsuarioRepositoryAtomicityOracleIntegrationTests
{
    [P0FOracleRequiredFact]
    [Trait("Category", "P0FOracleIntegration")]
    public async Task CurrentAuthorizationReflectsLiveModuleAndUserRevocation()
    {
        string connectionString = OracleTestDatabaseProfile.RequireLocalXeConnection(
            Environment.GetEnvironmentVariable("P0F_ORACLE_CONNECTION_STRING"));
        ValidarDestinoDisposableXe(connectionString);

        OracleConnection.ClearAllPools();
        await using var connection = new OracleConnection(connectionString);
        await connection.OpenAsync();
        Fixture fixture = await EnsureFixtureAsync(connection);
        var repository = new UsuarioRepository(new OracleDbContext(connectionString));
        int moduleId = await CrearModuloSinteticoAsync(connection);
        string email = $"P0F_AUTH_{Guid.NewGuid():N}@example.invalid";
        const string refreshToken = "synthetic-authorization-revocation-token";
        long? userId = null;

        try
        {
            userId = await repository.CrearAsync(new CrearUsuarioDto
            {
                Nombre = "Autorización",
                Apellido = "Revocable",
                Email = email,
                RolId = fixture.RoleId,
                Dni = "P0F-IDENTITY-9123",
                EsUsuarioDominio = 1,
                UsuarioDominio = "p0f.authorization",
                ModulosIds = [moduleId]
            }, "synthetic-hash", "BCRYPT");

            var current = await repository.GetCurrentAsync(userId.Value);
            Assert.NotNull(current);
            Assert.True(current.UserIsActive);
            Assert.Contains(moduleId, current.ActiveModuleIds);
            Assert.Contains(moduleId, await repository.ObtenerModulosIdsPorUsuarioAsync(userId.Value));
            Assert.Contains(moduleId, await repository.ObtenerModulosActivosIdsPorUsuarioAsync(userId.Value));
            bool canVerifyListing = await TableExistsAsync(connection, "RL_ROLES")
                && await TableExistsAsync(connection, "RL_DOMINIO");
            if (canVerifyListing)
            {
                var activeListing = await repository.ListarPaginadoAsync(new ConsultaUsuariosPaginadaDto { Buscar = email });
                var listedActiveUser = Assert.Single(activeListing.Items);
                Assert.Equal(1, activeListing.TotalRegistros);
                Assert.Equal(1, activeListing.TotalPaginas);
                Assert.Equal(email, listedActiveUser.Email);
                Assert.Equal(fixture.RoleId, listedActiveUser.RolId);
                Assert.Equal("P0F-IDENTITY-9123", listedActiveUser.Dni);
                Assert.Equal("p0f.authorization", listedActiveUser.UsuarioDominio);
                Assert.Contains(moduleId, listedActiveUser.ModulosIds);
            }

            await ExecuteAsync(connection,
                "DELETE FROM RL_USUARIO_MODULOS WHERE USM_USR_ID = :userId AND USM_MOD_ID = :moduleId",
                ("userId", userId.Value), ("moduleId", moduleId));
            connection.Commit();
            var unassigned = await repository.GetCurrentAsync(userId.Value);
            Assert.NotNull(unassigned);
            Assert.True(unassigned.UserIsActive);
            Assert.DoesNotContain(moduleId, unassigned.ActiveModuleIds);

            await ExecuteAsync(connection,
                "INSERT INTO RL_USUARIO_MODULOS (USM_USR_ID, USM_MOD_ID) VALUES (:userId, :moduleId)",
                ("userId", userId.Value), ("moduleId", moduleId));
            await ExecuteAsync(connection,
                "UPDATE RL_MODULOS SET MOD_ACTIVO = 0 WHERE MOD_ID = :moduleId",
                ("moduleId", moduleId));
            connection.Commit();

            var globallyDisabled = await repository.GetCurrentAsync(userId.Value);
            Assert.NotNull(globallyDisabled);
            Assert.True(globallyDisabled.UserIsActive);
            Assert.DoesNotContain(moduleId, globallyDisabled.ActiveModuleIds);
            Assert.Contains(moduleId, await repository.ObtenerModulosIdsPorUsuarioAsync(userId.Value));
            Assert.DoesNotContain(moduleId, await repository.ObtenerModulosActivosIdsPorUsuarioAsync(userId.Value));

            await repository.GuardarRefreshTokenAsync(userId.Value, refreshToken, 1, "127.0.0.1");
            Assert.True(await repository.ActualizarEstadoAsync(userId.Value, activo: false));
            var inactive = await repository.GetCurrentAsync(userId.Value);
            Assert.NotNull(inactive);
            Assert.False(inactive.UserIsActive);
            Assert.Null(await repository.ObtenerRefreshTokenAsync(userId.Value, refreshToken));
            if (canVerifyListing)
            {
                var inactiveListing = await repository.ListarPaginadoAsync(new ConsultaUsuariosPaginadaDto { Buscar = email });
                var listedInactiveUser = Assert.Single(inactiveListing.Items);
                Assert.Equal(email, listedInactiveUser.Email);
                Assert.Equal(fixture.RoleId, listedInactiveUser.RolId);
                Assert.Contains(moduleId, listedInactiveUser.ModulosIds);
            }

            Console.WriteLine("P0F_LIVE_MODULE_ASSIGNMENT_REVOCATION=PASS; P0F_GLOBAL_MODULE_DISABLE=PASS; P0F_INACTIVE_USER_ACCESS_REVOCATION=PASS; P0F_REFRESH_TOKEN_REVOCATION_ATOMIC=PASS; P0F_DISABLED_MODULE_OMITTED_FROM_REFRESH_CLAIMS=PASS");
            if (canVerifyListing)
                Console.WriteLine("P0F_USERS_LIST_INCLUDES_ACTIVE_AND_INACTIVE=PASS; P0F_OPTION_A_INSTITUTIONAL_FIELDS=PASS");
        }
        finally
        {
            await DeleteUserByEmailAsync(connection, email);
            await ExecuteAsync(connection, "DELETE FROM RL_MODULOS WHERE MOD_ID = :id", ("id", moduleId));
            connection.Commit();
            if (fixture.CreatedModuleId.HasValue)
                await ExecuteAsync(connection, "DELETE FROM RL_MODULOS WHERE MOD_ID = :id", ("id", fixture.CreatedModuleId.Value));
            await DropFixtureObjectsAsync(connection, fixture);
        }
    }

    [P0FOracleRequiredFact]
    [Trait("Category", "P0FOracleIntegration")]
    public async Task UserAndModuleWritesRollbackWhenNthAssignmentFails()
    {
        string connectionString = OracleTestDatabaseProfile.RequireLocalXeConnection(
            Environment.GetEnvironmentVariable("P0F_ORACLE_CONNECTION_STRING"));
        ValidarDestinoDisposableXe(connectionString);

        OracleConnection.ClearAllPools();
        await using var connection = new OracleConnection(connectionString);
        await connection.OpenAsync();
        Fixture fixture = await EnsureFixtureAsync(connection);
        var repository = new UsuarioRepository(new OracleDbContext(connectionString));
        string failedCreateEmail = $"P0F_CREATE_{Guid.NewGuid():N}@example.invalid";
        string updateEmail = $"P0F_UPDATE_{Guid.NewGuid():N}@example.invalid";
        string refreshEmail = $"P0F_REFRESH_{Guid.NewGuid():N}@example.invalid";
        long? updateUserId = null;

        try
        {
            var createDto = new CrearUsuarioDto
            {
                Nombre = "Atomicidad crear",
                Apellido = "Prueba",
                Email = failedCreateEmail,
                RolId = fixture.RoleId,
                EsUsuarioDominio = 0,
                ModulosIds = [fixture.ModuleId, fixture.ModuleId]
            };

            await Assert.ThrowsAsync<OracleException>(() => repository.CrearAsync(createDto, "synthetic-hash", "BCRYPT"));

            Assert.Equal(0, await ScalarAsync(connection,
                "SELECT COUNT(*) FROM RL_USUARIOS WHERE USR_EMAIL = :email", ("email", failedCreateEmail)));
            Assert.Equal(0, await ScalarAsync(connection,
                "SELECT COUNT(*) FROM RL_USUARIO_MODULOS m JOIN RL_USUARIOS u ON u.USR_ID = m.USM_USR_ID WHERE u.USR_EMAIL = :email",
                ("email", failedCreateEmail)));

            var initialDto = new CrearUsuarioDto
            {
                Nombre = "Nombre original",
                Apellido = "Estado original",
                Email = updateEmail,
                RolId = fixture.RoleId,
                EsUsuarioDominio = 0,
                ModulosIds = [fixture.ModuleId]
            };
            updateUserId = await repository.CrearAsync(initialDto, "synthetic-hash", "BCRYPT");

            var updateDto = new ActualizarUsuarioDto
            {
                Nombre = "Nombre nuevo parcial",
                Apellido = "Estado nuevo parcial",
                Email = updateEmail,
                RolId = fixture.RoleId,
                EsUsuarioDominio = 0,
                ModulosIds = [fixture.ModuleId, fixture.ModuleId]
            };

            await Assert.ThrowsAsync<OracleException>(() => repository.ActualizarAsync(updateUserId.Value, updateDto, null, null));

            Assert.Equal("Nombre original", await ScalarStringAsync(connection,
                "SELECT USR_NOMBRE FROM RL_USUARIOS WHERE USR_ID = :id", ("id", updateUserId.Value)));
            Assert.Equal("Estado original", await ScalarStringAsync(connection,
                "SELECT USR_APELLIDO FROM RL_USUARIOS WHERE USR_ID = :id", ("id", updateUserId.Value)));
            Assert.Equal(1, await ScalarAsync(connection,
                "SELECT COUNT(*) FROM RL_USUARIO_MODULOS WHERE USM_USR_ID = :id AND USM_MOD_ID = :moduleId",
                ("id", updateUserId.Value), ("moduleId", fixture.ModuleId)));
            Assert.Equal(1, await ScalarAsync(connection,
                "SELECT COUNT(*) FROM RL_USUARIO_MODULOS WHERE USM_USR_ID = :id",
                ("id", updateUserId.Value)));

            var refreshUser = await repository.CrearAsync(new CrearUsuarioDto
            {
                Nombre = "Rotacion refresh",
                Apellido = "Prueba",
                Email = refreshEmail,
                RolId = fixture.RoleId,
                EsUsuarioDominio = 0
            }, "synthetic-hash", "BCRYPT");
            const string currentRefreshToken = "synthetic-current-refresh-token";
            await repository.GuardarRefreshTokenAsync(refreshUser, currentRefreshToken, 5.5, "127.0.0.1");
            Assert.Equal(RL.API.Features.Identidad.Domain.RefreshTokenSecurity.Hash(currentRefreshToken), await ScalarStringAsync(connection,
                "SELECT RFT_TOKEN FROM RL_REFRESH_TOKENS WHERE RFT_USR_ID = :id AND RFT_REVOCADO = 0",
                ("id", refreshUser)));

            var rotations = await Task.WhenAll(
                repository.RotarRefreshTokenAsync(refreshUser, currentRefreshToken, "synthetic-next-refresh-token-a", 5.5, "127.0.0.1"),
                repository.RotarRefreshTokenAsync(refreshUser, currentRefreshToken, "synthetic-next-refresh-token-b", 5.5, "127.0.0.1"));

            Assert.Single(rotations, rotated => rotated);
            Assert.Equal(1, await ScalarAsync(connection,
                "SELECT COUNT(*) FROM RL_REFRESH_TOKENS WHERE RFT_USR_ID = :id AND RFT_REVOCADO = 0",
                ("id", refreshUser)));
            Assert.Equal(1, await ScalarAsync(connection,
                "SELECT COUNT(*) FROM RL_REFRESH_TOKENS WHERE RFT_USR_ID = :id AND RFT_TOKEN = :token AND RFT_REVOCADO = 1",
                ("id", refreshUser), ("token", RL.API.Features.Identidad.Domain.RefreshTokenSecurity.Hash(currentRefreshToken))));
            Assert.InRange(await ScalarAsync(connection,
                "SELECT ROUND((MIN(RFT_EXPIRA) - SYSDATE) * 24) FROM RL_REFRESH_TOKENS WHERE RFT_USR_ID = :id AND RFT_REVOCADO = 0",
                ("id", refreshUser)), 131, 133);

            const string logoutToken = "synthetic-logout-refresh-token";
            await repository.GuardarRefreshTokenAsync(refreshUser, logoutToken, 5.5, "127.0.0.1");
            Assert.True(await repository.RevocarRefreshTokenAsync(logoutToken));
            Assert.Null(await repository.BuscarUsuarioIdPorRefreshTokenAsync(logoutToken));
            Assert.False(await repository.RevocarRefreshTokenAsync(logoutToken));

            bool replayAccepted = await repository.RotarRefreshTokenAsync(
                refreshUser, currentRefreshToken, "synthetic-replay-refresh-token", 5.5, "127.0.0.1");
            Assert.False(replayAccepted);

            Console.WriteLine("P0F_CREATE_NTH_MODULE_ROLLBACK=PASS; P0F_UPDATE_NTH_MODULE_ROLLBACK=PASS; P0F_OLD_MODULE_STATE_RESTORED=PASS; REFRESH_TOKEN_ROTATION_ATOMIC=PASS; REFRESH_TOKEN_REPLAY_REJECTED=PASS; REFRESH_TOKEN_DB_CLOCK_EXPIRY=PASS; REFRESH_TOKEN_LOGOUT_REVOKED=PASS; REFRESH_TOKEN_LOGOUT_REPLAY_REJECTED=PASS");
        }
        finally
        {
            await DeleteUserByEmailAsync(connection, failedCreateEmail);
            await DeleteUserByEmailAsync(connection, updateEmail);
            await DeleteUserByEmailAsync(connection, refreshEmail);
            if (fixture.CreatedModuleId.HasValue)
                await ExecuteAsync(connection, "DELETE FROM RL_MODULOS WHERE MOD_ID = :id", ("id", fixture.CreatedModuleId.Value));
            await DropFixtureObjectsAsync(connection, fixture);
        }
    }

    private static void ValidarDestinoDisposableXe(string connectionString)
    {
        var builder = new OracleConnectionStringBuilder(connectionString);
        string source = builder.DataSource;
        bool localHost = source.Contains("localhost", StringComparison.OrdinalIgnoreCase)
            || source.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase);
        bool xeService = source.Contains("/XE", StringComparison.OrdinalIgnoreCase)
            || source.Contains("SERVICE_NAME=XE", StringComparison.OrdinalIgnoreCase);
        Assert.True(localHost && xeService, "P0-F integration tests require a disposable loopback Oracle XE service.");
    }

    private static async Task<Fixture> EnsureFixtureAsync(OracleConnection connection)
    {
        bool createdUsers = !await TableExistsAsync(connection, "RL_USUARIOS");
        bool createdModules = !await TableExistsAsync(connection, "RL_MODULOS");
        bool createdAssignments = !await TableExistsAsync(connection, "RL_USUARIO_MODULOS");
        bool createdSequence = !await SequenceExistsAsync(connection, "SEQ_RL_USUARIOS");
        bool createdRefreshTokens = !await TableExistsAsync(connection, "RL_REFRESH_TOKENS");
        bool createdRefreshSequence = !await SequenceExistsAsync(connection, "SEQ_RL_REFRESH_TOKENS");

        if (createdUsers)
            await ExecuteAsync(connection, "CREATE TABLE RL_USUARIOS (USR_ID NUMBER(10) PRIMARY KEY, USR_NOMBRE VARCHAR2(100) NOT NULL, USR_APELLIDO VARCHAR2(100) NOT NULL, USR_EMAIL VARCHAR2(150) NOT NULL UNIQUE, USR_PASSWORD_HASH VARCHAR2(256) NOT NULL, USR_PASSWORD_SALT VARCHAR2(256) NOT NULL, USR_ROL_ID NUMBER(3) NOT NULL, USR_EMPLEADO_ID VARCHAR2(20), USR_DNI VARCHAR2(25), ES_USUARIO_DOMINIO NUMBER(1), USUARIO_DOMINIO VARCHAR2(500), USR_DOM_ID NUMBER(5), USR_DEBE_CAMBIAR_PASS NUMBER(1), USR_FECHA_CLAVE_TEMP DATE, USR_ACTIVO NUMBER(1) DEFAULT 1 NOT NULL, USR_FECHA_CREACION DATE DEFAULT SYSDATE NOT NULL, USR_FECHA_MODIFICACION DATE)");
        else if (!await ColumnExistsAsync(connection, "RL_USUARIOS", "USR_FECHA_MODIFICACION"))
            await ExecuteAsync(connection, "ALTER TABLE RL_USUARIOS ADD (USR_FECHA_MODIFICACION DATE)");
        if (createdModules)
            await ExecuteAsync(connection, "CREATE TABLE RL_MODULOS (MOD_ID NUMBER(5) PRIMARY KEY, MOD_ACTIVO NUMBER(1) DEFAULT 1 NOT NULL)");
        if (createdAssignments)
            await ExecuteAsync(connection, "CREATE TABLE RL_USUARIO_MODULOS (USM_USR_ID NUMBER(10) NOT NULL, USM_MOD_ID NUMBER(5) NOT NULL, CONSTRAINT PK_P0F_USUARIO_MODULOS PRIMARY KEY (USM_USR_ID, USM_MOD_ID), CONSTRAINT FK_P0F_USM_USUARIO FOREIGN KEY (USM_USR_ID) REFERENCES RL_USUARIOS(USR_ID), CONSTRAINT FK_P0F_USM_MODULO FOREIGN KEY (USM_MOD_ID) REFERENCES RL_MODULOS(MOD_ID))");
        if (createdRefreshTokens)
            await ExecuteAsync(connection, "CREATE TABLE RL_REFRESH_TOKENS (RFT_ID NUMBER(15) NOT NULL PRIMARY KEY, RFT_USR_ID NUMBER(10) NOT NULL REFERENCES RL_USUARIOS(USR_ID), RFT_TOKEN VARCHAR2(500) NOT NULL, RFT_EXPIRA DATE NOT NULL, RFT_REVOCADO NUMBER(1) DEFAULT 0 NOT NULL, RFT_FECHA_CREACION DATE DEFAULT SYSDATE NOT NULL, RFT_IP_ORIGEN VARCHAR2(45))");
        if (createdSequence)
            await ExecuteAsync(connection, "CREATE SEQUENCE SEQ_RL_USUARIOS START WITH 9000000000 INCREMENT BY 1 NOCACHE");
        if (createdRefreshSequence)
            await ExecuteAsync(connection, "CREATE SEQUENCE SEQ_RL_REFRESH_TOKENS START WITH 9000000000 INCREMENT BY 1 NOCACHE");

        long moduleId = await ScalarAsync(connection, "SELECT NVL(MIN(MOD_ID), 0) FROM RL_MODULOS WHERE MOD_ACTIVO = 1");
        long? createdModuleId = null;
        if (moduleId == 0)
        {
            moduleId = 99999;
            if (createdModules)
                await ExecuteAsync(connection, "INSERT INTO RL_MODULOS (MOD_ID) VALUES (:id)", ("id", moduleId));
            else
                await ExecuteAsync(connection,
                    "INSERT INTO RL_MODULOS (MOD_ID, MOD_NOMBRE, MOD_DESCRIPCION, MOD_RUTA, MOD_ICONO, MOD_SECCION, MOD_ACTIVO) VALUES (:id,'P0F fixture','P0F disposable test fixture','/p0f-atomicity-fixture','shield','P0F',1)",
                    ("id", moduleId));
            createdModuleId = moduleId;
        }

        int roleId = 1;
        if (await TableExistsAsync(connection, "RL_ROLES"))
        {
            object? roleValue = await ScalarObjectAsync(connection, "SELECT NVL(MIN(ROL_ID), 0) FROM RL_ROLES");
            if (roleValue is not null && Convert.ToInt32(roleValue, CultureInfo.InvariantCulture) > 0)
                roleId = Convert.ToInt32(roleValue, CultureInfo.InvariantCulture);
        }

        return new Fixture(createdUsers, createdModules, createdAssignments, createdSequence, createdRefreshTokens, createdRefreshSequence, createdModuleId, roleId, checked((int)moduleId));
    }

    private static async Task<int> CrearModuloSinteticoAsync(OracleConnection connection)
    {
        bool fullSchema = await ColumnExistsAsync(connection, "RL_MODULOS", "MOD_NOMBRE");
        for (var attempt = 0; attempt < 25; attempt++)
        {
            int id = Random.Shared.Next(90000, 99999);
            if (await ScalarAsync(connection, "SELECT COUNT(*) FROM RL_MODULOS WHERE MOD_ID = :id", ("id", id)) != 0)
                continue;

            if (fullSchema)
            {
                await ExecuteAsync(connection,
                    "INSERT INTO RL_MODULOS (MOD_ID, MOD_NOMBRE, MOD_RUTA, MOD_ICONO, MOD_SECCION, MOD_ACTIVO) VALUES (:id, 'P0F authorization fixture', :route, 'shield', 'P0F', 1)",
                    ("id", id), ("route", $"/p0f-authorization-{id}"));
            }
            else
            {
                await ExecuteAsync(connection,
                    "INSERT INTO RL_MODULOS (MOD_ID, MOD_ACTIVO) VALUES (:id, 1)",
                    ("id", id));
            }

            connection.Commit();
            return id;
        }

        throw new InvalidOperationException("No se pudo reservar un identificador sintético libre para el módulo Oracle XE.");
    }

    private static async Task DropFixtureObjectsAsync(OracleConnection connection, Fixture fixture)
    {
        if (fixture.CreatedRefreshTokens) await ExecuteAsync(connection, "DROP TABLE RL_REFRESH_TOKENS PURGE");
        if (fixture.CreatedRefreshSequence) await ExecuteAsync(connection, "DROP SEQUENCE SEQ_RL_REFRESH_TOKENS");
        if (fixture.CreatedAssignments) await ExecuteAsync(connection, "DROP TABLE RL_USUARIO_MODULOS PURGE");
        if (fixture.CreatedModules) await ExecuteAsync(connection, "DROP TABLE RL_MODULOS PURGE");
        if (fixture.CreatedUsers) await ExecuteAsync(connection, "DROP TABLE RL_USUARIOS PURGE");
        if (fixture.CreatedSequence) await ExecuteAsync(connection, "DROP SEQUENCE SEQ_RL_USUARIOS");
    }

    private static async Task<bool> TableExistsAsync(OracleConnection connection, string tableName) =>
        await ScalarAsync(connection, "SELECT COUNT(*) FROM USER_TABLES WHERE TABLE_NAME = :name", ("name", tableName)) > 0;

    private static async Task<bool> ColumnExistsAsync(OracleConnection connection, string tableName, string columnName) =>
        await ScalarAsync(connection, "SELECT COUNT(*) FROM USER_TAB_COLUMNS WHERE TABLE_NAME = :tableName AND COLUMN_NAME = :columnName", ("tableName", tableName), ("columnName", columnName)) > 0;

    private static async Task<bool> SequenceExistsAsync(OracleConnection connection, string sequenceName) =>
        await ScalarAsync(connection, "SELECT COUNT(*) FROM USER_SEQUENCES WHERE SEQUENCE_NAME = :name", ("name", sequenceName)) > 0;

    private static async Task<long> ScalarAsync(OracleConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        object? value = await ScalarObjectAsync(connection, sql, parameters);
        return Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    private static async Task<string?> ScalarStringAsync(OracleConnection connection, string sql, params (string Name, object Value)[] parameters) =>
        Convert.ToString(await ScalarObjectAsync(connection, sql, parameters), CultureInfo.InvariantCulture);

    private static async Task<object?> ScalarObjectAsync(OracleConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach ((string name, object value) in parameters)
            command.Parameters.Add(new OracleParameter(name, value));
        return await command.ExecuteScalarAsync();
    }

    private static async Task ExecuteAsync(OracleConnection connection, string sql, params (string Name, object Value)[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach ((string name, object value) in parameters)
            command.Parameters.Add(new OracleParameter(name, value));
        await command.ExecuteNonQueryAsync();
    }

    private static async Task DeleteUserByEmailAsync(OracleConnection connection, string email)
    {
        long userId = await ScalarAsync(connection,
            "SELECT NVL(MAX(USR_ID), 0) FROM RL_USUARIOS WHERE USR_EMAIL = :email", ("email", email));
        if (userId == 0)
            return;

        await ExecuteAsync(connection,
            "DELETE FROM RL_REFRESH_TOKENS WHERE RFT_USR_ID = :id", ("id", userId));
        await ExecuteAsync(connection,
            "DELETE FROM RL_USUARIO_MODULOS WHERE USM_USR_ID = :id", ("id", userId));
        await ExecuteAsync(connection,
            "DELETE FROM RL_USUARIOS WHERE USR_ID = :id", ("id", userId));
    }

    private sealed record Fixture(bool CreatedUsers, bool CreatedModules, bool CreatedAssignments, bool CreatedSequence, bool CreatedRefreshTokens, bool CreatedRefreshSequence, long? CreatedModuleId, int RoleId, int ModuleId);
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class P0FOracleRequiredFactAttribute : FactAttribute
{
    public P0FOracleRequiredFactAttribute()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("RL_P0F_ORACLE_INTEGRATION_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase))
            Skip = "Requires the disposable Oracle XE P0-F integration step.";
    }
}
