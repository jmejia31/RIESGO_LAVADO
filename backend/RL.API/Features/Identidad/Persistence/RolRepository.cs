using System.Data;
using System.Globalization;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using RL.API.Features.Identidad.Contracts;
using RL.API.Infrastructure.Database;
using RL.API.Shared.Identifiers;

namespace RL.API.Features.Identidad.Persistence;

public sealed class RolRepository : IRolRepository
{
    public const int ReservedAdministratorRoleId = 1;
    private readonly OracleDbContext _db;

    public RolRepository(OracleDbContext db)
    {
        _db = db;
    }

    public async Task<RolesPaginadosDto> ListarPaginadoAsync(ConsultaRolesPaginadaDto consulta, CancellationToken cancellationToken = default)
    {
        int pagina = Math.Max(1, consulta.Pagina);
        int tamano = consulta.TamanoPagina is 10 or 25 or 50 ? consulta.TamanoPagina : 25;
        string? buscar = string.IsNullOrWhiteSpace(consulta.Buscar) ? null : consulta.Buscar.Trim();
        string estado = (consulta.Estado ?? "todos").Trim().ToLowerInvariant();
        string orden = (consulta.Orden ?? "nombre").Trim().ToLowerInvariant();
        string dir = string.Equals(consulta.Direccion, "desc", StringComparison.OrdinalIgnoreCase) ? "DESC" : "ASC";

        string orderBy = orden switch
        {
            "id" => $"r.ROL_ID {dir}",
            "descripcion" => $"UPPER(NVL(r.ROL_DESCRIPCION, '')) {dir}, r.ROL_ID ASC",
            "estado" => $"r.ROL_ACTIVO {dir}, UPPER(r.ROL_NOMBRE) ASC",
            "usuarios" => $"TOTAL_USUARIOS {dir}, UPPER(r.ROL_NOMBRE) ASC",
            "fecha" => $"r.ROL_FECHA_CREACION {dir}, r.ROL_ID ASC",
            _ => $"UPPER(r.ROL_NOMBRE) {dir}, r.ROL_ID ASC"
        };

        var whereClauses = new List<string>();
        if (!string.IsNullOrEmpty(buscar))
        {
            whereClauses.Add("(UPPER(r.ROL_NOMBRE) LIKE '%' || UPPER(:buscar) || '%' OR UPPER(NVL(r.ROL_DESCRIPCION, '')) LIKE '%' || UPPER(:buscar) || '%')");
        }

        if (estado == "activos")
        {
            whereClauses.Add("r.ROL_ACTIVO = 1");
        }
        else if (estado == "inactivos")
        {
            whereClauses.Add("r.ROL_ACTIVO = 0");
        }

        string whereSql = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : string.Empty;

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);

        int totalRegistros;
        await using (var countCmd = conn.CreateCommand())
        {
            countCmd.BindByName = true;
            countCmd.CommandText = $"SELECT COUNT(*) FROM RL_ROLES r {whereSql}";
            if (!string.IsNullOrEmpty(buscar))
            {
                countCmd.Parameters.Add(new OracleParameter("buscar", buscar));
            }

            object? scalar = await countCmd.ExecuteScalarAsync(cancellationToken);
            totalRegistros = Convert.ToInt32(scalar, CultureInfo.InvariantCulture);
        }

        int offset = (pagina - 1) * tamano;
        int endRow = offset + tamano;
        var items = new List<RolResumenDto>();

