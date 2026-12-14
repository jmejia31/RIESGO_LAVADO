using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Oracle.ManagedDataAccess.Client;
using RL.API.Features.Auditoria.Contracts;
using RL.API.Infrastructure.Database;
using RL.API.Infrastructure.Http;

namespace RL.API.Features.Auditoria.Persistence;

public class AuditoriaRepository : IAuditoriaRepository
{
    private static readonly IReadOnlyDictionary<string, string> ColumnasOrdenables =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["fecha"] = "AUD_FECHA",
            ["usuario"] = "NVL((SELECT USR_NOMBRE || ' ' || USR_APELLIDO FROM RL_USUARIOS WHERE USR_ID = AUD_USR_ID), AUD_USR_EMAIL)",
            ["modulo"] = "AUD_MODULO",
            ["accion"] = "AUD_ACCION",
            ["entidad"] = "AUD_TABLA",
            ["tabla"] = "AUD_TABLA",
            ["registro"] = "AUD_REGISTRO_ID",
            ["ip"] = "AUD_IP",
            ["id"] = "AUD_ID"
        };

    private readonly OracleDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuditoriaRepository(OracleDbContext db, IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task RegistrarAsync(string tabla, string registroId, string accion, string? datosAnt, string? datosNvo, long? usrId, string? email, string? ip, string? modulo)
    {
        // Proceso central de auditoría: todo endpoint crítico debe llegar aquí con tabla,
        // registro, acción, usuario, IP y módulo funcional para conservar trazabilidad.
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        await RegistrarAsync(conn, null, tabla, registroId, accion, datosAnt, datosNvo, usrId, email, ip, modulo);
    }

    public async Task RegistrarAsync(
        OracleConnection connection,
        OracleTransaction? transaction,
        string tabla,
        string registroId,
        string accion,
        string? datosAnt,
        string? datosNvo,
        long? usrId,
        string? email,
        string? ip,
        string? modulo)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (connection.State != System.Data.ConnectionState.Open)
        {
            throw new InvalidOperationException("La conexión compartida de auditoría debe estar abierta.");
        }

        // La solicitud actual siempre es la autoridad para la IP auditada.
        // El parámetro sólo sirve para operaciones fuera de un contexto HTTP.
        ip = ObtenerIpCliente() ?? NormalizarIpProporcionada(ip);

        if (string.IsNullOrEmpty(email) && usrId.HasValue)
        {
            try
            {
                await using var emailCmd = connection.CreateCommand();
                emailCmd.BindByName = true;
                emailCmd.Transaction = transaction;
                emailCmd.CommandText = "SELECT USR_EMAIL FROM RL_USUARIOS WHERE USR_ID = :usrId";
                emailCmd.Parameters.Add(new OracleParameter("usrId", usrId.Value));
                var res = await emailCmd.ExecuteScalarAsync();
                if (res != null && res != DBNull.Value)
                {
                    email = res.ToString();
                }
            }
            catch
            {
                // La auditoría no debe bloquear la operación principal por una consulta auxiliar de correo.
            }
        }

        await using var cmd = connection.CreateCommand();
        cmd.BindByName = true;
        cmd.Transaction = transaction;
        cmd.CommandText = @"
            INSERT INTO RL_AUDITORIA (
                AUD_ID, AUD_TABLA, AUD_REGISTRO_ID, AUD_ACCION, 
                AUD_DATOS_ANT, AUD_DATOS_NVO, AUD_USR_ID, AUD_USR_EMAIL, 
                AUD_IP, AUD_FECHA, AUD_MODULO
            ) VALUES (
                SEQ_RL_AUDITORIA.NEXTVAL, :tabla, :regId, :accion, 
                :datosAnt, :datosNvo, :usrId, :email, 
                :ip, SYSDATE, :modulo
            )";

        cmd.Parameters.Add(new OracleParameter("tabla", tabla));
        cmd.Parameters.Add(new OracleParameter("regId", registroId));
        cmd.Parameters.Add(new OracleParameter("accion", accion));
        cmd.Parameters.Add(new OracleParameter("datosAnt", OracleDbType.Clob) { Value = (object?)datosAnt ?? DBNull.Value });
        cmd.Parameters.Add(new OracleParameter("datosNvo", OracleDbType.Clob) { Value = (object?)datosNvo ?? DBNull.Value });
        cmd.Parameters.Add(new OracleParameter("usrId", (object?)usrId ?? DBNull.Value));
        cmd.Parameters.Add(new OracleParameter("email", (object?)email ?? DBNull.Value));
        cmd.Parameters.Add(new OracleParameter("ip", (object?)ip ?? DBNull.Value));
        cmd.Parameters.Add(new OracleParameter("modulo", (object?)modulo ?? DBNull.Value));

        await cmd.ExecuteNonQueryAsync();
    }

    private string? ObtenerIpCliente()
    {
        return _httpContextAccessor.HttpContext?.GetClientIp();
    }

    private static string? NormalizarIpProporcionada(string? ip)
    {
        if (!IPAddress.TryParse(ip?.Trim(), out var parsed)) return string.IsNullOrWhiteSpace(ip) ? null : ip.Trim();
        if (parsed.IsIPv4MappedToIPv6) parsed = parsed.MapToIPv4();
        return IPAddress.IsLoopback(parsed) ? "127.0.0.1" : parsed.ToString();
    }

    public async Task<(List<AuditoriaDto> Datos, int Total)> ObtenerBitacoraPaginadaAsync(
        int pagina, int limite, string? buscar, string? accion, string? modulo, string? tabla, DateTime? fechaInicio, DateTime? fechaFin)
        => await ObtenerBitacoraPaginadaAsync(pagina, limite, buscar, accion, modulo, tabla, fechaInicio, fechaFin, "fecha", "desc");

    public async Task<(List<AuditoriaDto> Datos, int Total)> ObtenerBitacoraPaginadaAsync(
        int pagina, int limite, string? buscar, string? accion, string? modulo, string? tabla,
        DateTime? fechaInicio, DateTime? fechaFin, string? orden, string? direccion)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        var whereClauses = new List<string>();
        var parameters = new List<OracleParameter>();

        if (!string.IsNullOrWhiteSpace(accion))
        {
            whereClauses.Add("AUD_ACCION = :accionFilter");
            parameters.Add(new OracleParameter("accionFilter", accion));
        }

        if (!string.IsNullOrWhiteSpace(modulo))
        {
            whereClauses.Add("AUD_MODULO = :moduloFilter");
            parameters.Add(new OracleParameter("moduloFilter", modulo));
        }

        if (!string.IsNullOrWhiteSpace(tabla))
        {
            // Filtro exacto de tabla para accesos rápidos como "documentos eliminados".
            whereClauses.Add("AUD_TABLA = :tablaFilter");
            parameters.Add(new OracleParameter("tablaFilter", tabla.Trim()));
        }

        if (fechaInicio.HasValue)
        {
            whereClauses.Add("AUD_FECHA >= :fechaInicioFilter");
            parameters.Add(new OracleParameter("fechaInicioFilter", fechaInicio.Value.Date));
        }

        if (fechaFin.HasValue)
        {
            whereClauses.Add("AUD_FECHA <= :fechaFinFilter");
            parameters.Add(new OracleParameter("fechaFinFilter", fechaFin.Value.Date.AddDays(1).AddSeconds(-1)));
        }

        if (!string.IsNullOrWhiteSpace(buscar))
        {
            whereClauses.Add("(LOWER(AUD_USR_EMAIL) LIKE :buscarFilter OR LOWER(NVL(AUD_USR_EMAIL, (SELECT USR_EMAIL FROM RL_USUARIOS WHERE USR_ID = AUD_USR_ID))) LIKE :buscarFilter OR LOWER(AUD_TABLA) LIKE :buscarFilter OR LOWER(AUD_IP) LIKE :buscarFilter OR LOWER(AUD_REGISTRO_ID) LIKE :buscarFilter)");
            parameters.Add(new OracleParameter("buscarFilter", $"%{buscar.Trim().ToLower()}%"));
        }

        string whereSql = whereClauses.Count > 0 ? "WHERE " + string.Join(" AND ", whereClauses) : "";

        // Consulta 1: obtiene el total para paginación sin traer todos los registros.
        int total = 0;
        await using (var countCmd = conn.CreateCommand())
        {
            countCmd.BindByName = true;
            countCmd.CommandText = $"SELECT COUNT(*) FROM RL_AUDITORIA {whereSql}";
            foreach (var p in parameters)
            {
                countCmd.Parameters.Add(new OracleParameter(p.ParameterName, p.Value));
            }
            total = Convert.ToInt32(await countCmd.ExecuteScalarAsync());
        }

        // Consulta 2: el ordenamiento validado se inserta dentro de la consulta paginada,
        // antes de ROWNUM, para que cada página sea estable y coherente con los filtros.
        var orderSql = ConstruirOrdenBitacora(orden, direccion);
        var list = new List<AuditoriaDto>();
        await using (var queryCmd = conn.CreateCommand())
        {
            queryCmd.BindByName = true;
            int maxRow = pagina * limite;
            int minRow = (pagina - 1) * limite;

            queryCmd.CommandText = $@"
                SELECT * FROM (
                    SELECT a.*, ROWNUM rnum FROM (
                        SELECT AUD_ID, AUD_TABLA, AUD_REGISTRO_ID, AUD_ACCION, 
                               AUD_DATOS_ANT, AUD_DATOS_NVO, AUD_USR_ID, 
                               NVL((SELECT USR_NOMBRE || ' ' || USR_APELLIDO FROM RL_USUARIOS WHERE USR_ID = AUD_USR_ID), AUD_USR_EMAIL) AS AUD_USR_EMAIL, 
                               AUD_IP, AUD_FECHA, AUD_MODULO
                        FROM RL_AUDITORIA
                        {whereSql}
                        {orderSql}
                    ) a WHERE ROWNUM <= :maxRow
                ) WHERE rnum > :minRow";

            foreach (var p in parameters)
            {
                queryCmd.Parameters.Add(new OracleParameter(p.ParameterName, p.Value));
            }
            queryCmd.Parameters.Add(new OracleParameter("maxRow", maxRow));
            queryCmd.Parameters.Add(new OracleParameter("minRow", minRow));

            await using var reader = await queryCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new AuditoriaDto
                {
                    AudId = Convert.ToInt64(reader["AUD_ID"]),
                    Tabla = reader["AUD_TABLA"]?.ToString() ?? string.Empty,
                    RegistroId = reader["AUD_REGISTRO_ID"]?.ToString() ?? string.Empty,
                    Accion = reader["AUD_ACCION"]?.ToString() ?? string.Empty,
                    DatosAnt = reader["AUD_DATOS_ANT"] == DBNull.Value ? null : reader["AUD_DATOS_ANT"]?.ToString(),
                    DatosNvo = reader["AUD_DATOS_NVO"] == DBNull.Value ? null : reader["AUD_DATOS_NVO"]?.ToString(),
                    UsrId = reader["AUD_USR_ID"] == DBNull.Value ? null : Convert.ToInt64(reader["AUD_USR_ID"]),
                    UsrEmail = reader["AUD_USR_EMAIL"] == DBNull.Value ? null : reader["AUD_USR_EMAIL"]?.ToString(),
                    Ip = reader["AUD_IP"] == DBNull.Value ? null : reader["AUD_IP"]?.ToString(),
                    Fecha = Convert.ToDateTime(reader["AUD_FECHA"]),
                    Modulo = reader["AUD_MODULO"] == DBNull.Value ? null : reader["AUD_MODULO"]?.ToString()
                });
            }
        }

        return (list, total);
    }

    private static string ConstruirOrdenBitacora(string? orden, string? direccion)
    {
        var clave = string.IsNullOrWhiteSpace(orden) ? "fecha" : orden.Trim();
        if (!ColumnasOrdenables.TryGetValue(clave, out var columna))
        {
            columna = ColumnasOrdenables["fecha"];
        }

        var sentido = string.Equals(direccion?.Trim(), "desc", StringComparison.OrdinalIgnoreCase)
            ? "DESC"
            : "ASC";

        var desempate = string.Equals(columna, "AUD_ID", StringComparison.Ordinal)
            ? string.Empty
            : $", AUD_ID {sentido}";

        return $"ORDER BY {columna} {sentido}{desempate}";
    }

    public async Task<(List<AuditoriaDto> Datos, int Total)> ObtenerPorEntidadPaginadaAsync(
        string tabla, string registroId, string? registroAlternativo, int pagina, int limite)
    {
        pagina = Math.Max(1, pagina);
        limite = Math.Clamp(limite, 1, 100);
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        string identidad = string.IsNullOrWhiteSpace(registroAlternativo)
            ? "AUD_REGISTRO_ID = :registroId"
            : "(AUD_REGISTRO_ID = :registroId OR AUD_REGISTRO_ID = :registroAlternativo)";
        string where = $"AUD_TABLA = :tabla AND {identidad}";
        int total;
        await using (var count = conn.CreateCommand())
        {
            count.BindByName = true;
            count.CommandText = $"SELECT COUNT(*) FROM RL_AUDITORIA WHERE {where}";
            count.Parameters.Add(new OracleParameter("tabla", tabla));
            count.Parameters.Add(new OracleParameter("registroId", registroId));
            if (!string.IsNullOrWhiteSpace(registroAlternativo)) count.Parameters.Add(new OracleParameter("registroAlternativo", registroAlternativo));
            total = Convert.ToInt32(await count.ExecuteScalarAsync());
        }

        var datos = new List<AuditoriaDto>();
        await using var query = conn.CreateCommand();
        query.BindByName = true;
        query.CommandText = $@"
            SELECT * FROM (
                SELECT a.*, ROWNUM rnum FROM (
                    SELECT AUD_ID, AUD_TABLA, AUD_REGISTRO_ID, AUD_ACCION,
                           AUD_DATOS_ANT, AUD_DATOS_NVO, AUD_USR_ID,
                           NVL((SELECT USR_NOMBRE || ' ' || USR_APELLIDO FROM RL_USUARIOS WHERE USR_ID = AUD_USR_ID), AUD_USR_EMAIL) AS AUD_USR_EMAIL,
                           AUD_IP, AUD_FECHA, AUD_MODULO
                      FROM RL_AUDITORIA
                     WHERE {where}
                     ORDER BY AUD_FECHA DESC, AUD_ID DESC
                ) a WHERE ROWNUM <= :maxRow
            ) WHERE rnum > :minRow";
        query.Parameters.Add(new OracleParameter("tabla", tabla));
        query.Parameters.Add(new OracleParameter("registroId", registroId));
        if (!string.IsNullOrWhiteSpace(registroAlternativo)) query.Parameters.Add(new OracleParameter("registroAlternativo", registroAlternativo));
        query.Parameters.Add(new OracleParameter("maxRow", pagina * limite));
        query.Parameters.Add(new OracleParameter("minRow", (pagina - 1) * limite));
        await using var reader = await query.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            datos.Add(new AuditoriaDto
            {
                AudId = Convert.ToInt64(reader["AUD_ID"]), Tabla = reader["AUD_TABLA"]?.ToString() ?? string.Empty,
                RegistroId = reader["AUD_REGISTRO_ID"]?.ToString() ?? string.Empty, Accion = reader["AUD_ACCION"]?.ToString() ?? string.Empty,
                DatosAnt = reader["AUD_DATOS_ANT"] == DBNull.Value ? null : reader["AUD_DATOS_ANT"]?.ToString(),
                DatosNvo = reader["AUD_DATOS_NVO"] == DBNull.Value ? null : reader["AUD_DATOS_NVO"]?.ToString(),
                UsrId = reader["AUD_USR_ID"] == DBNull.Value ? null : Convert.ToInt64(reader["AUD_USR_ID"]),
                UsrEmail = reader["AUD_USR_EMAIL"] == DBNull.Value ? null : reader["AUD_USR_EMAIL"]?.ToString(),
                Ip = reader["AUD_IP"] == DBNull.Value ? null : reader["AUD_IP"]?.ToString(), Fecha = Convert.ToDateTime(reader["AUD_FECHA"]),
                Modulo = reader["AUD_MODULO"] == DBNull.Value ? null : reader["AUD_MODULO"]?.ToString()
            });
        }
        return (datos, total);
    }

    public async Task<(List<AuditoriaDto> Datos, int Total)> ObtenerPorFamiliaPaginadaAsync(long familiaId, int pagina, int limite)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync();

        string? codigo;
        await using (var family = conn.CreateCommand())
        {
            family.BindByName = true;
            family.CommandText = "SELECT FAM_CODIGO FROM RL_MR_FAMILIAS_FORMULARIO WHERE FAM_ID=:familiaId";
            family.Parameters.Add(new OracleParameter("familiaId", familiaId));
            codigo = (await family.ExecuteScalarAsync())?.ToString();
        }

        if (string.IsNullOrWhiteSpace(codigo)) return (new List<AuditoriaDto>(), 0);

        // Un registro histórico puede usar el código de la familia. Si otra
        // familia usa como código el ID numérico consultado, ese texto es
        // ambiguo y no debe atribuirse arbitrariamente a ninguna entidad.
        string? codigoHistorico = codigo;
        await using (var ambiguity = conn.CreateCommand())
        {
            ambiguity.BindByName = true;
            ambiguity.CommandText = @"
                SELECT COUNT(*)
                  FROM RL_MR_FAMILIAS_FORMULARIO
                 WHERE FAM_ID <> :familiaId
                   AND FAM_CODIGO = :registroId";
            ambiguity.Parameters.Add(new OracleParameter("familiaId", familiaId));
            ambiguity.Parameters.Add(new OracleParameter("registroId", familiaId.ToString()));
            if (Convert.ToInt32(await ambiguity.ExecuteScalarAsync()) > 0)
                codigoHistorico = null;
        }

        return await ObtenerPorEntidadPaginadaAsync(
            "RL_MR_FAMILIAS_FORMULARIO",
            familiaId.ToString(),
            codigoHistorico,
            pagina,
            limite);
    }
}
