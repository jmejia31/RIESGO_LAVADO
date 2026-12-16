using Oracle.ManagedDataAccess.Client;
using RL.API.Features.Identidad.Contracts;
using RL.API.Features.Identidad.Domain;
using RL.API.Core.Security;
using RL.API.Infrastructure.Database;

namespace RL.API.Features.Identidad.Persistence;

public class UsuarioRepository : IUsuarioRepository, ICurrentUserAuthorizationStore
{
    private readonly OracleDbContext _db;
    public UsuarioRepository(OracleDbContext db) => _db = db;

    public async Task<Usuario?> ObtenerPorEmailAsync(string email)
    {
        Usuario? u = null;
        await using (var conn = _db.CreateConnection())
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT U.*, R.ROL_NOMBRE, R.ROL_DESCRIPCION, D.DOM_NOMBRE AS USR_DOMINIO
                FROM RL_USUARIOS U
                INNER JOIN RL_ROLES R ON U.USR_ROL_ID = R.ROL_ID
                LEFT JOIN RL_DOMINIO D ON U.USR_DOM_ID = D.DOM_ID
                WHERE UPPER(U.USR_EMAIL) = UPPER(:p_email) AND U.USR_ACTIVO = 1";
            cmd.Parameters.Add(new OracleParameter("p_email", email));

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                u = MapUsuario(reader);
            }
        }

        if (u != null)
        {
            u.ModulosIds = await ObtenerModulosIdsPorUsuarioAsync(u.UsrId);
        }
        return u;
    }

    public async Task<Usuario?> ObtenerPorLoginAsync(string identifier)
    {
        Usuario? u = null;
        await using (var conn = _db.CreateConnection())
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT U.*, R.ROL_NOMBRE, R.ROL_DESCRIPCION, D.DOM_NOMBRE AS USR_DOMINIO
                FROM RL_USUARIOS U
                INNER JOIN RL_ROLES R ON U.USR_ROL_ID = R.ROL_ID
                LEFT JOIN RL_DOMINIO D ON U.USR_DOM_ID = D.DOM_ID
                WHERE (UPPER(U.USR_EMAIL) = UPPER(:p_id) OR UPPER(U.USUARIO_DOMINIO) = UPPER(:p_id))
                  AND U.USR_ACTIVO = 1";
            cmd.Parameters.Add(new OracleParameter("p_id", identifier));

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                u = MapUsuario(reader);
            }
        }

        if (u != null)
        {
            u.ModulosIds = await ObtenerModulosIdsPorUsuarioAsync(u.UsrId);
        }
        return u;
    }

    public async Task<Usuario?> ObtenerPorIdAsync(long id)
    {
        Usuario? u = null;
        await using (var conn = _db.CreateConnection())
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT U.*, R.ROL_NOMBRE, R.ROL_DESCRIPCION, D.DOM_NOMBRE AS USR_DOMINIO
                FROM RL_USUARIOS U
                INNER JOIN RL_ROLES R ON U.USR_ROL_ID = R.ROL_ID
                LEFT JOIN RL_DOMINIO D ON U.USR_DOM_ID = D.DOM_ID
                WHERE U.USR_ID = :p_id";
            cmd.Parameters.Add(new OracleParameter("p_id", id));

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                u = MapUsuario(reader);
            }
        }

        if (u != null)
        {
            u.ModulosIds = await ObtenerModulosIdsPorUsuarioAsync(u.UsrId);
        }
        return u;
    }

    public async Task<long> CrearAsync(CrearUsuarioDto dto, string hash, string salt)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var transaction = conn.BeginTransaction();
        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = @"
            INSERT INTO RL_USUARIOS (
                USR_ID, USR_NOMBRE, USR_APELLIDO, USR_EMAIL,
                USR_PASSWORD_HASH, USR_PASSWORD_SALT, USR_ROL_ID, USR_EMPLEADO_ID,
                USR_DNI, ES_USUARIO_DOMINIO, USUARIO_DOMINIO, USR_DOM_ID,
                USR_DEBE_CAMBIAR_PASS, USR_FECHA_CLAVE_TEMP
            ) VALUES (
                SEQ_RL_USUARIOS.NEXTVAL, :nombre, :apellido, :email,
                :hash, :salt, :rol_id, :emp_id,
                :u_dni, :u_es_dom, :u_dom_user, :u_dom_id,
                :debe_cambiar, :fecha_temp
            )
            RETURNING USR_ID INTO :new_id";

            cmd.Parameters.Add(new OracleParameter("nombre", dto.Nombre));
            cmd.Parameters.Add(new OracleParameter("apellido", dto.Apellido));
            cmd.Parameters.Add(new OracleParameter("email", dto.Email));
            cmd.Parameters.Add(new OracleParameter("hash", hash));
            cmd.Parameters.Add(new OracleParameter("salt", salt));
            cmd.Parameters.Add(new OracleParameter("rol_id", dto.RolId));
            cmd.Parameters.Add(new OracleParameter("emp_id", (object?)dto.EmpleadoId ?? DBNull.Value));
            cmd.Parameters.Add(new OracleParameter("u_dni", (object?)dto.Dni ?? DBNull.Value));
            cmd.Parameters.Add(new OracleParameter("u_es_dom", dto.EsUsuarioDominio));
            cmd.Parameters.Add(new OracleParameter("u_dom_user", (object?)dto.UsuarioDominio ?? DBNull.Value));
            cmd.Parameters.Add(new OracleParameter("u_dom_id", (object?)dto.DominioId ?? DBNull.Value));
            cmd.Parameters.Add(new OracleParameter("debe_cambiar", dto.EsUsuarioDominio == 0 ? 1 : 0));
            cmd.Parameters.Add(new OracleParameter("fecha_temp", dto.EsUsuarioDominio == 0 ? (object)DateTime.Now : DBNull.Value));

            var pNewId = new OracleParameter("new_id", OracleDbType.Int64)
            { Direction = System.Data.ParameterDirection.Output };
            cmd.Parameters.Add(pNewId);

            await cmd.ExecuteNonQueryAsync();
            var rawVal = pNewId.Value;
            long newId = rawVal is Oracle.ManagedDataAccess.Types.OracleDecimal od
                ? (long)od.Value
                : Convert.ToInt64(rawVal.ToString());

            if (dto.ModulosIds != null && dto.ModulosIds.Count > 0)
            {
                foreach (var modId in dto.ModulosIds)
                {
                    await using var mCmd = conn.CreateCommand();
                    mCmd.Transaction = transaction;
                    mCmd.CommandText = "INSERT INTO RL_USUARIO_MODULOS (USM_USR_ID, USM_MOD_ID) VALUES (:usr_id, :mod_id)";
                    mCmd.Parameters.Add(new OracleParameter("usr_id", newId));
                    mCmd.Parameters.Add(new OracleParameter("mod_id", modId));
                    await mCmd.ExecuteNonQueryAsync();
                }
            }

            await transaction.CommitAsync();
            return newId;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> ActualizarAsync(long id, ActualizarUsuarioDto dto, string? hash, string? salt)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var transaction = conn.BeginTransaction();

        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.BindByName = true;

            string sql = @"
            UPDATE RL_USUARIOS SET 
                USR_NOMBRE = :nombre, 
                USR_APELLIDO = :apellido, 
                USR_EMAIL = :email,
                USR_ROL_ID = :rol_id, 
                USR_DNI = :u_dni, 
                ES_USUARIO_DOMINIO = :u_es_dom, 
                USUARIO_DOMINIO = :u_dom_user, 
                USR_DOM_ID = :u_dom_id, 
                USR_FECHA_MODIFICACION = SYSDATE";

            if (!string.IsNullOrEmpty(hash))
            {
                sql += "," + @"
                USR_PASSWORD_HASH = :hash, 
                USR_PASSWORD_SALT = :salt";
                cmd.Parameters.Add(new OracleParameter("hash", hash));
                cmd.Parameters.Add(new OracleParameter("salt", (object?)salt ?? DBNull.Value));
            }

            sql += " WHERE USR_ID = :id";
            cmd.CommandText = sql;

            cmd.Parameters.Add(new OracleParameter("nombre", dto.Nombre));
            cmd.Parameters.Add(new OracleParameter("apellido", dto.Apellido));
            cmd.Parameters.Add(new OracleParameter("email", dto.Email));
            cmd.Parameters.Add(new OracleParameter("rol_id", dto.RolId));
            cmd.Parameters.Add(new OracleParameter("u_dni", (object?)dto.Dni ?? DBNull.Value));
            cmd.Parameters.Add(new OracleParameter("u_es_dom", dto.EsUsuarioDominio));
            cmd.Parameters.Add(new OracleParameter("u_dom_user", (object?)dto.UsuarioDominio ?? DBNull.Value));
            cmd.Parameters.Add(new OracleParameter("u_dom_id", (object?)dto.DominioId ?? DBNull.Value));
            cmd.Parameters.Add(new OracleParameter("id", id));

            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows > 0)
            {
                // Clear existing modules
                await using var delCmd = conn.CreateCommand();
                delCmd.Transaction = transaction;
                delCmd.CommandText = "DELETE FROM RL_USUARIO_MODULOS WHERE USM_USR_ID = :usr_id";
                delCmd.Parameters.Add(new OracleParameter("usr_id", id));
                await delCmd.ExecuteNonQueryAsync();

                // Insert new modules
                if (dto.ModulosIds != null && dto.ModulosIds.Count > 0)
                {
                    foreach (var modId in dto.ModulosIds)
                    {
                        await using var insCmd = conn.CreateCommand();
                        insCmd.Transaction = transaction;
                        insCmd.CommandText = "INSERT INTO RL_USUARIO_MODULOS (USM_USR_ID, USM_MOD_ID) VALUES (:usr_id, :mod_id)";
                        insCmd.Parameters.Add(new OracleParameter("usr_id", id));
                        insCmd.Parameters.Add(new OracleParameter("mod_id", modId));
                        await insCmd.ExecuteNonQueryAsync();
                    }
                }
            }
            await transaction.CommitAsync();
            return rows > 0;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> ActualizarPasswordAsync(long usrId, string hash, string salt)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE RL_USUARIOS
            SET USR_PASSWORD_HASH = :hash, USR_PASSWORD_SALT = :salt,
                USR_DEBE_CAMBIAR_PASS = 0,
                USR_FECHA_CLAVE_TEMP = NULL,
                USR_FECHA_MODIFICACION = SYSDATE
            WHERE USR_ID = :id";

        cmd.Parameters.Add(new OracleParameter("hash", hash));
        cmd.Parameters.Add(new OracleParameter("salt", salt));
        cmd.Parameters.Add(new OracleParameter("id",   usrId));

        var rows = await cmd.ExecuteNonQueryAsync();
        return rows > 0;
    }

    public async Task<bool> ForzarCambioPasswordAsync(long usrId, string hash, string salt)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE RL_USUARIOS
            SET USR_PASSWORD_HASH = :hash, USR_PASSWORD_SALT = :salt,
                USR_DEBE_CAMBIAR_PASS = 1,
                USR_FECHA_CLAVE_TEMP = :fecha_temp,
                USR_FECHA_MODIFICACION = SYSDATE
            WHERE USR_ID = :id";

        cmd.Parameters.Add(new OracleParameter("hash", hash));
        cmd.Parameters.Add(new OracleParameter("salt", salt));
        cmd.Parameters.Add(new OracleParameter("fecha_temp", DateTime.Now));
        cmd.Parameters.Add(new OracleParameter("id",   usrId));

        var rows = await cmd.ExecuteNonQueryAsync();
        return rows > 0;
    }

    public async Task<bool> ActualizarEstadoAsync(long id, bool activo)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var transaction = conn.BeginTransaction();
        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = "UPDATE RL_USUARIOS SET USR_ACTIVO = :activo, USR_FECHA_MODIFICACION = SYSDATE WHERE USR_ID = :id";
            cmd.Parameters.Add(new OracleParameter("activo", activo ? 1 : 0));
            cmd.Parameters.Add(new OracleParameter("id", id));

            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0)
            {
                await transaction.RollbackAsync();
                return false;
            }

            if (!activo)
            {
                await using var revoke = conn.CreateCommand();
                revoke.Transaction = transaction;
                revoke.CommandText = "UPDATE RL_REFRESH_TOKENS SET RFT_REVOCADO = 1 WHERE RFT_USR_ID = :usr_id AND RFT_REVOCADO = 0";
                revoke.Parameters.Add(new OracleParameter("usr_id", id));
                await revoke.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<CurrentUserAuthorizationSnapshot?> GetCurrentAsync(long userId, CancellationToken cancellationToken = default)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);

        await using var cmd = conn.CreateCommand();
        cmd.BindByName = true;
        cmd.CommandText = @"
            SELECT U.USR_ACTIVO, M.MOD_ID
            FROM RL_USUARIOS U
            LEFT JOIN RL_USUARIO_MODULOS UM ON UM.USM_USR_ID = U.USR_ID
            LEFT JOIN RL_MODULOS M
                ON M.MOD_ID = UM.USM_MOD_ID
               AND M.MOD_ACTIVO = 1
            WHERE U.USR_ID = :usr_id";
        cmd.Parameters.Add(new OracleParameter("usr_id", userId));

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        bool userIsActive = Convert.ToInt32(reader["USR_ACTIVO"]) == 1;
        var activeModules = new HashSet<int>();
        do
        {
            if (reader["MOD_ID"] != DBNull.Value)
                activeModules.Add(Convert.ToInt32(reader["MOD_ID"]));
        } while (await reader.ReadAsync(cancellationToken));

        return new CurrentUserAuthorizationSnapshot(userIsActive, activeModules);
    }

    public async Task<long?> BuscarUsuarioIdPorRefreshTokenAsync(string token)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT RFT_USR_ID, RFT_TOKEN FROM RL_REFRESH_TOKENS WHERE RFT_REVOCADO = 0 AND RFT_EXPIRA > SYSDATE";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            if (RefreshTokenSecurity.Matches(token, reader.GetString(1))) return reader.GetInt64(0);
        return null;
    }

    public async Task<string?> ObtenerRefreshTokenAsync(long usrId, string token)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT RFT_TOKEN FROM RL_REFRESH_TOKENS
            WHERE RFT_USR_ID = :usr_id AND RFT_REVOCADO = 0 AND RFT_EXPIRA > SYSDATE";

        cmd.Parameters.Add(new OracleParameter("usr_id", usrId));
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var stored = reader.GetString(0);
            if (RefreshTokenSecurity.Matches(token, stored)) return stored;
        }
        return null;
    }

    public async Task GuardarRefreshTokenAsync(long usrId, string token, double expirationDays, string? ip)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO RL_REFRESH_TOKENS
                (RFT_ID, RFT_USR_ID, RFT_TOKEN, RFT_EXPIRA, RFT_IP_ORIGEN)
            VALUES
                (SEQ_RL_REFRESH_TOKENS.NEXTVAL, :usr_id, :token, SYSDATE + :expiration_days, :ip)";

        cmd.Parameters.Add(new OracleParameter("usr_id", usrId));
        cmd.Parameters.Add(new OracleParameter("token",  RefreshTokenSecurity.Hash(token)));
        cmd.Parameters.Add(new OracleParameter("expiration_days", expirationDays));
        cmd.Parameters.Add(new OracleParameter("ip",     (object?)ip ?? DBNull.Value));

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<bool> RotarRefreshTokenAsync(long usrId, string tokenActual, string tokenNuevo, double expirationDays, string? ip)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();
        await using var transaction = conn.BeginTransaction();

        try
        {
            await using var revoke = conn.CreateCommand();
            revoke.Transaction = transaction;
            revoke.CommandText = @"
                UPDATE RL_REFRESH_TOKENS
                SET RFT_REVOCADO = 1
                WHERE RFT_USR_ID = :usr_id
                  AND RFT_REVOCADO = 0
                  AND RFT_EXPIRA > SYSDATE
                  AND (RFT_TOKEN = :token OR RFT_TOKEN = :hash)";
            revoke.Parameters.Add(new OracleParameter("usr_id", usrId));
            revoke.Parameters.Add(new OracleParameter("token", tokenActual));
            revoke.Parameters.Add(new OracleParameter("hash", RefreshTokenSecurity.Hash(tokenActual)));

            var revokedRows = await revoke.ExecuteNonQueryAsync();
            if (revokedRows != 1)
            {
                await transaction.RollbackAsync();
                return false;
            }

            await using var insert = conn.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = @"
                INSERT INTO RL_REFRESH_TOKENS
                    (RFT_ID, RFT_USR_ID, RFT_TOKEN, RFT_EXPIRA, RFT_IP_ORIGEN)
                VALUES
                    (SEQ_RL_REFRESH_TOKENS.NEXTVAL, :usr_id, :token, SYSDATE + :expiration_days, :ip)";
            insert.Parameters.Add(new OracleParameter("usr_id", usrId));
            insert.Parameters.Add(new OracleParameter("token", RefreshTokenSecurity.Hash(tokenNuevo)));
            insert.Parameters.Add(new OracleParameter("expiration_days", expirationDays));
            insert.Parameters.Add(new OracleParameter("ip", (object?)ip ?? DBNull.Value));
            await insert.ExecuteNonQueryAsync();

            await transaction.CommitAsync();
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> RevocarRefreshTokenAsync(string token)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE RL_REFRESH_TOKENS SET RFT_REVOCADO = 1 WHERE RFT_REVOCADO = 0 AND (RFT_TOKEN = :token OR RFT_TOKEN = :hash)";
        cmd.Parameters.Add(new OracleParameter("token", token));
        cmd.Parameters.Add(new OracleParameter("hash", RefreshTokenSecurity.Hash(token)));
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task RevocarTodosTokensAsync(long usrId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE RL_REFRESH_TOKENS SET RFT_REVOCADO = 1 WHERE RFT_USR_ID = :usr_id";
        cmd.Parameters.Add(new OracleParameter("usr_id", usrId));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<UsuariosPaginadosDto> ListarPaginadoAsync(ConsultaUsuariosPaginadaDto consulta)
    {
        var pageSize = Math.Clamp(consulta.TamanoPagina, 1, 200);
        var filter = string.IsNullOrWhiteSpace(consulta.Buscar)
            ? string.Empty
            : " AND (UPPER(U.USR_NOMBRE) LIKE '%' || UPPER(:buscar) || '%' OR UPPER(U.USR_APELLIDO) LIKE '%' || UPPER(:buscar) || '%' OR UPPER(U.USR_EMAIL) LIKE '%' || UPPER(:buscar) || '%')";
        var from = @"
            FROM RL_USUARIOS U
            INNER JOIN RL_ROLES R ON U.USR_ROL_ID = R.ROL_ID
            LEFT JOIN RL_DOMINIO D ON U.USR_DOM_ID = D.DOM_ID";

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var countCommand = conn.CreateCommand();
        countCommand.BindByName = true;
        countCommand.CommandText = $"SELECT COUNT(*) {from} WHERE 1 = 1 {filter}";
        if (!string.IsNullOrWhiteSpace(consulta.Buscar)) countCommand.Parameters.Add(new OracleParameter("buscar", consulta.Buscar.Trim()));
        var total = Convert.ToInt32(await countCommand.ExecuteScalarAsync());
        var totalPages = total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize);
        var page = totalPages == 0 ? 1 : Math.Clamp(consulta.Pagina, 1, totalPages);
        var first = (page - 1) * pageSize;
        var last = page * pageSize;
        var users = new List<UsuarioInfoDto>();

        if (total > 0)
        {
            await using var pageCommand = conn.CreateCommand();
            pageCommand.BindByName = true;
            pageCommand.CommandText = $@"
                SELECT * FROM (
                    SELECT q.*, ROWNUM AS NUMERO_FILA
                    FROM (
                        SELECT U.USR_ID, U.USR_NOMBRE, U.USR_APELLIDO, U.USR_EMAIL,
                               R.ROL_NOMBRE, R.ROL_ID, U.ES_USUARIO_DOMINIO, U.USUARIO_DOMINIO,
                               U.USR_DOM_ID, D.DOM_NOMBRE, U.USR_DNI
                        {from}
                        WHERE 1 = 1 {filter}
                        ORDER BY {ResolverOrdenUsuarios(consulta)}
                    ) q
                    WHERE ROWNUM <= :filaFinal
                ) WHERE NUMERO_FILA > :filaInicial";
            if (!string.IsNullOrWhiteSpace(consulta.Buscar)) pageCommand.Parameters.Add(new OracleParameter("buscar", consulta.Buscar.Trim()));
            pageCommand.Parameters.Add(new OracleParameter("filaFinal", last));
            pageCommand.Parameters.Add(new OracleParameter("filaInicial", first));
            await using var reader = await pageCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                users.Add(new UsuarioInfoDto
                {
                    Id = Convert.ToInt64(reader["USR_ID"]), Nombre = reader["USR_NOMBRE"].ToString()!, Apellido = reader["USR_APELLIDO"].ToString()!, Email = reader["USR_EMAIL"].ToString()!,
                    Rol = (reader["ROL_NOMBRE"]?.ToString() ?? string.Empty).Trim().ToUpperInvariant(), RolId = Convert.ToInt32(reader["ROL_ID"]), EsUsuarioDominio = Convert.ToInt32(reader["ES_USUARIO_DOMINIO"]), UsuarioDominio = reader["USUARIO_DOMINIO"]?.ToString(),
                    DominioId = reader["USR_DOM_ID"] == DBNull.Value ? null : Convert.ToInt32(reader["USR_DOM_ID"]), Dominio = reader["DOM_NOMBRE"]?.ToString(), Dni = reader["USR_DNI"]?.ToString()
                });
            }
        }

        if (users.Count > 0)
        {
            await using var modulesCommand = conn.CreateCommand();
            modulesCommand.BindByName = true;
            var placeholders = new List<string>();
            for (var index = 0; index < users.Count; index++)
            {
                var parameterName = $"usuario{index}";
                placeholders.Add($":{parameterName}");
                modulesCommand.Parameters.Add(new OracleParameter(parameterName, users[index].Id));
            }
            modulesCommand.CommandText = $"SELECT USM_USR_ID, USM_MOD_ID FROM RL_USUARIO_MODULOS WHERE USM_USR_ID IN ({string.Join(",", placeholders)})";
            await using var modulesReader = await modulesCommand.ExecuteReaderAsync();
            var modules = new Dictionary<long, List<int>>();
            while (await modulesReader.ReadAsync())
            {
                var userId = Convert.ToInt64(modulesReader["USM_USR_ID"]);
                if (!modules.TryGetValue(userId, out var values)) modules[userId] = values = new List<int>();
                values.Add(Convert.ToInt32(modulesReader["USM_MOD_ID"]));
            }
            foreach (var user in users) user.ModulosIds = modules.TryGetValue(user.Id, out var values) ? values : new List<int>();
        }

        return new UsuariosPaginadosDto { Items = users, Pagina = page, TamanoPagina = pageSize, TotalRegistros = total, TotalPaginas = totalPages };
    }

    private static string ResolverOrdenUsuarios(ConsultaUsuariosPaginadaDto consulta)
    {
        var columns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["id"] = "U.USR_ID", ["nombre"] = "U.USR_NOMBRE", ["email"] = "U.USR_EMAIL",
            ["rol"] = "R.ROL_NOMBRE", ["dominio"] = "D.DOM_NOMBRE"
        };
        var column = columns.TryGetValue(consulta.Orden ?? "id", out var resolved) ? resolved : columns["id"];
        var direction = string.Equals(consulta.Direccion, "desc", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";
        return $"{column} {direction}, U.USR_ID ASC";
    }

    private static Usuario MapUsuario(System.Data.Common.DbDataReader r) => new()
    {
        UsrId           = Convert.ToInt64(r["USR_ID"]),
        UsrNombre       = r["USR_NOMBRE"].ToString()!,
        UsrApellido     = r["USR_APELLIDO"].ToString()!,
        UsrEmail        = r["USR_EMAIL"].ToString()!,
        UsrPasswordHash = r["USR_PASSWORD_HASH"].ToString()!,
        UsrPasswordSalt = r["USR_PASSWORD_SALT"].ToString()!,
        UsrRolId        = Convert.ToInt32(r["USR_ROL_ID"]),
        UsrEmpleadoId   = r["USR_EMPLEADO_ID"] as string,
        UsrDni          = r["USR_DNI"] as string,
        UsrActivo       = Convert.ToInt32(r["USR_ACTIVO"]) == 1,
        EsUsuarioDominio = Convert.ToInt32(r["ES_USUARIO_DOMINIO"]),
        UsuarioDominio  = r["USUARIO_DOMINIO"] as string,
        UsrDomId        = r["USR_DOM_ID"] == DBNull.Value ? null : Convert.ToInt32(r["USR_DOM_ID"]),
        UsrDominio      = r["USR_DOMINIO"] == DBNull.Value ? null : r["USR_DOMINIO"].ToString(),
        UsrFechaCreacion = Convert.ToDateTime(r["USR_FECHA_CREACION"]),
        UsrIntentosFallidos = r["USR_INTENTOS_FALLIDOS"] == DBNull.Value ? 0 : Convert.ToInt32(r["USR_INTENTOS_FALLIDOS"]),
        UsrFechaBloqueo = r["USR_FECHA_BLOQUEO"] == DBNull.Value ? null : Convert.ToDateTime(r["USR_FECHA_BLOQUEO"]),
        UsrDebeCambiarPass = r["USR_DEBE_CAMBIAR_PASS"] == DBNull.Value ? 0 : Convert.ToInt32(r["USR_DEBE_CAMBIAR_PASS"]),
        UsrFechaClaveTemp = r["USR_FECHA_CLAVE_TEMP"] == DBNull.Value ? null : Convert.ToDateTime(r["USR_FECHA_CLAVE_TEMP"]),
        Rol = new Rol
        {
            RolId          = Convert.ToInt32(r["USR_ROL_ID"]),
            RolNombre      = (r["ROL_NOMBRE"]?.ToString() ?? string.Empty).Trim().ToUpper(),
            RolDescripcion = r["ROL_DESCRIPCION"] as string
        }
    };

    public async Task<List<int>> ObtenerModulosIdsPorUsuarioAsync(long usrId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT USM_MOD_ID FROM RL_USUARIO_MODULOS WHERE USM_USR_ID = :usr_id";
        cmd.Parameters.Add(new OracleParameter("usr_id", usrId));

        var list = new List<int>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(Convert.ToInt32(reader["USM_MOD_ID"]));
        }
        return list;
    }

    public async Task<List<int>> ObtenerModulosActivosIdsPorUsuarioAsync(long usrId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.BindByName = true;
        cmd.CommandText = @"
            SELECT UM.USM_MOD_ID
            FROM RL_USUARIO_MODULOS UM
            INNER JOIN RL_MODULOS M ON M.MOD_ID = UM.USM_MOD_ID
            WHERE UM.USM_USR_ID = :usr_id
              AND M.MOD_ACTIVO = 1";
        cmd.Parameters.Add(new OracleParameter("usr_id", usrId));

        var list = new List<int>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            list.Add(Convert.ToInt32(reader["USM_MOD_ID"]));
        return list;
    }

    public async Task RegistrarIntentoFallidoAsync(long usrId, int nuevosIntentos, DateTime? fechaBloqueo)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE RL_USUARIOS 
            SET USR_INTENTOS_FALLIDOS = :intentos,
                USR_FECHA_BLOQUEO = :fecha_bloqueo,
                USR_FECHA_MODIFICACION = SYSDATE 
            WHERE USR_ID = :id";
        cmd.Parameters.Add(new OracleParameter("intentos", nuevosIntentos));
        cmd.Parameters.Add(new OracleParameter("fecha_bloqueo", (object?)fechaBloqueo ?? DBNull.Value));
        cmd.Parameters.Add(new OracleParameter("id", usrId));

        await cmd.ExecuteNonQueryAsync();
    }

    public async Task RestablecerIntentosAsync(long usrId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE RL_USUARIOS 
            SET USR_INTENTOS_FALLIDOS = 0,
                USR_FECHA_BLOQUEO = NULL,
                USR_FECHA_MODIFICACION = SYSDATE 
            WHERE USR_ID = :id";
        cmd.Parameters.Add(new OracleParameter("id", usrId));

        await cmd.ExecuteNonQueryAsync();
    }
}