        await using (var listCmd = conn.CreateCommand())
        {
            listCmd.BindByName = true;
            listCmd.CommandText = $@"
                SELECT * FROM (
                    SELECT base.*, ROWNUM AS RN FROM (
                        SELECT
                            r.ROL_ID,
                            r.ROL_NOMBRE,
                            r.ROL_DESCRIPCION,
                            r.ROL_ACTIVO,
                            r.ROL_FECHA_CREACION,
                            COUNT(u.USR_ID) AS TOTAL_USUARIOS,
                            NVL(SUM(CASE WHEN u.USR_ACTIVO = 1 THEN 1 ELSE 0 END), 0) AS USUARIOS_ACTIVOS,
                            NVL(SUM(CASE WHEN u.USR_ACTIVO = 0 THEN 1 ELSE 0 END), 0) AS USUARIOS_INACTIVOS
                        FROM RL_ROLES r
                        LEFT JOIN RL_USUARIOS u ON u.USR_ROL_ID = r.ROL_ID
                        {whereSql}
                        GROUP BY r.ROL_ID, r.ROL_NOMBRE, r.ROL_DESCRIPCION, r.ROL_ACTIVO, r.ROL_FECHA_CREACION
                        ORDER BY {orderBy}
                    ) base
                    WHERE ROWNUM <= :end_row
                )
                WHERE RN > :offset_row";

            if (!string.IsNullOrEmpty(buscar))
            {
                listCmd.Parameters.Add(new OracleParameter("buscar", buscar));
            }

            listCmd.Parameters.Add(new OracleParameter("end_row", endRow));
            listCmd.Parameters.Add(new OracleParameter("offset_row", offset));

            await using var reader = await listCmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(MapRolResumen(reader));
            }
        }

        return new RolesPaginadosDto
        {
            Items = items,
            Pagina = pagina,
            TamanoPagina = tamano,
            TotalRegistros = totalRegistros,
            TotalPaginas = totalRegistros == 0 ? 0 : (int)Math.Ceiling(totalRegistros / (double)tamano)
        };
    }

    public async Task<RolResumenDto?> ObtenerPorIdAsync(int rolId, CancellationToken cancellationToken = default)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);

        await using var cmd = conn.CreateCommand();
        cmd.BindByName = true;
        cmd.CommandText = @"
            SELECT
                r.ROL_ID,
                r.ROL_NOMBRE,
                r.ROL_DESCRIPCION,
                r.ROL_ACTIVO,
                r.ROL_FECHA_CREACION,
                COUNT(u.USR_ID) AS TOTAL_USUARIOS,
                NVL(SUM(CASE WHEN u.USR_ACTIVO = 1 THEN 1 ELSE 0 END), 0) AS USUARIOS_ACTIVOS,
                NVL(SUM(CASE WHEN u.USR_ACTIVO = 0 THEN 1 ELSE 0 END), 0) AS USUARIOS_INACTIVOS
            FROM RL_ROLES r
            LEFT JOIN RL_USUARIOS u ON u.USR_ROL_ID = r.ROL_ID
            WHERE r.ROL_ID = :rol_id
            GROUP BY r.ROL_ID, r.ROL_NOMBRE, r.ROL_DESCRIPCION, r.ROL_ACTIVO, r.ROL_FECHA_CREACION";
        cmd.Parameters.Add(new OracleParameter("rol_id", rolId));

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? MapRolResumen(reader) : null;
    }

    public async Task<IReadOnlyList<RolUsuarioAsociadoDto>> ListarUsuariosAsociadosAsync(int rolId, CancellationToken cancellationToken = default)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);

        await using var cmd = conn.CreateCommand();
        cmd.BindByName = true;
        cmd.CommandText = @"
            SELECT
                u.USR_ID,
                u.USR_NOMBRE,
                u.USR_APELLIDO,
                u.USR_EMAIL,
                u.USR_ACTIVO,
                u.ES_USUARIO_DOMINIO,
                u.USUARIO_DOMINIO,
                d.DOM_NOMBRE AS USR_DOMINIO
            FROM RL_USUARIOS u
            LEFT JOIN RL_DOMINIO d ON d.DOM_ID = u.USR_DOM_ID
            WHERE u.USR_ROL_ID = :rol_id
            ORDER BY u.USR_ACTIVO DESC, UPPER(u.USR_NOMBRE) ASC, UPPER(u.USR_APELLIDO) ASC";
        cmd.Parameters.Add(new OracleParameter("rol_id", rolId));

        var usuarios = new List<RolUsuarioAsociadoDto>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            long usrId = Convert.ToInt64(reader["USR_ID"], CultureInfo.InvariantCulture);
            usuarios.Add(new RolUsuarioAsociadoDto
            {
                Uid = HashIdHelper.EncodeId(usrId),
                Nombre = reader["USR_NOMBRE"]?.ToString() ?? string.Empty,
                Apellido = reader["USR_APELLIDO"]?.ToString() ?? string.Empty,
                Email = reader["USR_EMAIL"]?.ToString() ?? string.Empty,
                Activo = Convert.ToInt32(reader["USR_ACTIVO"], CultureInfo.InvariantCulture) == 1,
                EsUsuarioDominio = reader["ES_USUARIO_DOMINIO"] == DBNull.Value
                    ? 0
                    : Convert.ToInt32(reader["ES_USUARIO_DOMINIO"], CultureInfo.InvariantCulture),
                UsuarioDominio = reader["USUARIO_DOMINIO"] == DBNull.Value ? null : reader["USUARIO_DOMINIO"].ToString(),
                Dominio = reader["USR_DOMINIO"] == DBNull.Value ? null : reader["USR_DOMINIO"].ToString()
            });
        }

        return usuarios;
    }

    public async Task<bool> ExisteNombreDuplicadoAsync(string nombreNormalizado, int? excluirRolId = null, CancellationToken cancellationToken = default)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);

        await using var cmd = conn.CreateCommand();
        cmd.BindByName = true;
        cmd.CommandText = excluirRolId.HasValue
            ? "SELECT COUNT(*) FROM RL_ROLES WHERE UPPER(TRIM(ROL_NOMBRE)) = UPPER(TRIM(:nombre)) AND ROL_ID <> :excluir_id"
            : "SELECT COUNT(*) FROM RL_ROLES WHERE UPPER(TRIM(ROL_NOMBRE)) = UPPER(TRIM(:nombre))";
        cmd.Parameters.Add(new OracleParameter("nombre", nombreNormalizado));
        if (excluirRolId.HasValue)
        {
            cmd.Parameters.Add(new OracleParameter("excluir_id", excluirRolId.Value));
        }

        object? scalar = await cmd.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(scalar, CultureInfo.InvariantCulture) > 0;
    }

    public async Task<bool> ExisteRolActivoAsync(int rolId, CancellationToken cancellationToken = default)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);

        await using var cmd = conn.CreateCommand();
        cmd.BindByName = true;
        cmd.CommandText = "SELECT COUNT(*) FROM RL_ROLES WHERE ROL_ID = :rol_id AND ROL_ACTIVO = 1";
        cmd.Parameters.Add(new OracleParameter("rol_id", rolId));

        object? scalar = await cmd.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(scalar, CultureInfo.InvariantCulture) > 0;
    }

    public async Task<int> CrearAsync(string nombre, string? descripcion, CancellationToken cancellationToken = default)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);
        await using var tx = conn.BeginTransaction();
        try
        {
            if (await ExisteNombreDuplicadoEnTxAsync(conn, tx, nombre, null, cancellationToken))
            {
                throw new RolConflictException("Ya existe un rol institucional con ese nombre.");
            }

            await using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.BindByName = true;
            cmd.CommandText = @"
                INSERT INTO RL_ROLES (ROL_ID, ROL_NOMBRE, ROL_DESCRIPCION, ROL_ACTIVO, ROL_FECHA_CREACION)
                VALUES (SEQ_RL_ROLES.NEXTVAL, :nombre, :descripcion, 1, SYSDATE)
                RETURNING ROL_ID INTO :new_id";
            cmd.Parameters.Add(new OracleParameter("nombre", nombre));
            cmd.Parameters.Add(new OracleParameter("descripcion", (object?)descripcion ?? DBNull.Value));
            var pNewId = new OracleParameter("new_id", OracleDbType.Int32) { Direction = ParameterDirection.Output };
            cmd.Parameters.Add(pNewId);

            await cmd.ExecuteNonQueryAsync(cancellationToken);
            int newId = pNewId.Value is OracleDecimal od
                ? (int)od.Value
                : Convert.ToInt32(pNewId.Value?.ToString(), CultureInfo.InvariantCulture);

            await tx.CommitAsync(cancellationToken);
            return newId;
        }
        catch (OracleException ex) when (ex.Number == 1)
        {
            await tx.RollbackAsync(cancellationToken);
            throw new RolConflictException("Ya existe un rol institucional con ese nombre.", ex);
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> ActualizarAsync(int rolId, string nombre, string? descripcion, CancellationToken cancellationToken = default)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);
        await using var tx = conn.BeginTransaction();
        try
        {
            string? nombreActual = await BloquearNombreRolEnTxAsync(conn, tx, rolId, cancellationToken);
            if (nombreActual is null)
            {
                await tx.RollbackAsync(cancellationToken);
                return false;
            }

            if (rolId == ReservedAdministratorRoleId
                && !string.Equals(nombreActual.Trim(), nombre.Trim(), StringComparison.Ordinal))
            {
                throw new RolConflictException("No está permitido modificar el nombre del rol institucional ADMINISTRADOR.");
            }

            if (await ExisteNombreDuplicadoEnTxAsync(conn, tx, nombre, rolId, cancellationToken))
            {
                throw new RolConflictException("Ya existe otro rol institucional con ese nombre.");
            }

            await using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.BindByName = true;
            cmd.CommandText = @"
                UPDATE RL_ROLES
                SET ROL_NOMBRE = :nombre,
                    ROL_DESCRIPCION = :descripcion
                WHERE ROL_ID = :rol_id";
            cmd.Parameters.Add(new OracleParameter("nombre", rolId == ReservedAdministratorRoleId ? nombreActual : nombre));
            cmd.Parameters.Add(new OracleParameter("descripcion", (object?)descripcion ?? DBNull.Value));
            cmd.Parameters.Add(new OracleParameter("rol_id", rolId));

            int rows = await cmd.ExecuteNonQueryAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return rows > 0;
        }
        catch (OracleException ex) when (ex.Number == 1)
        {
            await tx.RollbackAsync(cancellationToken);
            throw new RolConflictException("Ya existe otro rol institucional con ese nombre.", ex);
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> ActualizarEstadoAsync(int rolId, bool activo, CancellationToken cancellationToken = default)
    {
        if (rolId == ReservedAdministratorRoleId && !activo)
        {
            throw new RolConflictException("No está permitido desactivar el rol institucional ADMINISTRADOR.");
        }

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);
        await using var tx = conn.BeginTransaction();
        try
        {
            string? nombreActual = await BloquearNombreRolEnTxAsync(conn, tx, rolId, cancellationToken);
            if (nombreActual is null)
            {
                await tx.RollbackAsync(cancellationToken);
                return false;
            }

            if (!activo)
            {
                await using var activeUsersCmd = conn.CreateCommand();
                activeUsersCmd.Transaction = tx;
                activeUsersCmd.BindByName = true;
                activeUsersCmd.CommandText = "SELECT COUNT(*) FROM RL_USUARIOS WHERE USR_ROL_ID = :rol_id AND USR_ACTIVO = 1";
                activeUsersCmd.Parameters.Add(new OracleParameter("rol_id", rolId));
                int usuariosActivos = Convert.ToInt32(await activeUsersCmd.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
                if (usuariosActivos > 0)
                {
                    throw new RolConflictException(
                        $"No se puede desactivar el rol porque tiene {usuariosActivos} usuario(s) activo(s) asociado(s).");
                }
            }

            await using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.BindByName = true;
            cmd.CommandText = "UPDATE RL_ROLES SET ROL_ACTIVO = :activo WHERE ROL_ID = :rol_id";
            cmd.Parameters.Add(new OracleParameter("activo", activo ? 1 : 0));
            cmd.Parameters.Add(new OracleParameter("rol_id", rolId));

            int rows = await cmd.ExecuteNonQueryAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return rows > 0;
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> EliminarAsync(int rolId, CancellationToken cancellationToken = default)
    {
        if (rolId == ReservedAdministratorRoleId)
        {
            throw new RolConflictException("No está permitido eliminar el rol institucional ADMINISTRADOR.");
        }

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync(cancellationToken);
        await using var tx = conn.BeginTransaction();
        try
        {
            string? nombreActual = await BloquearNombreRolEnTxAsync(conn, tx, rolId, cancellationToken);
            if (nombreActual is null)
            {
                await tx.RollbackAsync(cancellationToken);
                return false;
            }

            await using var usersCmd = conn.CreateCommand();
            usersCmd.Transaction = tx;
            usersCmd.BindByName = true;
            usersCmd.CommandText = "SELECT COUNT(*) FROM RL_USUARIOS WHERE USR_ROL_ID = :rol_id";
            usersCmd.Parameters.Add(new OracleParameter("rol_id", rolId));
            int totalUsuarios = Convert.ToInt32(await usersCmd.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
            if (totalUsuarios > 0)
            {
                throw new RolConflictException(
                    $"No se puede eliminar el rol porque tiene {totalUsuarios} usuario(s) asociado(s).");
            }

            await using var delCmd = conn.CreateCommand();
            delCmd.Transaction = tx;
            delCmd.BindByName = true;
            delCmd.CommandText = "DELETE FROM RL_ROLES WHERE ROL_ID = :rol_id";
            delCmd.Parameters.Add(new OracleParameter("rol_id", rolId));
            int rows = await delCmd.ExecuteNonQueryAsync(cancellationToken);

            await tx.CommitAsync(cancellationToken);
            return rows > 0;
        }
        catch (OracleException ex) when (ex.Number == 2292)
        {
            await tx.RollbackAsync(cancellationToken);
            throw new RolConflictException("No se puede eliminar el rol porque existen usuarios u otros registros vinculados.", ex);
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task<string?> BloquearNombreRolEnTxAsync(
        OracleConnection conn,
        OracleTransaction tx,
        int rolId,
        CancellationToken cancellationToken)
    {
        await using var lockCmd = conn.CreateCommand();
        lockCmd.Transaction = tx;
        lockCmd.BindByName = true;
        lockCmd.CommandText = "SELECT ROL_NOMBRE FROM RL_ROLES WHERE ROL_ID = :rol_id FOR UPDATE";
        lockCmd.Parameters.Add(new OracleParameter("rol_id", rolId));
        object? result = await lockCmd.ExecuteScalarAsync(cancellationToken);
        return result is null || result == DBNull.Value ? null : result.ToString();
    }

    private static async Task<bool> ExisteNombreDuplicadoEnTxAsync(
        OracleConnection conn,
        OracleTransaction tx,
        string nombre,
        int? excluirRolId,
        CancellationToken cancellationToken)
    {
        await using var dupCmd = conn.CreateCommand();
        dupCmd.Transaction = tx;
        dupCmd.BindByName = true;
        dupCmd.CommandText = excluirRolId.HasValue
            ? "SELECT COUNT(*) FROM RL_ROLES WHERE UPPER(TRIM(ROL_NOMBRE)) = UPPER(TRIM(:nombre)) AND ROL_ID <> :excluir_id"
            : "SELECT COUNT(*) FROM RL_ROLES WHERE UPPER(TRIM(ROL_NOMBRE)) = UPPER(TRIM(:nombre))";
        dupCmd.Parameters.Add(new OracleParameter("nombre", nombre));
        if (excluirRolId.HasValue)
        {
            dupCmd.Parameters.Add(new OracleParameter("excluir_id", excluirRolId.Value));
        }

        object? scalar = await dupCmd.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(scalar, CultureInfo.InvariantCulture) > 0;
    }

    private static RolResumenDto MapRolResumen(IDataRecord reader)
    {
        int rolId = Convert.ToInt32(reader["ROL_ID"], CultureInfo.InvariantCulture);
        return new RolResumenDto
        {
            RolId = rolId,
            RolNombre = reader["ROL_NOMBRE"]?.ToString() ?? string.Empty,
            RolDescripcion = reader["ROL_DESCRIPCION"] == DBNull.Value ? null : reader["ROL_DESCRIPCION"].ToString(),
            RolActivo = Convert.ToInt32(reader["ROL_ACTIVO"], CultureInfo.InvariantCulture) == 1,
            RolFechaCreacion = Convert.ToDateTime(reader["ROL_FECHA_CREACION"], CultureInfo.InvariantCulture),
            EsReservado = rolId == ReservedAdministratorRoleId,
            TotalUsuarios = Convert.ToInt32(reader["TOTAL_USUARIOS"], CultureInfo.InvariantCulture),
            UsuariosActivos = Convert.ToInt32(reader["USUARIOS_ACTIVOS"], CultureInfo.InvariantCulture),
            UsuariosInactivos = Convert.ToInt32(reader["USUARIOS_INACTIVOS"], CultureInfo.InvariantCulture)
        };
    }
}
