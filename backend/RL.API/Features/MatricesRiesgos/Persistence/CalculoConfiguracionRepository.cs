using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Oracle.ManagedDataAccess.Client;
using Oracle.ManagedDataAccess.Types;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.MatricesRiesgos.Contracts;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Infrastructure.Database;

namespace RL.API.Features.MatricesRiesgos.Persistence;

public sealed class CalculoConfiguracionRepository : ICalculoConfiguracionRepository
{
    private const string Modulo = "MatricesRiesgos";
    private readonly OracleDbContext _db;
    private readonly IAuditoriaRepository _auditoria;

    public CalculoConfiguracionRepository(OracleDbContext db, IAuditoriaRepository auditoria)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _auditoria = auditoria ?? throw new ArgumentNullException(nameof(auditoria));
    }

    public async Task<IReadOnlyList<FormulaDto>> ListarFormulasAsync(bool incluirInactivas)
    {
        await using var c = _db.CreateConnection(); await c.OpenAsync();
        const string sql = "SELECT FOR_ID,FOR_CODIGO,FOR_NOMBRE,FOR_DESCRIPCION,FOR_ESTADO,FOR_FECHA_CREACION,FOR_VERSION_ROW FROM RL_MR_FORMULAS WHERE (:p_incluir_inactivas=1 OR FOR_ESTADO='ACTIVE') ORDER BY FOR_CODIGO";
        await using var cmd = Command(sql, c); cmd.Parameters.Add(new OracleParameter("p_incluir_inactivas", incluirInactivas ? 1 : 0));
        var result = new List<FormulaDto>(); await using var r = await cmd.ExecuteReaderAsync(); while (await r.ReadAsync()) result.Add(ReadFormula(r)); return result;
    }

    public async Task<FormulaDto?> ObtenerFormulaAsync(long id)
    {
        await using var c = _db.CreateConnection(); await c.OpenAsync();
        await using var cmd = Command("SELECT FOR_ID,FOR_CODIGO,FOR_NOMBRE,FOR_DESCRIPCION,FOR_ESTADO,FOR_FECHA_CREACION,FOR_VERSION_ROW FROM RL_MR_FORMULAS WHERE FOR_ID=:id", c); cmd.Parameters.Add(new OracleParameter("id", id));
        await using var r = await cmd.ExecuteReaderAsync(); return await r.ReadAsync() ? ReadFormula(r) : null;
    }

    public async Task<long> CrearFormulaAsync(CrearFormulaDto dto, long usuarioId, string? ip)
    {
        await using var c = _db.CreateConnection(); await c.OpenAsync(); await using var tx = c.BeginTransaction();
        try
        {
            long formulaId = await Next(c, tx, "SEQ_RL_MR_FORMULAS");
            await Execute(c, tx, "INSERT INTO RL_MR_FORMULAS(FOR_ID,FOR_CODIGO,FOR_NOMBRE,FOR_DESCRIPCION,FOR_ESTADO,FOR_FECHA_CREACION,FOR_USR_CREACION,FOR_VERSION_ROW) VALUES(:id,:code,:name,:description,'ACTIVE',SYSDATE,:userId,1)",
                P("id", formulaId), P("code", dto.Codigo), P("name", dto.Nombre), P("description", (object?)dto.Descripcion ?? DBNull.Value), P("userId", usuarioId));
            await InsertFormulaVersion(c, tx, formulaId, 1, dto.VersionInicial, usuarioId);
            await _auditoria.RegistrarAsync(c, tx, "RL_MR_FORMULAS", formulaId.ToString(), "INSERT", null, AuditJson(dto.Codigo, 1, "DRAFT"), usuarioId, null, ip, Modulo);
            await tx.CommitAsync(); return formulaId;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<long> CrearFormulaVersionAsync(long formulaId, CrearFormulaVersionDto dto, long usuarioId, string? ip)
    {
        await using var c = _db.CreateConnection(); await c.OpenAsync(); await using var tx = c.BeginTransaction();
        try
        {
            await Lock(c, tx, "SELECT FOR_ID FROM RL_MR_FORMULAS WHERE FOR_ID=:id AND FOR_ESTADO='ACTIVE' FOR UPDATE", formulaId);
            (long? pendingId, string? pendingState) = await PendingVersion(c, tx, "RL_MR_FORMULA_VERSIONES", "FOV_ID", "FOV_FORMULA_ID", "FOV_ESTADO", formulaId);
            if (pendingState is not null)
            {
                if (pendingState.Equals("DRAFT", StringComparison.OrdinalIgnoreCase))
                {
                    if (!await FormulaDraftMatches(c, tx, pendingId!.Value, dto))
                        throw new CalculoConfiguracionConflictException("Ya existe un borrador de fórmula con un contenido diferente; recupérelo antes de reintentar.");
                    await tx.CommitAsync(); return pendingId.Value;
                }
                throw new InvalidOperationException("La fórmula tiene una versión en revisión; debe continuar ese ciclo antes de crear otro borrador.");
            }
            int next = await NextVersion(c, tx, "FOV_VERSION", "FOV_FORMULA_ID", "RL_MR_FORMULA_VERSIONES", formulaId);
            long id = await Next(c, tx, "SEQ_RL_MR_FORMULA_VERSIONES"); await InsertFormulaVersion(c, tx, formulaId, next, dto, usuarioId, id);
            await _auditoria.RegistrarAsync(c, tx, "RL_MR_FORMULA_VERSIONES", id.ToString(), "INSERT", null, AuditJson(formulaId, next, "DRAFT"), usuarioId, null, ip, Modulo);
            await tx.CommitAsync(); return id;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<bool> ActualizarFormulaBorradorAsync(long versionId, ActualizarFormulaBorradorDto dto, long usuarioId, string? ip)
    {
        string hash = FormulaHash(dto.Expresion, dto.TipoResultado);
        await using var c = _db.CreateConnection(); await c.OpenAsync(); await using var tx = c.BeginTransaction();
        try
        {
            VersionMasterLock? master = await LockVersionMasterAsync(c, tx, VersionResource.Formula, versionId);
            if (master is null || master.State == "RETIRED") { await tx.RollbackAsync(); return false; }
            const string sql = "UPDATE RL_MR_FORMULA_VERSIONES SET FOV_EXPRESION=:expression,FOV_TIPO_RESULTADO=:resultType,FOV_HASH=:hash,FOV_VERSION_ROW=FOV_VERSION_ROW+1 WHERE FOV_ID=:id AND FOV_ESTADO='DRAFT' AND FOV_VERSION_ROW=:p_version_row";
            int n = await Execute(c, tx, sql, PClob("expression", dto.Expresion), P("resultType", dto.TipoResultado.Trim().ToUpperInvariant()), P("hash", hash), P("id", versionId), P("p_version_row", dto.VersionRow));
            if (n != 1) { await tx.RollbackAsync(); return false; }
            await _auditoria.RegistrarAsync(c, tx, "RL_MR_FORMULA_VERSIONES", versionId.ToString(), "UPDATE", null, AuditJson(versionId, dto.VersionRow + 1, "DRAFT"), usuarioId, null, ip, Modulo);
            await tx.CommitAsync(); return true;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<bool> ActualizarFormulaMetadataAsync(long formulaId, ActualizarFormulaMetadataDto dto, long usuarioId, string? ip)
    {
        await using var c = _db.CreateConnection(); await c.OpenAsync(); await using var tx = c.BeginTransaction();
        try
        {
            await using var read = Command("SELECT FOR_CODIGO,FOR_NOMBRE,FOR_DESCRIPCION,FOR_ESTADO,FOR_VERSION_ROW FROM RL_MR_FORMULAS WHERE FOR_ID=:id FOR UPDATE", c, tx);
            read.Parameters.Add(P("id", formulaId));
            await using var reader = await read.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) { await tx.RollbackAsync(); return false; }

            string codigo = reader.GetString(0);
            string nombreAnterior = reader.GetString(1);
            string? descripcionAnterior = NullString(reader, 2);
            string estadoActual = reader.GetString(3);
            int versionRowActual = reader.GetInt32(4);
            if (versionRowActual != dto.VersionRow || estadoActual.Equals("RETIRED", StringComparison.OrdinalIgnoreCase)) { await tx.RollbackAsync(); return false; }
            await reader.CloseAsync();

            int changed = await Execute(c, tx,
                "UPDATE RL_MR_FORMULAS SET FOR_NOMBRE=:name,FOR_DESCRIPCION=:description,FOR_VERSION_ROW=FOR_VERSION_ROW+1 WHERE FOR_ID=:id AND FOR_VERSION_ROW=:p_version_row",
                P("name", dto.Nombre), P("description", (object?)dto.Descripcion ?? DBNull.Value), P("id", formulaId), P("p_version_row", dto.VersionRow));
            if (changed != 1) { await tx.RollbackAsync(); return false; }

            await _auditoria.RegistrarAsync(
                c, tx, "RL_MR_FORMULAS", formulaId.ToString(), "UPDATE",
                AuditFormulaMetadataJson(codigo, nombreAnterior, descripcionAnterior, versionRowActual),
                AuditFormulaMetadataJson(codigo, dto.Nombre, dto.Descripcion, versionRowActual + 1),
                usuarioId, null, ip, Modulo);
            await tx.CommitAsync(); return true;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<bool> CrearFormulaUsoAsync(CrearFormulaUsoDto dto, long usuarioId, string? ip)
    {
        string fieldKey = dto.CampoClave.Trim();
        if (fieldKey.Length == 0) throw new InvalidOperationException("El campo contractual es obligatorio.");
        await using var c = _db.CreateConnection(); await c.OpenAsync(); await using var tx = c.BeginTransaction();
        try
        {
            await CatalogWorkflowSchema.LockCatalogDependencyWritesAsync(c, tx);
            const string formVersionSql = "SELECT VER_ESTADO,VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id FOR UPDATE";
            await using var formVersionCommand = Command(formVersionSql, c, tx);
            formVersionCommand.Parameters.Add(P("id", dto.VersionFormularioId));
            await using var formVersionReader = await formVersionCommand.ExecuteReaderAsync();
            if (!await formVersionReader.ReadAsync()) throw new KeyNotFoundException("La versión de formulario no existe.");
            string formVersionState = formVersionReader.GetString(0);
            string formVersionJson = formVersionReader.GetString(1);
            if (!formVersionState.Equals("DRAFT", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Los usos de fórmula solo pueden modificarse en una versión de formulario en borrador.");
            EnsureFormulaUsageFieldExists(formVersionJson, fieldKey);
            await formVersionReader.DisposeAsync();

            await EnsurePublishedFormulaVersion(c, tx, dto.FormulaVersionId);

            long id = await Next(c, tx, "SEQ_RL_MR_FORMULA_USOS");
            await Execute(c, tx, "INSERT INTO RL_MR_FORMULA_USOS(FUS_ID,FUS_VERSION_FORMULARIO_ID,FUS_CAMPO_CLAVE,FUS_FORMULA_VERSION_ID,FUS_FECHA_CREACION,FUS_USR_CREACION) VALUES(:id,:formVersion,:fieldKey,:formulaVersion,SYSDATE,:userId)",
                P("id", id), P("formVersion", dto.VersionFormularioId), P("fieldKey", fieldKey), P("formulaVersion", dto.FormulaVersionId), P("userId", usuarioId));
            await _auditoria.RegistrarAsync(c, tx, "RL_MR_FORMULA_USOS", id.ToString(), "INSERT", null, AuditJson(fieldKey, 0, "ACTIVE"), usuarioId, null, ip, Modulo);
            await tx.CommitAsync(); return true;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<bool> ReemplazarFormulaUsosAsync(long versionFormularioId, IReadOnlyList<CrearFormulaUsoDto> usos, long usuarioId, string? ip)
    {
        await using var c = _db.CreateConnection(); await c.OpenAsync(); await using var tx = c.BeginTransaction();
        try
        {
            await CatalogWorkflowSchema.LockCatalogDependencyWritesAsync(c, tx);
            const string lockSql = "SELECT VER_ESTADO,VER_JSON FROM RL_MR_VERSIONES_FORMULARIO WHERE VER_ID=:id FOR UPDATE";
            string formVersionJson;
            {
                await using var lockCommand = Command(lockSql, c, tx);
                lockCommand.Parameters.Add(P("id", versionFormularioId));
                await using var lockReader = await lockCommand.ExecuteReaderAsync();
                if (!await lockReader.ReadAsync()) throw new KeyNotFoundException("La versión de formulario no existe.");
                if (!lockReader.GetString(0).Equals("DRAFT", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Los usos de fórmula solo pueden modificarse en una versión de formulario en borrador.");
                formVersionJson = lockReader.GetString(1);
            }

            foreach (CrearFormulaUsoDto uso in usos)
            {
                EnsureFormulaUsageFieldExists(formVersionJson, uso.CampoClave.Trim());
                await EnsurePublishedFormulaVersion(c, tx, uso.FormulaVersionId);
            }

            var existingIds = new List<long>();
            await using (var existingCommand = Command("SELECT FUS_ID FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:id FOR UPDATE", c, tx))
            {
                existingCommand.Parameters.Add(P("id", versionFormularioId));
                await using var existingReader = await existingCommand.ExecuteReaderAsync();
                while (await existingReader.ReadAsync()) existingIds.Add(existingReader.GetInt64(0));
            }

            await Execute(c, tx, "DELETE FROM RL_MR_FORMULA_USOS WHERE FUS_VERSION_FORMULARIO_ID=:id", P("id", versionFormularioId));
            foreach (var existingId in existingIds)
                await _auditoria.RegistrarAsync(c, tx, "RL_MR_FORMULA_USOS", existingId.ToString(), "DELETE", null, AuditJson(versionFormularioId, 0, "REMOVED"), usuarioId, null, ip, Modulo);

            foreach (var uso in usos)
            {
                var fieldKey = uso.CampoClave.Trim();
                var id = await Next(c, tx, "SEQ_RL_MR_FORMULA_USOS");
                await Execute(c, tx, "INSERT INTO RL_MR_FORMULA_USOS(FUS_ID,FUS_VERSION_FORMULARIO_ID,FUS_CAMPO_CLAVE,FUS_FORMULA_VERSION_ID,FUS_FECHA_CREACION,FUS_USR_CREACION) VALUES(:id,:formVersion,:fieldKey,:formulaVersion,SYSDATE,:userId)",
                    P("id", id), P("formVersion", versionFormularioId), P("fieldKey", fieldKey), P("formulaVersion", uso.FormulaVersionId), P("userId", usuarioId));
                await _auditoria.RegistrarAsync(c, tx, "RL_MR_FORMULA_USOS", id.ToString(), "INSERT", null, AuditJson(fieldKey, 0, "ACTIVE"), usuarioId, null, ip, Modulo);
            }

            await tx.CommitAsync(); return true;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<IReadOnlyList<FormulaManualRegistroDto>> RegistrarFormulasManualesAsync(IReadOnlyList<RegistrarFormulaManualDto> formulas, long usuarioId, string? ip)
    {
        await using var c = _db.CreateConnection();
        await c.OpenAsync();
        await using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            // A deterministic master-row lock serializes the read/compare/create
            // window without changing schema or creating executable usages.
            await LockAnyActiveFormula(c, tx);
            var candidates = new List<ManualFormulaCandidate>();
            const string existingSql = @"SELECT f.FOR_ID,f.FOR_CODIGO,f.FOR_NOMBRE,f.FOR_ESTADO,
                                                v.FOV_ID,v.FOV_VERSION,v.FOV_EXPRESION,v.FOV_TIPO_RESULTADO,v.FOV_ESTADO,v.FOV_HASH
                                           FROM RL_MR_FORMULAS f
                                           JOIN RL_MR_FORMULA_VERSIONES v ON v.FOV_FORMULA_ID=f.FOR_ID
                                          ORDER BY f.FOR_ID,v.FOV_VERSION";
            await using (var existingCommand = Command(existingSql, c, tx))
            await using (var existingReader = await existingCommand.ExecuteReaderAsync())
            {
                while (await existingReader.ReadAsync())
                {
                    string expression = existingReader.GetString(6);
                    string canonical;
                    try { canonical = new FormulaEngine().CanonicalizeExpression(expression); }
                    catch (FormulaRuntimeException) { continue; }
                    candidates.Add(new ManualFormulaCandidate(
                        canonical,
                        existingReader.GetString(7).Trim().ToUpperInvariant(),
                        existingReader.GetInt64(0),
                        existingReader.GetString(3).Trim().ToUpperInvariant(),
                        existingReader.GetString(1),
                        existingReader.GetString(2),
                        existingReader.GetInt64(4),
                        existingReader.GetInt32(5),
                        expression,
                        existingReader.GetString(8),
                        existingReader.GetString(9)));
                }
            }

            var result = new List<FormulaManualRegistroDto>(formulas.Count);
            foreach (RegistrarFormulaManualDto formula in formulas)
            {
                string type = formula.TipoResultado.Trim().ToUpperInvariant();
                string canonical = new FormulaEngine().CanonicalizeExpression(formula.Expresion);
                List<ManualFormulaCandidate> equivalentCandidates = candidates.Where(candidate =>
                    candidate.CanonicalExpression.Equals(canonical, StringComparison.Ordinal)
                    && candidate.ResultType.Equals(type, StringComparison.OrdinalIgnoreCase)).ToList();
                ManualFormulaCandidate? equivalent = null;
                bool retiredEquivalentFound = false;
                foreach (ManualFormulaCandidate candidate in equivalentCandidates)
                {
                    if (candidate.MasterState.Equals("RETIRED", StringComparison.OrdinalIgnoreCase))
                    {
                        retiredEquivalentFound = true;
                        continue;
                    }
                    string? currentMasterState = await LockFormulaMasterStateAsync(c, tx, candidate.FormulaId);
                    if (currentMasterState is null) continue;
                    if (currentMasterState.Equals("RETIRED", StringComparison.OrdinalIgnoreCase))
                    {
                        retiredEquivalentFound = true;
                        continue;
                    }
                    equivalent = candidate with { MasterState = currentMasterState };
                    break;
                }

                if (equivalent is not null)
                {
                    result.Add(ToManualRegistration(formula.CampoClave, equivalent, reutilizada: true, creada: false));
                    continue;
                }
                if (retiredEquivalentFound)
                    throw new CalculoConfiguracionConflictException("La fórmula equivalente pertenece a un recurso retirado y no puede reutilizarse en una nueva definición.");

                string hash = CalculoConfiguracionValidation.Hash(canonical + "|" + type);
                string code = "MANUAL_" + hash[..32].ToUpperInvariant();
                if (candidates.Any(candidate => candidate.Code.Equals(code, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("La identidad determinista de la fórmula manual colisionó con una fórmula existente.");

                long formulaId = await Next(c, tx, "SEQ_RL_MR_FORMULAS");
                await Execute(c, tx, "INSERT INTO RL_MR_FORMULAS(FOR_ID,FOR_CODIGO,FOR_NOMBRE,FOR_DESCRIPCION,FOR_ESTADO,FOR_FECHA_CREACION,FOR_USR_CREACION,FOR_VERSION_ROW) VALUES(:id,:code,:name,:description,'ACTIVE',SYSDATE,:userId,1)",
                    P("id", formulaId), P("code", code), P("name", formula.Nombre.Trim()),
                    P("description", "Fórmula registrada desde el Constructor de Formularios; requiere revisión y publicación institucional."), P("userId", usuarioId));
                long versionId = await Next(c, tx, "SEQ_RL_MR_FORMULA_VERSIONES");
                await InsertFormulaVersion(c, tx, formulaId, 1,
                    new CrearFormulaVersionDto { Expresion = formula.Expresion.Trim(), TipoResultado = type }, usuarioId, versionId);
                await _auditoria.RegistrarAsync(c, tx, "RL_MR_FORMULAS", formulaId.ToString(), "INSERT", null, AuditJson(code, 1, "DRAFT"), usuarioId, null, ip, Modulo);
                await _auditoria.RegistrarAsync(c, tx, "RL_MR_FORMULA_VERSIONES", versionId.ToString(), "INSERT", null, AuditJson(code, 1, "DRAFT"), usuarioId, null, ip, Modulo);

                var created = new ManualFormulaCandidate(canonical, type, formulaId, "ACTIVE", code, formula.Nombre.Trim(), versionId, 1, formula.Expresion.Trim(), "DRAFT", FormulaHash(formula.Expresion, type));
                candidates.Add(created);
                result.Add(ToManualRegistration(formula.CampoClave, created, reutilizada: false, creada: true));
            }

            await tx.CommitAsync();
            return result;
        }
        catch (OracleException ex) when (ex.Number == 8177)
        {
            await tx.RollbackAsync();
            throw new CalculoConfiguracionConflictException("La fórmula equivalente cambió durante el registro. Actualice la consulta e inténtelo nuevamente.");
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<IReadOnlyList<FormulaVersionDto>> ListarFormulaVersionesAsync(long formulaId)
    {
        await using var c = _db.CreateConnection(); await c.OpenAsync();
        const string sql = "SELECT FOV_ID,FOV_FORMULA_ID,FOV_VERSION,FOV_EXPRESION,FOV_TIPO_RESULTADO,FOV_ESTADO,FOV_HASH,FOV_FECHA_INICIO,FOV_FECHA_FIN,FOV_FECHA_CREACION,FOV_VERSION_ROW FROM RL_MR_FORMULA_VERSIONES WHERE FOV_FORMULA_ID=:id ORDER BY FOV_VERSION DESC";
        await using var cmd = Command(sql, c); cmd.Parameters.Add(new OracleParameter("id", formulaId)); return await ReadFormulaVersions(cmd);
    }

    public async Task<IReadOnlyList<FormulaUsageDto>> ListarFormulaUsagesAsync(long formulaId)
    {
        await using var c = _db.CreateConnection(); await c.OpenAsync();
        const string sql = @"SELECT u.FUS_ID,u.FUS_VERSION_FORMULARIO_ID,u.FUS_CAMPO_CLAVE,u.FUS_FORMULA_VERSION_ID,
                                    v.FOV_VERSION,f.FOR_CODIGO,f.FOR_NOMBRE,fv.VER_CODIGO,fv.VER_VERSION,
                                    fam.FAM_NOMBRE,fv.VER_JSON,fv.VER_ESTADO
                               FROM RL_MR_FORMULA_USOS u
                               JOIN RL_MR_FORMULA_VERSIONES v ON v.FOV_ID=u.FUS_FORMULA_VERSION_ID
                               JOIN RL_MR_FORMULAS f ON f.FOR_ID=v.FOV_FORMULA_ID
                               JOIN RL_MR_VERSIONES_FORMULARIO fv ON fv.VER_ID=u.FUS_VERSION_FORMULARIO_ID
                               LEFT JOIN RL_MR_FAMILIAS_FORMULARIO fam ON fam.FAM_ID=fv.VER_FAMILIA_ID
                              WHERE v.FOV_FORMULA_ID=:id
                              ORDER BY u.FUS_VERSION_FORMULARIO_ID,u.FUS_CAMPO_CLAVE";
        await using var cmd = Command(sql, c);
        cmd.Parameters.Add(new OracleParameter("id", formulaId));
        var result = new List<FormulaUsageDto>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            string fieldKey = r.GetString(2);
            result.Add(new FormulaUsageDto
            {
                Id = r.GetInt64(0),
                VersionFormularioId = r.GetInt64(1),
                CampoClave = fieldKey,
                FormulaVersionId = r.GetInt64(3),
                FormulaVersion = r.GetInt32(4),
                FormulaCodigo = r.GetString(5),
                FormulaNombre = NullString(r, 6),
                FormulaNombreFuente = r.IsDBNull(6) ? null : "MAESTRO_ACTUAL",
                FormularioCodigo = NullString(r, 7),
                FormularioVersion = NullableInt(r, 8),
                FamiliaNombre = NullString(r, 9),
                FamiliaNombreFuente = r.IsDBNull(9) ? null : "MAESTRO_ACTUAL",
                FormularioEstado = NullString(r, 11),
                CampoNombre = ResolvePersistedFieldName(r.GetString(10), fieldKey)
            });
        }
        return result;
    }

    public async Task<IReadOnlyList<RecursoCalculoUsoDto>> ListarRecursoUsagesAsync(string tipo, long id)
    {
        string kind = tipo.Trim().ToUpperInvariant();
        if (kind is not ("FUNCTION" or "PARAMETER" or "CATALOG")) throw new ArgumentException("Tipo de recurso no reconocido.", nameof(tipo));
        await using var c = _db.CreateConnection(); await c.OpenAsync();
        await EnsurePublicationPinsSchemaReadyAsync(c, null);
        const string consumerNameSql = @"CASE p.RCP_RECURSO_TIPO
            WHEN 'FORMULA' THEN (SELECT f.FOR_NOMBRE FROM RL_MR_FORMULA_VERSIONES fv JOIN RL_MR_FORMULAS f ON f.FOR_ID=fv.FOV_FORMULA_ID WHERE fv.FOV_ID=p.RCP_VERSION_ID)
            WHEN 'FUNCTION' THEN (SELECT f.FUN_NOMBRE FROM RL_MR_FUNCION_VERSIONES fv JOIN RL_MR_FUNCIONES f ON f.FUN_ID=fv.FUV_FUNCION_ID WHERE fv.FUV_ID=p.RCP_VERSION_ID)
            WHEN 'PARAMETER' THEN (SELECT a.PAC_NOMBRE FROM RL_MR_PARAMETRO_VERSIONES pv JOIN RL_MR_PARAMETROS_CALCULO a ON a.PAC_ID=pv.PAV_PARAMETRO_ID WHERE pv.PAV_ID=p.RCP_VERSION_ID)
            ELSE NULL END";
        string functionSql = @"SELECT p.RCP_ID,p.RCP_RECURSO_TIPO,p.RCP_VERSION_ID,p.RCP_CODIGO,p.RCP_VERSION,p.RCP_HASH,d.RCD_REVISION_ID,d.RCD_RUNTIME_HASH,d.RCD_VERSION_ID," + consumerNameSql + @"
          FROM RL_MR_CALC_PUBLICACION_DEPS d JOIN RL_MR_CALC_PUBLICACIONES p ON p.RCP_ID=d.RCD_PUBLICACION_ID
          JOIN RL_MR_FUNCION_VERSIONES v ON v.FUV_ID=d.RCD_VERSION_ID
         WHERE d.RCD_TIPO='FUNCTION' AND v.FUV_FUNCION_ID=:id ORDER BY p.RCP_ID";
        string parameterSql = @"SELECT p.RCP_ID,p.RCP_RECURSO_TIPO,p.RCP_VERSION_ID,p.RCP_CODIGO,p.RCP_VERSION,p.RCP_HASH,d.RCD_REVISION_ID,d.RCD_RUNTIME_HASH,d.RCD_VERSION_ID," + consumerNameSql + @"
          FROM RL_MR_CALC_PUBLICACION_DEPS d JOIN RL_MR_CALC_PUBLICACIONES p ON p.RCP_ID=d.RCD_PUBLICACION_ID
          JOIN RL_MR_PARAMETRO_VERSIONES v ON v.PAV_ID=d.RCD_VERSION_ID
         WHERE d.RCD_TIPO='PARAMETER' AND v.PAV_PARAMETRO_ID=:id ORDER BY p.RCP_ID";
        string catalogSql = @"SELECT p.RCP_ID,p.RCP_RECURSO_TIPO,p.RCP_VERSION_ID,p.RCP_CODIGO,p.RCP_VERSION,p.RCP_HASH,d.RCD_REVISION_ID,d.RCD_RUNTIME_HASH,d.RCD_VERSION_ID," + consumerNameSql + @"
          FROM RL_MR_CALC_PUBLICACION_DEPS d JOIN RL_MR_CALC_PUBLICACIONES p ON p.RCP_ID=d.RCD_PUBLICACION_ID
         WHERE d.RCD_TIPO='CATALOG' AND (d.RCD_VERSION_ID=:id OR d.RCD_REVISION_ID IN (SELECT r.CREV_ID FROM RL_MR_CATALOGOS_REVISIONES r WHERE r.CREV_CATALOGO_ID=:catalogId)) ORDER BY p.RCP_ID";
        string sql = kind switch { "FUNCTION" => functionSql, "PARAMETER" => parameterSql, _ => catalogSql };
        await using var cmd = Command(sql, c);
        cmd.Parameters.Add(new OracleParameter("id", id));
        if (kind == "CATALOG") cmd.Parameters.Add(new OracleParameter("catalogId", id));
        var result = new List<RecursoCalculoUsoDto>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            result.Add(new RecursoCalculoUsoDto
            {
                PublicacionId = reader.GetInt64(0),
                ConsumidorTipo = reader.GetString(1),
                ConsumidorVersionId = reader.GetInt64(2),
                ConsumidorCodigo = reader.GetString(3),
                ConsumidorVersion = reader.GetInt32(4),
                ConsumidorHash = reader.GetString(5),
                RevisionCatalogoId = reader.IsDBNull(6) ? null : reader.GetInt64(6),
                RuntimeHash = NullString(reader, 7),
                RecursoVersionId = reader.IsDBNull(8) ? null : reader.GetInt64(8),
                ConsumidorNombre = NullString(reader, 9),
                ConsumidorNombreFuente = reader.IsDBNull(9) ? null : "MAESTRO_ACTUAL"
            });
        }
        await reader.DisposeAsync();
        if (kind == "CATALOG")
            await AppendFormCatalogUsagesAsync(c, id, result);
        return result;
    }

    private static async Task AppendFormCatalogUsagesAsync(OracleConnection connection, long catalogId, List<RecursoCalculoUsoDto> result)
    {
        string? catalogCode;
        await using (var catalog = Command("SELECT CAT_CODIGO FROM RL_MR_CATALOGOS WHERE CAT_ID=:id", connection))
        {
            catalog.Parameters.Add(P("id", catalogId));
            catalogCode = Convert.ToString(await catalog.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
        }
        if (string.IsNullOrWhiteSpace(catalogCode)) return;

        await using var forms = Command(@"SELECT v.VER_ID,v.VER_CODIGO,v.VER_VERSION,v.VER_HASH,v.VER_JSON,f.FAM_NOMBRE,v.VER_ESTADO
            FROM RL_MR_VERSIONES_FORMULARIO v
            LEFT JOIN RL_MR_FAMILIAS_FORMULARIO f ON f.FAM_ID=v.VER_FAMILIA_ID
            ORDER BY v.VER_ID", connection);
        await using var reader = await forms.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            long versionFormularioId = reader.GetInt64(0);
            string code = reader.GetString(1);
            int version = reader.GetInt32(2);
            string hash = reader.GetString(3);
            string? familyName = NullString(reader, 5);
            string? formState = NullString(reader, 6);
            JsonNode? parsed;
            try { parsed = JsonNode.Parse(reader.GetString(4)); }
            catch (JsonException) { continue; }
            if (parsed is null) continue;
            JsonNode root = parsed;

            HashSet<string> fields = MatricesRiesgosRepository.CamposAsociadosCatalogo(root, catalogCode);
            foreach (string field in fields)
            {
                result.Add(new RecursoCalculoUsoDto
                {
                    PublicacionId = null,
                    ConsumidorTipo = "FORMULARIO",
                    ConsumidorVersionId = versionFormularioId,
                    ConsumidorCodigo = code,
                    ConsumidorVersion = version,
                    ConsumidorHash = hash,
                    TipoRelacion = "CAMPO_CATALOGO",
                    VersionFormularioId = versionFormularioId,
                    FormularioVersion = version,
                    FormularioCodigo = code,
                    FormularioEstado = formState,
                    FamiliaNombre = familyName,
                    FamiliaNombreFuente = familyName is null ? null : "MAESTRO_ACTUAL",
                    CampoClave = field,
                    CampoNombre = ResolvePersistedFieldName(reader.GetString(4), field)
                });
            }

            if (fields.Count == 0 && CatalogoIncorporadoEnSnapshot(root, catalogCode))
            {
                result.Add(new RecursoCalculoUsoDto
                {
                    PublicacionId = null,
                    ConsumidorTipo = "FORMULARIO",
                    ConsumidorVersionId = versionFormularioId,
                    ConsumidorCodigo = code,
                    ConsumidorVersion = version,
                    ConsumidorHash = hash,
                    TipoRelacion = "SNAPSHOT_INCORPORADO",
                    VersionFormularioId = versionFormularioId,
                    FormularioVersion = version,
                    FormularioCodigo = code,
                    FormularioEstado = formState,
                    FamiliaNombre = familyName,
                    FamiliaNombreFuente = familyName is null ? null : "MAESTRO_ACTUAL"
                });
            }
        }
    }

    private static string? ResolvePersistedFieldName(string definitionJson, string fieldKey)
    {
        try
        {
            JsonNode? root = JsonNode.Parse(definitionJson);
            if (JsonPropertyIgnoreCase(root, "secciones") is not JsonArray sections) return null;
            foreach (JsonNode? section in sections)
            {
                if (JsonPropertyIgnoreCase(section, "campos") is not JsonArray fields) continue;
                foreach (JsonNode? field in fields)
                {
                    string? key = JsonTextIgnoreCase(field, "clave")
                        ?? JsonTextIgnoreCase(field, "rutaDatos")
                        ?? JsonTextIgnoreCase(field, "identificador")
                        ?? JsonTextIgnoreCase(field, "id");
                    if (!string.Equals(key?.Trim(), fieldKey.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                    string? label = JsonTextIgnoreCase(field, "etiqueta") ?? JsonTextIgnoreCase(field, "label");
                    return string.IsNullOrWhiteSpace(label) ? null : label.Trim();
                }
            }
        }
        catch (JsonException) { }
        return null;
    }

    private static JsonNode? JsonPropertyIgnoreCase(JsonNode? node, string propertyName) =>
        node is JsonObject obj
            ? obj.FirstOrDefault(pair => pair.Key.Equals(propertyName, StringComparison.OrdinalIgnoreCase)).Value
            : null;

    private static string? JsonTextIgnoreCase(JsonNode? node, string propertyName)
    {
        JsonNode? value = JsonPropertyIgnoreCase(node, propertyName);
        return value is JsonValue jsonValue && jsonValue.TryGetValue<string>(out string? text) ? text : null;
    }

    private static bool CatalogoIncorporadoEnSnapshot(JsonNode root, string codigo)
    {
        if (root["catalogos"] is not JsonArray catalogos) return false;
        foreach (JsonNode? item in catalogos)
        {
            if (item is not JsonObject obj) continue;
            foreach (string property in new[] { "codigo", "codigoCatalogo", "catalogoCodigo" })
            {
                if (obj[property] is JsonValue value && value.TryGetValue<string>(out string? candidate)
                    && string.Equals(candidate?.Trim(), codigo.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            }
        }
        return false;
    }

    public async Task<IReadOnlyList<FormulaBindingDto>> ListarFormulaBindingsPorVersionFormularioAsync(long versionFormularioId)
    {
        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();
        const string sql = @"SELECT u.FUS_VERSION_FORMULARIO_ID,u.FUS_CAMPO_CLAVE,u.FUS_FORMULA_VERSION_ID,
                                    f.FOR_CODIGO,v.FOV_VERSION,v.FOV_EXPRESION,v.FOV_TIPO_RESULTADO,
                                    v.FOV_ESTADO,f.FOR_ESTADO,v.FOV_HASH
                               FROM RL_MR_FORMULA_USOS u
                               JOIN RL_MR_FORMULA_VERSIONES v ON v.FOV_ID=u.FUS_FORMULA_VERSION_ID
                               JOIN RL_MR_FORMULAS f ON f.FOR_ID=v.FOV_FORMULA_ID
                              WHERE u.FUS_VERSION_FORMULARIO_ID=:versionId
                              ORDER BY u.FUS_CAMPO_CLAVE";
        await using var command = Command(sql, connection);
        command.Parameters.Add(P("versionId", versionFormularioId));
        var bindings = new List<FormulaBindingDto>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            bindings.Add(new FormulaBindingDto
            {
                VersionFormularioId = reader.GetInt64(0), CampoClave = reader.GetString(1), FormulaVersionId = reader.GetInt64(2),
                FormulaCodigo = reader.GetString(3), FormulaVersion = reader.GetInt32(4), Expresion = reader.GetString(5),
                TipoResultado = reader.GetString(6), EstadoVersion = reader.GetString(7), EstadoFormula = reader.GetString(8), Hash = reader.GetString(9)
            });
        return bindings;
    }

    public async Task<CalculationConfigurationSnapshotDto> ObtenerSnapshotRuntimeAsync()
    {
        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();

        var functions = new List<FuncionDto>();
        await using (var command = Command("SELECT FUN_ID,FUN_CODIGO,FUN_NOMBRE,FUN_DESCRIPCION,FUN_CATEGORIA,FUN_ESTADO,FUN_VERSION_ROW FROM RL_MR_FUNCIONES WHERE FUN_ESTADO='ACTIVE' ORDER BY FUN_CODIGO", connection))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) functions.Add(new FuncionDto { Id=reader.GetInt64(0), Codigo=reader.GetString(1), Nombre=reader.GetString(2), Descripcion=NullString(reader,3), Categoria=reader.GetString(4), Estado=reader.GetString(5), VersionRow=reader.GetInt32(6) });

        var functionVersions = new List<FuncionVersionDto>();
        await using (var command = Command("SELECT v.FUV_ID,v.FUV_FUNCION_ID,v.FUV_VERSION,v.FUV_TIPO,v.FUV_TIPO_RESULTADO,v.FUV_SIGNATURE_JSON,v.FUV_DEFINICION_DSL,v.FUV_HANDLER_KEY,v.FUV_MIN_ARITY,v.FUV_MAX_ARITY,v.FUV_ESTADO,v.FUV_HASH,v.FUV_VERSION_ROW FROM RL_MR_FUNCION_VERSIONES v JOIN RL_MR_FUNCIONES f ON f.FUN_ID=v.FUV_FUNCION_ID WHERE f.FUN_ESTADO='ACTIVE' ORDER BY f.FUN_CODIGO,v.FUV_VERSION", connection))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) functionVersions.Add(ReadFunctionVersion(reader));

        var functionArguments = new List<FuncionArgumentoDto>();
        await using (var command = Command("SELECT a.FUA_ID,a.FUA_FUNCION_VERSION_ID,a.FUA_POSICION,a.FUA_CODIGO,a.FUA_NOMBRE,a.FUA_TIPO,a.FUA_REQUERIDO,a.FUA_VARIADIC,a.FUA_DEFAULT_JSON,a.FUA_DESCRIPCION FROM RL_MR_FUNCION_ARGUMENTOS a JOIN RL_MR_FUNCION_VERSIONES v ON v.FUV_ID=a.FUA_FUNCION_VERSION_ID JOIN RL_MR_FUNCIONES f ON f.FUN_ID=v.FUV_FUNCION_ID WHERE f.FUN_ESTADO='ACTIVE' ORDER BY a.FUA_FUNCION_VERSION_ID,a.FUA_POSICION", connection))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) functionArguments.Add(new FuncionArgumentoDto { Id=reader.GetInt64(0), FuncionVersionId=reader.GetInt64(1), Posicion=reader.GetInt32(2), Codigo=reader.GetString(3), Nombre=reader.GetString(4), Tipo=reader.GetString(5), Requerido=reader.GetInt32(6)==1, Variadic=reader.GetInt32(7)==1, ValorDefaultJson=NullString(reader,8), Descripcion=NullString(reader,9) });

        var parameters = new List<ParametroDto>();
        await using (var command = Command("SELECT PAC_ID,PAC_CODIGO,PAC_NOMBRE,PAC_DESCRIPCION,PAC_TIPO,PAC_ESTADO,PAC_VERSION_ROW FROM RL_MR_PARAMETROS_CALCULO WHERE PAC_ESTADO='ACTIVE' ORDER BY PAC_CODIGO", connection))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) parameters.Add(new ParametroDto { Id=reader.GetInt64(0), Codigo=reader.GetString(1), Nombre=reader.GetString(2), Descripcion=NullString(reader,3), Tipo=reader.GetString(4), Estado=reader.GetString(5), VersionRow=reader.GetInt32(6) });

        var parameterVersions = new List<ParametroVersionDto>();
        await using (var command = Command("SELECT v.PAV_ID,v.PAV_PARAMETRO_ID,v.PAV_VERSION,v.PAV_TIPO,v.PAV_VALOR_ENTERO,v.PAV_VALOR_DECIMAL,v.PAV_VALOR_BOOLEANO,v.PAV_VALOR_TEXTO,v.PAV_VALOR_FECHA,v.PAV_ESTADO,v.PAV_HASH,v.PAV_VERSION_ROW FROM RL_MR_PARAMETRO_VERSIONES v JOIN RL_MR_PARAMETROS_CALCULO p ON p.PAC_ID=v.PAV_PARAMETRO_ID WHERE p.PAC_ESTADO='ACTIVE' ORDER BY p.PAC_CODIGO,v.PAV_VERSION", connection))
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync()) parameterVersions.Add(new ParametroVersionDto { Id=reader.GetInt64(0), ParametroId=reader.GetInt64(1), Version=reader.GetInt32(2), Tipo=reader.GetString(3), ValorEntero=NullableInt(reader,4), ValorDecimal=NullableDecimal(reader,5), ValorBooleano=NullableBool(reader,6), ValorTexto=NullString(reader,7), ValorFecha=NullableDate(reader,8), Estado=reader.GetString(9), Hash=reader.GetString(10), VersionRow=reader.GetInt32(11) });

        return new CalculationConfigurationSnapshotDto { Funciones=functions, VersionesFuncion=functionVersions, ArgumentosFuncion=functionArguments, Parametros=parameters, VersionesParametro=parameterVersions };
    }

    public async Task<bool> CambiarEstadoFormulaAsync(long formulaId, string estado, int versionRow, long usuarioId, string? ip, bool esAdministrador)
    {
        return await CambiarEstadoMaestroAsync("RL_MR_FORMULAS", "FOR_ID", "FOR_ESTADO", "FOR_VERSION_ROW", "RL_MR_FORMULA_VERSIONES", "FOV_FORMULA_ID", "FOV_ESTADO", formulaId, estado, versionRow, usuarioId, ip, esAdministrador);
    }

    public async Task<IReadOnlyList<FuncionDto>> ListarFuncionesAsync(bool incluirInactivas)
    {
        await using var c=_db.CreateConnection();await c.OpenAsync();await using var cmd=Command("SELECT FUN_ID,FUN_CODIGO,FUN_NOMBRE,FUN_DESCRIPCION,FUN_CATEGORIA,FUN_ESTADO,FUN_VERSION_ROW FROM RL_MR_FUNCIONES WHERE (:p_incluir_inactivas=1 OR FUN_ESTADO='ACTIVE') ORDER BY FUN_CODIGO",c);cmd.Parameters.Add(new OracleParameter("p_incluir_inactivas",incluirInactivas?1:0));var x=new List<FuncionDto>();await using var r=await cmd.ExecuteReaderAsync();while(await r.ReadAsync())x.Add(new FuncionDto{Id=r.GetInt64(0),Codigo=r.GetString(1),Nombre=r.GetString(2),Descripcion=NullString(r,3),Categoria=r.GetString(4),Estado=r.GetString(5),VersionRow=r.GetInt32(6)});return x;
    }

    public async Task<FuncionDto?> ObtenerFuncionAsync(long id)
    {
        await using var c=_db.CreateConnection();await c.OpenAsync();await using var cmd=Command("SELECT FUN_ID,FUN_CODIGO,FUN_NOMBRE,FUN_DESCRIPCION,FUN_CATEGORIA,FUN_ESTADO,FUN_VERSION_ROW FROM RL_MR_FUNCIONES WHERE FUN_ID=:id",c);cmd.Parameters.Add(new OracleParameter("id",id));await using var r=await cmd.ExecuteReaderAsync();return await r.ReadAsync()?new FuncionDto{Id=r.GetInt64(0),Codigo=r.GetString(1),Nombre=r.GetString(2),Descripcion=NullString(r,3),Categoria=r.GetString(4),Estado=r.GetString(5),VersionRow=r.GetInt32(6)}:null;
    }

    public async Task<long> CrearFuncionAsync(CrearFuncionDto dto,long usuarioId,string? ip)
    {
        var validated=CalculoConfiguracionValidation.ValidateFunctionVersion(dto.VersionInicial);await using var c=_db.CreateConnection();await c.OpenAsync();await using var tx=c.BeginTransaction();try{long id=await Next(c,tx,"SEQ_RL_MR_FUNCIONES");await Execute(c,tx,"INSERT INTO RL_MR_FUNCIONES(FUN_ID,FUN_CODIGO,FUN_NOMBRE,FUN_DESCRIPCION,FUN_CATEGORIA,FUN_ESTADO,FUN_FECHA_CREACION,FUN_USR_CREACION,FUN_VERSION_ROW) VALUES(:id,:code,:name,:description,:category,'ACTIVE',SYSDATE,:userId,1)",P("id",id),P("code",dto.Codigo),P("name",dto.Nombre),P("description",(object?)dto.Descripcion??DBNull.Value),P("category",dto.Categoria),P("userId",usuarioId));long versionId=await Next(c,tx,"SEQ_RL_MR_FUNCION_VERSIONES");await InsertFunctionVersion(c,tx,id,1,dto.VersionInicial,validated,versionId,usuarioId);await _auditoria.RegistrarAsync(c,tx,"RL_MR_FUNCIONES",id.ToString(),"INSERT",null,AuditJson(dto.Codigo,1,"DRAFT"),usuarioId,null,ip,Modulo);await tx.CommitAsync();return id;}catch{await tx.RollbackAsync();throw;}
    }

    public async Task<long> CrearFuncionVersionAsync(long funcionId,CrearFuncionVersionDto dto,long usuarioId,string? ip)
    {
        var validated=CalculoConfiguracionValidation.ValidateFunctionVersion(dto);await using var c=_db.CreateConnection();await c.OpenAsync();await using var tx=c.BeginTransaction();try{await Lock(c,tx,"SELECT FUN_ID FROM RL_MR_FUNCIONES WHERE FUN_ID=:id AND FUN_ESTADO='ACTIVE' FOR UPDATE",funcionId);(long? pendingId,string? pendingState)=await PendingVersion(c,tx,"RL_MR_FUNCION_VERSIONES","FUV_ID","FUV_FUNCION_ID","FUV_ESTADO",funcionId);if(pendingState is not null){if(pendingState.Equals("DRAFT",StringComparison.OrdinalIgnoreCase)){if(!await FunctionDraftMatches(c,tx,pendingId!.Value,dto,validated))throw new CalculoConfiguracionConflictException("Ya existe un borrador de función con un contenido diferente; recupérelo antes de reintentar.");await tx.CommitAsync();return pendingId.Value;}throw new InvalidOperationException("La función tiene una versión en revisión; debe continuar ese ciclo antes de crear otro borrador.");}int next=await NextVersion(c,tx,"FUV_VERSION","FUV_FUNCION_ID","RL_MR_FUNCION_VERSIONES",funcionId);long id=await Next(c,tx,"SEQ_RL_MR_FUNCION_VERSIONES");await InsertFunctionVersion(c,tx,funcionId,next,dto,validated,id,usuarioId);await _auditoria.RegistrarAsync(c,tx,"RL_MR_FUNCION_VERSIONES",id.ToString(),"INSERT",null,AuditJson(funcionId,next,"DRAFT"),usuarioId,null,ip,Modulo);await tx.CommitAsync();return id;}catch{await tx.RollbackAsync();throw;}
    }

    public async Task<bool> ActualizarFuncionBorradorAsync(long versionId, ActualizarFuncionBorradorDto dto, long usuarioId, string? ip)
    {
        var normalized = CalculoConfiguracionValidation.ValidateFunctionVersion(dto);
        await using var c = _db.CreateConnection(); await c.OpenAsync(); await using var tx = c.BeginTransaction();
        try
        {
            VersionMasterLock? master = await LockVersionMasterAsync(c, tx, VersionResource.Function, versionId);
            if (master is null || master.State == "RETIRED") { await tx.RollbackAsync(); return false; }
            const string update = "UPDATE RL_MR_FUNCION_VERSIONES SET FUV_TIPO=:type,FUV_TIPO_RESULTADO=:resultType,FUV_SIGNATURE_JSON=:signature,FUV_DEFINICION_DSL=:dsl,FUV_HANDLER_KEY=:handler,FUV_MIN_ARITY=:minArity,FUV_MAX_ARITY=:maxArity,FUV_HASH=:hash,FUV_VERSION_ROW=FUV_VERSION_ROW+1 WHERE FUV_ID=:id AND FUV_ESTADO='DRAFT' AND FUV_VERSION_ROW=:p_version_row";
            string hash = CalculoConfiguracionValidation.Hash(string.Join("|", normalized.Tipo, dto.TipoResultado.Trim().ToUpperInvariant(), normalized.Handler, normalized.Dsl, normalized.Signature));
            int n = await Execute(c, tx, update, P("type", normalized.Tipo), P("resultType", dto.TipoResultado.Trim().ToUpperInvariant()), PClob("signature", normalized.Signature), PClob("dsl", (object?)normalized.Dsl ?? DBNull.Value), P("handler", (object?)normalized.Handler ?? DBNull.Value), P("minArity", dto.MinArity), P("maxArity", (object?)dto.MaxArity ?? DBNull.Value), P("hash", hash), P("id", versionId), P("p_version_row", dto.VersionRow));
            if (n != 1) { await tx.RollbackAsync(); return false; }
            await Execute(c, tx, "DELETE FROM RL_MR_FUNCION_ARGUMENTOS WHERE FUA_FUNCION_VERSION_ID=:id", P("id", versionId));
            foreach (var arg in dto.Argumentos)
            {
                long argId = await Next(c, tx, "SEQ_RL_MR_FUNCION_ARGUMENTOS");
                await Execute(c, tx, "INSERT INTO RL_MR_FUNCION_ARGUMENTOS(FUA_ID,FUA_FUNCION_VERSION_ID,FUA_POSICION,FUA_CODIGO,FUA_NOMBRE,FUA_TIPO,FUA_REQUERIDO,FUA_VARIADIC,FUA_DEFAULT_JSON,FUA_DESCRIPCION) VALUES(:id,:versionId,:position,:code,:name,:type,:required,:variadic,:defaultJson,:description)",
                    P("id", argId), P("versionId", versionId), P("position", arg.Posicion), P("code", arg.Codigo.Trim().ToUpperInvariant()), P("name", arg.Nombre), P("type", arg.Tipo.Trim().ToUpperInvariant()), P("required", arg.Requerido ? 1 : 0), P("variadic", arg.Variadic ? 1 : 0), PClob("defaultJson", (object?)arg.ValorDefaultJson ?? DBNull.Value), P("description", (object?)arg.Descripcion ?? DBNull.Value));
            }
            await _auditoria.RegistrarAsync(c, tx, "RL_MR_FUNCION_VERSIONES", versionId.ToString(), "UPDATE", null, AuditJson(versionId, dto.VersionRow + 1, "DRAFT"), usuarioId, null, ip, Modulo);
            await tx.CommitAsync(); return true;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<bool> ActualizarFuncionMetadataAsync(long functionId, ActualizarFuncionMetadataDto dto, long usuarioId, string? ip)
    {
        await using var c = _db.CreateConnection(); await c.OpenAsync(); await using var tx = c.BeginTransaction();
        try
        {
            string codigo; string nombreAnterior; string? descripcionAnterior; string currentState; int row;
            await using (var read = Command("SELECT FUN_CODIGO,FUN_NOMBRE,FUN_DESCRIPCION,FUN_ESTADO,FUN_VERSION_ROW FROM RL_MR_FUNCIONES WHERE FUN_ID=:id FOR UPDATE", c, tx))
            {
                read.Parameters.Add(P("id", functionId)); await using var r = await read.ExecuteReaderAsync();
                if (!await r.ReadAsync()) { await tx.RollbackAsync(); return false; }
                codigo = r.GetString(0); nombreAnterior = r.GetString(1); descripcionAnterior = NullString(r, 2); currentState = r.GetString(3); row = r.GetInt32(4);
            }
            if (row != dto.VersionRow || currentState.Equals("RETIRED", StringComparison.OrdinalIgnoreCase)) { await tx.RollbackAsync(); return false; }
            if (string.IsNullOrWhiteSpace(nombreAnterior)) { await tx.RollbackAsync(); return false; }
            int changed = await Execute(c, tx, "UPDATE RL_MR_FUNCIONES SET FUN_NOMBRE=:name,FUN_DESCRIPCION=:description,FUN_VERSION_ROW=FUN_VERSION_ROW+1 WHERE FUN_ID=:id AND FUN_VERSION_ROW=:p_version_row",
                P("name", dto.Nombre), P("description", (object?)dto.Descripcion ?? DBNull.Value), P("id", functionId), P("p_version_row", dto.VersionRow));
            if (changed != 1) { await tx.RollbackAsync(); return false; }
            await _auditoria.RegistrarAsync(c, tx, "RL_MR_FUNCIONES", functionId.ToString(), "UPDATE",
                AuditFormulaMetadataJson(codigo, nombreAnterior, descripcionAnterior, row),
                AuditFormulaMetadataJson(codigo, dto.Nombre, dto.Descripcion, row + 1), usuarioId, null, ip, Modulo);
            await tx.CommitAsync(); return true;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<bool> CambiarEstadoFuncionAsync(long functionId, string estado, int versionRow, long usuarioId, string? ip, bool esAdministrador)
    {
        return await CambiarEstadoMaestroAsync("RL_MR_FUNCIONES", "FUN_ID", "FUN_ESTADO", "FUN_VERSION_ROW", "RL_MR_FUNCION_VERSIONES", "FUV_FUNCION_ID", "FUV_ESTADO", functionId, estado, versionRow, usuarioId, ip, esAdministrador);
    }

    public async Task<bool> CambiarEstadoFormulaVersionAsync(long versionId,CambiarEstadoConfiguracionDto dto,long usuarioId,string? ip)=>await ChangeVersionState(VersionResource.Formula,versionId,dto,usuarioId,ip);
    public async Task<bool> DescartarFormulaVersionAsync(long versionId,CambiarEstadoConfiguracionDto dto,long usuarioId,string? ip)=>await DiscardVersionState(VersionResource.Formula,versionId,dto,usuarioId,ip);
    public async Task<bool> EliminarFormulaVersionAsync(long versionId,EliminarBorradorConfiguracionDto dto,long usuarioId,string? ip)=>await DeleteDraftVersionState(VersionResource.Formula,versionId,dto,usuarioId,ip);
    public async Task<bool> CambiarEstadoFuncionVersionAsync(long versionId,CambiarEstadoConfiguracionDto dto,long usuarioId,string? ip)=>await ChangeVersionState(VersionResource.Function,versionId,dto,usuarioId,ip);
    public async Task<bool> DescartarFuncionVersionAsync(long versionId,CambiarEstadoConfiguracionDto dto,long usuarioId,string? ip)=>await DiscardVersionState(VersionResource.Function,versionId,dto,usuarioId,ip);
    public async Task<bool> EliminarFuncionVersionAsync(long versionId,EliminarBorradorConfiguracionDto dto,long usuarioId,string? ip)=>await DeleteDraftVersionState(VersionResource.Function,versionId,dto,usuarioId,ip);

    public async Task<IReadOnlyList<FuncionVersionDto>> ListarFuncionVersionesAsync(long funcionId)
    {
        await using var c=_db.CreateConnection();await c.OpenAsync();await using var cmd=Command("SELECT FUV_ID,FUV_FUNCION_ID,FUV_VERSION,FUV_TIPO,FUV_TIPO_RESULTADO,FUV_SIGNATURE_JSON,FUV_DEFINICION_DSL,FUV_HANDLER_KEY,FUV_MIN_ARITY,FUV_MAX_ARITY,FUV_ESTADO,FUV_HASH,FUV_VERSION_ROW FROM RL_MR_FUNCION_VERSIONES WHERE FUV_FUNCION_ID=:id ORDER BY FUV_VERSION DESC",c);cmd.Parameters.Add(new OracleParameter("id",funcionId));var x=new List<FuncionVersionDto>();await using var r=await cmd.ExecuteReaderAsync();while(await r.ReadAsync())x.Add(ReadFunctionVersion(r));return x;
    }

    public async Task<IReadOnlyList<FuncionArgumentoDto>> ListarFuncionArgumentosAsync(long versionId)
    {
        await using var c=_db.CreateConnection();await c.OpenAsync();await using var cmd=Command("SELECT FUA_ID,FUA_FUNCION_VERSION_ID,FUA_POSICION,FUA_CODIGO,FUA_NOMBRE,FUA_TIPO,FUA_REQUERIDO,FUA_VARIADIC,FUA_DEFAULT_JSON,FUA_DESCRIPCION FROM RL_MR_FUNCION_ARGUMENTOS WHERE FUA_FUNCION_VERSION_ID=:id ORDER BY FUA_POSICION",c);cmd.Parameters.Add(new OracleParameter("id",versionId));var x=new List<FuncionArgumentoDto>();await using var r=await cmd.ExecuteReaderAsync();while(await r.ReadAsync())x.Add(new FuncionArgumentoDto{Id=r.GetInt64(0),FuncionVersionId=r.GetInt64(1),Posicion=r.GetInt32(2),Codigo=r.GetString(3),Nombre=r.GetString(4),Tipo=r.GetString(5),Requerido=r.GetInt32(6)==1,Variadic=r.GetInt32(7)==1,ValorDefaultJson=NullString(r,8),Descripcion=NullString(r,9)});return x;
    }

    public async Task<IReadOnlyList<ParametroDto>> ListarParametrosAsync(bool incluirInactivas)
    {
        await using var c=_db.CreateConnection();await c.OpenAsync();await using var cmd=Command("SELECT PAC_ID,PAC_CODIGO,PAC_NOMBRE,PAC_DESCRIPCION,PAC_TIPO,PAC_ESTADO,PAC_VERSION_ROW FROM RL_MR_PARAMETROS_CALCULO WHERE (:p_incluir_inactivas=1 OR PAC_ESTADO='ACTIVE') ORDER BY PAC_CODIGO",c);cmd.Parameters.Add(new OracleParameter("p_incluir_inactivas",incluirInactivas?1:0));var x=new List<ParametroDto>();await using var r=await cmd.ExecuteReaderAsync();while(await r.ReadAsync())x.Add(new ParametroDto{Id=r.GetInt64(0),Codigo=r.GetString(1),Nombre=r.GetString(2),Descripcion=NullString(r,3),Tipo=r.GetString(4),Estado=r.GetString(5),VersionRow=r.GetInt32(6)});return x;
    }

    public async Task<ParametroDto?> ObtenerParametroAsync(long id)
    {
        await using var c=_db.CreateConnection();await c.OpenAsync();await using var cmd=Command("SELECT PAC_ID,PAC_CODIGO,PAC_NOMBRE,PAC_DESCRIPCION,PAC_TIPO,PAC_ESTADO,PAC_VERSION_ROW FROM RL_MR_PARAMETROS_CALCULO WHERE PAC_ID=:id",c);cmd.Parameters.Add(new OracleParameter("id",id));await using var r=await cmd.ExecuteReaderAsync();return await r.ReadAsync()?new ParametroDto{Id=r.GetInt64(0),Codigo=r.GetString(1),Nombre=r.GetString(2),Descripcion=NullString(r,3),Tipo=r.GetString(4),Estado=r.GetString(5),VersionRow=r.GetInt32(6)}:null;
    }

    public async Task<long> CrearParametroAsync(CrearParametroDto dto,long usuarioId,string? ip)
    {
        string type=CalculoConfiguracionValidation.ValidateParameterVersion(dto.VersionInicial);await using var c=_db.CreateConnection();await c.OpenAsync();await using var tx=c.BeginTransaction();try{long id=await Next(c,tx,"SEQ_RL_MR_PARAMETROS");await Execute(c,tx,"INSERT INTO RL_MR_PARAMETROS_CALCULO(PAC_ID,PAC_CODIGO,PAC_NOMBRE,PAC_DESCRIPCION,PAC_TIPO,PAC_ESTADO,PAC_FECHA_CREACION,PAC_USR_CREACION,PAC_VERSION_ROW) VALUES(:id,:code,:name,:description,:type,'ACTIVE',SYSDATE,:userId,1)",P("id",id),P("code",dto.Codigo),P("name",dto.Nombre),P("description",(object?)dto.Descripcion??DBNull.Value),P("type",type),P("userId",usuarioId));long versionId=await Next(c,tx,"SEQ_RL_MR_PARAMETRO_VERSIONES");await InsertParameterVersion(c,tx,id,1,dto.VersionInicial,type,versionId,usuarioId);await _auditoria.RegistrarAsync(c,tx,"RL_MR_PARAMETROS_CALCULO",id.ToString(),"INSERT",null,AuditJson(dto.Codigo,1,"DRAFT"),usuarioId,null,ip,Modulo);await tx.CommitAsync();return id;}catch{await tx.RollbackAsync();throw;}
    }

    public async Task<long> CrearParametroVersionAsync(long parametroId,CrearParametroVersionDto dto,long usuarioId,string? ip)
    {
        string type=CalculoConfiguracionValidation.ValidateParameterVersion(dto);await using var c=_db.CreateConnection();await c.OpenAsync();await using var tx=c.BeginTransaction();try{await Lock(c,tx,"SELECT PAC_ID FROM RL_MR_PARAMETROS_CALCULO WHERE PAC_ID=:id AND PAC_ESTADO='ACTIVE' FOR UPDATE",parametroId);(long? pendingId,string? pendingState)=await PendingVersion(c,tx,"RL_MR_PARAMETRO_VERSIONES","PAV_ID","PAV_PARAMETRO_ID","PAV_ESTADO",parametroId);if(pendingState is not null){if(pendingState.Equals("DRAFT",StringComparison.OrdinalIgnoreCase)){if(!await ParameterDraftMatches(c,tx,pendingId!.Value,dto,type))throw new CalculoConfiguracionConflictException("Ya existe un borrador de parámetro con un contenido diferente; recupérelo antes de reintentar.");await tx.CommitAsync();return pendingId.Value;}throw new InvalidOperationException("El parámetro tiene una versión en revisión; debe continuar ese ciclo antes de crear otro borrador.");}int next=await NextVersion(c,tx,"PAV_VERSION","PAV_PARAMETRO_ID","RL_MR_PARAMETRO_VERSIONES",parametroId);long id=await Next(c,tx,"SEQ_RL_MR_PARAMETRO_VERSIONES");await InsertParameterVersion(c,tx,parametroId,next,dto,type,id,usuarioId);await _auditoria.RegistrarAsync(c,tx,"RL_MR_PARAMETRO_VERSIONES",id.ToString(),"INSERT",null,AuditJson(parametroId,next,"DRAFT"),usuarioId,null,ip,Modulo);await tx.CommitAsync();return id;}catch{await tx.RollbackAsync();throw;}
    }

    public async Task<bool> ActualizarParametroBorradorAsync(long versionId, ActualizarParametroBorradorDto dto, long usuarioId, string? ip)
    {
        string type = CalculoConfiguracionValidation.ValidateParameterVersion(dto);
        await using var c = _db.CreateConnection(); await c.OpenAsync(); await using var tx = c.BeginTransaction();
        try
        {
            VersionMasterLock? master = await LockVersionMasterAsync(c, tx, VersionResource.Parameter, versionId);
            if (master is null || master.State == "RETIRED") { await tx.RollbackAsync(); return false; }
            string hash = CalculoConfiguracionValidation.ComputeParameterHash(type, dto.ValorEntero, dto.ValorDecimal, dto.ValorBooleano, dto.ValorTexto, dto.ValorFecha);
            const string sql = "UPDATE RL_MR_PARAMETRO_VERSIONES SET PAV_TIPO=:type,PAV_VALOR_ENTERO=:integerValue,PAV_VALOR_DECIMAL=:decimalValue,PAV_VALOR_BOOLEANO=:booleanValue,PAV_VALOR_TEXTO=:textValue,PAV_VALOR_FECHA=:dateValue,PAV_HASH=:hash,PAV_VERSION_ROW=PAV_VERSION_ROW+1 WHERE PAV_ID=:id AND PAV_ESTADO='DRAFT' AND PAV_VERSION_ROW=:p_version_row";
            int n = await Execute(c, tx, sql, P("type", type), P("integerValue", (object?)dto.ValorEntero ?? DBNull.Value), P("decimalValue", (object?)dto.ValorDecimal ?? DBNull.Value), P("booleanValue", dto.ValorBooleano.HasValue ? (dto.ValorBooleano.Value ? 1 : 0) : (object)DBNull.Value), P("textValue", (object?)dto.ValorTexto ?? DBNull.Value), P("dateValue", (object?)dto.ValorFecha ?? DBNull.Value), P("hash", hash), P("id", versionId), P("p_version_row", dto.VersionRow));
            if (n != 1) { await tx.RollbackAsync(); return false; }
            await _auditoria.RegistrarAsync(c, tx, "RL_MR_PARAMETRO_VERSIONES", versionId.ToString(), "UPDATE", null, AuditJson(versionId, dto.VersionRow + 1, "DRAFT"), usuarioId, null, ip, Modulo);
            await tx.CommitAsync(); return true;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<bool> ActualizarParametroMetadataAsync(long parameterId, ActualizarParametroMetadataDto dto, long usuarioId, string? ip)
    {
        await using var c = _db.CreateConnection(); await c.OpenAsync(); await using var tx = c.BeginTransaction();
        try
        {
            string codigo; string nombreAnterior; string? descripcionAnterior; string currentState; int row;
            await using (var read = Command("SELECT PAC_CODIGO,PAC_NOMBRE,PAC_DESCRIPCION,PAC_ESTADO,PAC_VERSION_ROW FROM RL_MR_PARAMETROS_CALCULO WHERE PAC_ID=:id FOR UPDATE", c, tx))
            {
                read.Parameters.Add(P("id", parameterId)); await using var r = await read.ExecuteReaderAsync();
                if (!await r.ReadAsync()) { await tx.RollbackAsync(); return false; }
                codigo = r.GetString(0); nombreAnterior = r.GetString(1); descripcionAnterior = NullString(r, 2); currentState = r.GetString(3); row = r.GetInt32(4);
            }
            if (row != dto.VersionRow || currentState.Equals("RETIRED", StringComparison.OrdinalIgnoreCase)) { await tx.RollbackAsync(); return false; }
            int changed = await Execute(c, tx, "UPDATE RL_MR_PARAMETROS_CALCULO SET PAC_NOMBRE=:name,PAC_DESCRIPCION=:description,PAC_VERSION_ROW=PAC_VERSION_ROW+1 WHERE PAC_ID=:id AND PAC_VERSION_ROW=:p_version_row",
                P("name", dto.Nombre), P("description", (object?)dto.Descripcion ?? DBNull.Value), P("id", parameterId), P("p_version_row", dto.VersionRow));
            if (changed != 1) { await tx.RollbackAsync(); return false; }
            await _auditoria.RegistrarAsync(c, tx, "RL_MR_PARAMETROS_CALCULO", parameterId.ToString(), "UPDATE",
                AuditFormulaMetadataJson(codigo, nombreAnterior, descripcionAnterior, row),
                AuditFormulaMetadataJson(codigo, dto.Nombre, dto.Descripcion, row + 1), usuarioId, null, ip, Modulo);
            await tx.CommitAsync(); return true;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<bool> CambiarEstadoParametroAsync(long parameterId, string estado, int versionRow, long usuarioId, string? ip, bool esAdministrador)
    {
        return await CambiarEstadoMaestroAsync("RL_MR_PARAMETROS_CALCULO", "PAC_ID", "PAC_ESTADO", "PAC_VERSION_ROW", "RL_MR_PARAMETRO_VERSIONES", "PAV_PARAMETRO_ID", "PAV_ESTADO", parameterId, estado, versionRow, usuarioId, ip, esAdministrador);
    }

    private async Task<bool> CambiarEstadoMaestroAsync(string table, string idColumn, string stateColumn, string rowColumn,
        string versionTable, string versionMasterColumn, string versionStateColumn,
        long id, string state, int versionRow, long usuarioId, string? ip, bool esAdministrador)
    {
        string dependencyType = table == "RL_MR_FUNCIONES" ? "FUNCTION" : "PARAMETER";
        string versionIdColumn = table == "RL_MR_FUNCIONES" ? "FUV_ID" : table == "RL_MR_PARAMETROS_CALCULO" ? "PAV_ID" : "FOV_ID";
        string masterForeignKey = table == "RL_MR_FUNCIONES" ? "FUV_FUNCION_ID" : table == "RL_MR_PARAMETROS_CALCULO" ? "PAV_PARAMETRO_ID" : "FOV_FORMULA_ID";
        await using var c = _db.CreateConnection(); await c.OpenAsync(); await using var tx = c.BeginTransaction();
        try
        {
            string previousState;
            await using (var lockCommand = Command($"SELECT {stateColumn} FROM {table} WHERE {idColumn}=:id AND {rowColumn}=:p_version_row FOR UPDATE", c, tx))
            {
                lockCommand.Parameters.Add(P("id", id)); lockCommand.Parameters.Add(P("p_version_row", versionRow));
                await using var locked = await lockCommand.ExecuteReaderAsync();
                if (!await locked.ReadAsync())
                { await tx.RollbackAsync(); return false; }
                previousState = locked.GetString(0).Trim().ToUpperInvariant();
            }
            state = state.Trim().ToUpperInvariant();
            bool validTransition = previousState == state
                || previousState switch
                {
                    "ACTIVE" => state is "INACTIVE" or "RETIRED",
                    "INACTIVE" => state is "ACTIVE" or "RETIRED",
                    "RETIRED" => false,
                    _ => false
                };
            if (!validTransition || previousState == state) { await tx.RollbackAsync(); return false; }
            if (state == "ACTIVE" && previousState == "INACTIVE" && !esAdministrador)
            {
                string publishedSql = $"SELECT COUNT(*) FROM {versionTable} WHERE {versionMasterColumn}=:id AND {versionStateColumn}='PUBLISHED'";
                await using var published = Command(publishedSql, c, tx);
                published.Parameters.Add(P("id", id));
                if (Convert.ToInt64(await published.ExecuteScalarAsync(), CultureInfo.InvariantCulture) > 0)
                    throw new CalculoConfiguracionAuthorizationException("La reactivación expondría versiones publicadas y requiere rol ADMINISTRADOR.");
            }
            if (!state.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
            {
                string usageSql = table == "RL_MR_FORMULAS"
                    ? "SELECT COUNT(*) FROM RL_MR_FORMULA_USOS u JOIN RL_MR_FORMULA_VERSIONES v ON v.FOV_ID=u.FUS_FORMULA_VERSION_ID WHERE v.FOV_FORMULA_ID=:id"
                    : $"SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACION_DEPS d JOIN {versionTable} v ON v.{versionIdColumn}=d.RCD_VERSION_ID WHERE d.RCD_TIPO=:kind AND v.{masterForeignKey}=:id";
                await using var usage = Command(usageSql, c, tx);
                if (table != "RL_MR_FORMULAS") usage.Parameters.Add(P("kind", dependencyType));
                usage.Parameters.Add(P("id", id));
                if (Convert.ToInt64(await usage.ExecuteScalarAsync(), CultureInfo.InvariantCulture) > 0)
                    throw new InvalidOperationException("No se puede desactivar o retirar un recurso con dependencias publicadas vigentes; publique una sustitución compatible primero.");
            }
            int changed = await Execute(c, tx, $"UPDATE {table} SET {stateColumn}=:state,{rowColumn}={rowColumn}+1 WHERE {idColumn}=:id AND {rowColumn}=:p_version_row",
                P("state", state), P("id", id), P("p_version_row", versionRow));
            if (changed != 1) { await tx.RollbackAsync(); return false; }
            await _auditoria.RegistrarAsync(c, tx, table, id.ToString(), "UPDATE", AuditJson(id, versionRow, previousState), AuditJson(id, versionRow + 1, state), usuarioId, null, ip, Modulo);
            await tx.CommitAsync(); return true;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<bool> CambiarEstadoParametroVersionAsync(long versionId,CambiarEstadoConfiguracionDto dto,long usuarioId,string? ip)=>await ChangeVersionState(VersionResource.Parameter,versionId,dto,usuarioId,ip);
    public async Task<bool> DescartarParametroVersionAsync(long versionId,CambiarEstadoConfiguracionDto dto,long usuarioId,string? ip)=>await DiscardVersionState(VersionResource.Parameter,versionId,dto,usuarioId,ip);
    public async Task<bool> EliminarParametroVersionAsync(long versionId,EliminarBorradorConfiguracionDto dto,long usuarioId,string? ip)=>await DeleteDraftVersionState(VersionResource.Parameter,versionId,dto,usuarioId,ip);

    public async Task<IReadOnlyList<ParametroVersionDto>> ListarParametroVersionesAsync(long parametroId)
    {
        await using var c=_db.CreateConnection();await c.OpenAsync();await using var cmd=Command("SELECT PAV_ID,PAV_PARAMETRO_ID,PAV_VERSION,PAV_TIPO,PAV_VALOR_ENTERO,PAV_VALOR_DECIMAL,PAV_VALOR_BOOLEANO,PAV_VALOR_TEXTO,PAV_VALOR_FECHA,PAV_ESTADO,PAV_HASH,PAV_VERSION_ROW FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_PARAMETRO_ID=:id ORDER BY PAV_VERSION DESC",c);cmd.Parameters.Add(new OracleParameter("id",parametroId));var x=new List<ParametroVersionDto>();await using var r=await cmd.ExecuteReaderAsync();while(await r.ReadAsync())x.Add(new ParametroVersionDto{Id=r.GetInt64(0),ParametroId=r.GetInt64(1),Version=r.GetInt32(2),Tipo=r.GetString(3),ValorEntero=NullableInt(r,4),ValorDecimal=NullableDecimal(r,5),ValorBooleano=NullableBool(r,6),ValorTexto=NullString(r,7),ValorFecha=NullableDate(r,8),Estado=r.GetString(9),Hash=r.GetString(10),VersionRow=r.GetInt32(11)});return x;
    }

    public async Task<PersistedResourcePublication?> ObtenerPublicacionRecursoAsync(string tipo, long versionId)
    {
        string kind = tipo.Trim().ToUpperInvariant();
        if (kind is not ("FORMULA" or "FUNCTION" or "PARAMETER") || versionId <= 0)
            throw new ArgumentException("Identidad de recurso de cálculo inválida.", nameof(tipo));

        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();
        await EnsurePublicationPinsSchemaReadyAsync(connection, null);
        return await ReadPersistedPublicationAsync(connection, null, kind, versionId);
    }

    public async Task<IReadOnlyList<DependenciaPublicadaDetalleDto>> ListarDependenciasPublicacionAsync(long publicationId)
    {
        if (publicationId <= 0) return Array.Empty<DependenciaPublicadaDetalleDto>();
        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();
        const string sql = @"SELECT d.RCD_TIPO,d.RCD_CODIGO,d.RCD_VERSION_ID,d.RCD_VERSION,d.RCD_HASH,
                                    d.RCD_REVISION_ID,d.RCD_RUNTIME_HASH,
                                    CASE d.RCD_TIPO
                                      WHEN 'FUNCTION' THEN fn.FUN_NOMBRE
                                      WHEN 'PARAMETER' THEN pa.PAC_NOMBRE
                                      WHEN 'CATALOG' THEN cat.CAT_NOMBRE
                                      ELSE NULL
                                    END AS NOMBRE_FUNCIONAL
                               FROM RL_MR_CALC_PUBLICACION_DEPS d
                               JOIN RL_MR_CALC_PUBLICACIONES p ON p.RCP_ID=d.RCD_PUBLICACION_ID
                               LEFT JOIN RL_MR_FUNCION_VERSIONES fv
                                 ON d.RCD_TIPO='FUNCTION' AND fv.FUV_ID=d.RCD_VERSION_ID
                               LEFT JOIN RL_MR_FUNCIONES fn ON fn.FUN_ID=fv.FUV_FUNCION_ID
                               LEFT JOIN RL_MR_PARAMETRO_VERSIONES pv
                                 ON d.RCD_TIPO='PARAMETER' AND pv.PAV_ID=d.RCD_VERSION_ID
                               LEFT JOIN RL_MR_PARAMETROS_CALCULO pa ON pa.PAC_ID=pv.PAV_PARAMETRO_ID
                               LEFT JOIN RL_MR_CATALOGOS cat ON d.RCD_TIPO='CATALOG' AND cat.CAT_ID=d.RCD_VERSION_ID
                              WHERE p.RCP_ID=:publicationId
                              ORDER BY d.RCD_TIPO,d.RCD_CODIGO";
        await using var command = Command(sql, connection);
        command.Parameters.Add(P("publicationId", publicationId));
        var result = new List<DependenciaPublicadaDetalleDto>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            string? name = NullString(reader, 7);
            result.Add(new DependenciaPublicadaDetalleDto
            {
                Tipo = reader.GetString(0),
                Codigo = reader.GetString(1),
                VersionId = reader.GetInt64(2),
                Version = Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture),
                Hash = reader.GetString(4),
                RevisionCatalogoId = reader.IsDBNull(5) ? null : reader.GetInt64(5),
                RuntimeHash = NullString(reader, 6),
                NombreFuncional = name,
                NombreFuente = name is null ? null : "MAESTRO_ACTUAL"
            });
        }
        return result;
    }

    public async Task<CatalogRevisionSnapshot?> ObtenerRevisionCatalogoPorIdAsync(long catalogId, long revisionId)
    {
        if (catalogId <= 0 || revisionId <= 0) return null;
        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();
        CatalogLibrarySchemaState schemaState = await CatalogWorkflowSchema.InspectAsync(connection);
        CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState);

        bool governed = schemaState == CatalogLibrarySchemaState.Governed;
        string sql = governed
            ? @"SELECT c.CAT_ID,c.CAT_CODIGO,c.CAT_ACTIVO,c.CAT_ESTADO,c.CAT_ROL_SEMANTICO,r.CREV_ID,r.CREV_VERSION,r.CREV_HASH,r.CREV_SNAPSHOT_JSON
                  FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID
                 WHERE r.CREV_ID=:revisionId AND c.CAT_ID=:catalogId"
            : @"SELECT c.CAT_ID,c.CAT_CODIGO,c.CAT_ACTIVO,'PERSISTED' AS CAT_ESTADO,CAST(NULL AS VARCHAR2(80)) AS CAT_ROL_SEMANTICO,
                       r.CREV_ID,r.CREV_VERSION,r.CREV_HASH,r.CREV_SNAPSHOT_JSON
                  FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID
                 WHERE r.CREV_ID=:revisionId AND c.CAT_ID=:catalogId";
        await using var command = Command(sql, connection);
        command.Parameters.Add(P("revisionId", revisionId));
        command.Parameters.Add(P("catalogId", catalogId));
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;

        long id = reader.GetInt64(0);
        string code = reader.GetString(1);
        int active = Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
        string state = reader.GetString(3);
        string? semanticRole = NullString(reader, 4);
        long revId = reader.GetInt64(5);
        int version = Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture);
        string hash = reader.GetString(7);
        string json = reader.GetString(8);
        await reader.CloseAsync();

        await CatalogWorkflowSchema.EnsureCatalogIdentityConsistencyAsync(connection, null, code, schemaState);
        bool superseded = governed && state.Equals("RETIRED", StringComparison.OrdinalIgnoreCase)
            && await IsSupersededCatalogAsync(connection, null, id, code, version);
        if (governed && state.Equals("RETIRED", StringComparison.OrdinalIgnoreCase))
        {
            if (!superseded)
                throw new InvalidOperationException($"El catálogo '{code}' fue retirado explícitamente o no tiene una sucesora aprobada; no puede sostener una dependencia histórica.");
        }
        if ((active != 1 && !superseded) || (governed && state.Equals("REJECTED", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"El catálogo '{code}' está inactivo o retirado y no puede sostener una dependencia publicada.");

        return ParseAndValidateCatalogRevision(id, revId, version, code, hash, json, semanticRole);
    }

    public async Task<bool> PublicarRecursoCalculoAsync(string tipo, long versionId, PublicarRecursoCalculoDto dto, long usuarioId, string? ip)
    {
        string kind = tipo.Trim().ToUpperInvariant();
        (string table,string idColumn,string stateColumn,string rowColumn,string hashColumn,string versionMasterIdColumn,string masterTable,string masterIdColumn,string masterStateColumn,string codeColumn,string versionColumn) = kind switch
        {
            "FORMULA" => ("RL_MR_FORMULA_VERSIONES","FOV_ID","FOV_ESTADO","FOV_VERSION_ROW","FOV_HASH","FOV_FORMULA_ID","RL_MR_FORMULAS","FOR_ID","FOR_ESTADO","FOR_CODIGO","FOV_VERSION"),
            "FUNCTION" => ("RL_MR_FUNCION_VERSIONES","FUV_ID","FUV_ESTADO","FUV_VERSION_ROW","FUV_HASH","FUV_FUNCION_ID","RL_MR_FUNCIONES","FUN_ID","FUN_ESTADO","FUN_CODIGO","FUV_VERSION"),
            "PARAMETER" => ("RL_MR_PARAMETRO_VERSIONES","PAV_ID","PAV_ESTADO","PAV_VERSION_ROW","PAV_HASH","PAV_PARAMETRO_ID","RL_MR_PARAMETROS_CALCULO","PAC_ID","PAC_ESTADO","PAC_CODIGO","PAV_VERSION"),
            _ => throw new ArgumentException("Tipo de recurso de cálculo no reconocido.", nameof(tipo))
        };

        IReadOnlyList<DependenciaRecursoCalculoDto> canonicalDependencies =
            CalculoConfiguracionValidation.CanonicalizePublicationDependencies(dto.Dependencias);
        string dependencyHash = CalculoConfiguracionValidation.ComputeDependenciesHash(canonicalDependencies);
        string trimmedMotivo = dto.Motivo.Trim();

        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        try
        {
            await CatalogWorkflowSchema.LockCatalogDependencyWritesAsync(connection, transaction);
            await EnsurePublicationPinsSchemaReadyAsync(connection, transaction);

            VersionResource resource = kind switch
            {
                "FORMULA" => VersionResource.Formula,
                "FUNCTION" => VersionResource.Function,
                "PARAMETER" => VersionResource.Parameter,
                _ => throw new ArgumentException("Tipo de recurso de cálculo no reconocido.", nameof(tipo))
            };
            VersionMasterLock? master = await LockVersionMasterAsync(connection, transaction, resource, versionId);
            if (master is null || master.State == "RETIRED")
                throw new InvalidOperationException("El recurso fue retirado o ya no está disponible para publicación.");

            string select = $"SELECT v.{stateColumn},v.{rowColumn},v.{hashColumn},m.{codeColumn},v.{versionColumn},m.{masterStateColumn} FROM {table} v JOIN {masterTable} m ON m.{masterIdColumn}=v.{versionMasterIdColumn} WHERE v.{idColumn}=:id FOR UPDATE";
            await using var read = Command(select, connection, transaction);
            read.Parameters.Add(P("id", versionId));
            string state, code, hash, masterState;
            int row, version;
            await using (var reader = await read.ExecuteReaderAsync())
            {
                if (!await reader.ReadAsync()) { await transaction.RollbackAsync(); return false; }
                state = reader.GetString(0); row = reader.GetInt32(1); hash = reader.GetString(2);
                code = reader.GetString(3); version = reader.GetInt32(4); masterState = reader.GetString(5);
            }
            if (!masterState.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("El recurso maestro está inactivo y no puede publicarse.");

            if (state.Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase))
            {
                bool same = await VerifyDurableExactRetryAsync(
                    connection, transaction, kind, table, versionId, code, version, row, hash,
                    dto.HashEsperado, dto.VersionRow, trimmedMotivo, canonicalDependencies, dependencyHash, usuarioId);
                await transaction.RollbackAsync();
                return same;
            }
            if (!state.Equals("APPROVED", StringComparison.OrdinalIgnoreCase) || row != dto.VersionRow
                || !hash.Equals(dto.HashEsperado, StringComparison.OrdinalIgnoreCase))
            { await transaction.RollbackAsync(); return false; }

            var requestByKey = canonicalDependencies.ToDictionary(
                item => $"{item.Tipo}|{item.Codigo}", StringComparer.Ordinal);
            var requiredTransitivePins = new Dictionary<string, DependenciaRecursoCalculoDto>(StringComparer.Ordinal);
            var frozenCatalogRevisions = new HashSet<(long CatalogId, long RevisionId)>();

            foreach (DependenciaRecursoCalculoDto dependency in canonicalDependencies.Where(item => item.Tipo is "FUNCTION" or "PARAMETER"))
            {
                await ValidatePublicationDependencyAsync(connection, transaction, dependency, allowFrozenHistoricalRevision: false);
                PersistedResourcePublication? persisted = await ReadPersistedPublicationAsync(connection, transaction, dependency.Tipo, dependency.VersionId);
                if (persisted is null)
                    throw new InvalidOperationException($"La dependencia publicada {dependency.Codigo}@{dependency.Version} carece de publicación física verificable en RL_MR_CALC_PUBLICACIONES.");
                if (!persisted.Code.Equals(dependency.Codigo, StringComparison.OrdinalIgnoreCase)
                    || persisted.Version != dependency.Version
                    || !persisted.Hash.Equals(dependency.Hash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"La publicación física de {dependency.Codigo}@{dependency.Version} no coincide con su identidad o hash.");

                IReadOnlyList<DependenciaRecursoCalculoDto> persistedDeps =
                    CalculoConfiguracionValidation.CanonicalizePublicationDependencies(persisted.Dependencies);
                if (!CalculoConfiguracionValidation.ComputeDependenciesHash(persistedDeps).Equals(persisted.DependenciesHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Los pins durables de la dependencia {dependency.Codigo}@{dependency.Version} están incompletos o alterados.");

                if (dependency.Tipo == "PARAMETER" && persistedDeps.Count != 0)
                    throw new InvalidOperationException($"El parámetro publicado {dependency.Codigo}@{dependency.Version} contiene dependencias inválidas.");

                foreach (DependenciaRecursoCalculoDto transitive in persistedDeps)
                {
                    string key = $"{transitive.Tipo}|{transitive.Codigo}";
                    if (requiredTransitivePins.TryGetValue(key, out DependenciaRecursoCalculoDto? existingPin))
                    {
                        if (!PinsEqual(existingPin, transitive))
                            throw new InvalidOperationException($"Conflicto de dependencias transitivas para {transitive.Tipo} {transitive.Codigo}: dos dependencias fijan versiones o hashes distintos.");
                    }
                    else
                    {
                        requiredTransitivePins.Add(key, transitive);
                    }

                    if (!requestByKey.TryGetValue(key, out DependenciaRecursoCalculoDto? requestedPin) || !PinsEqual(requestedPin, transitive))
                        throw new InvalidOperationException($"La solicitud debe conservar exactamente el pin transitivo durable de {transitive.Tipo} {transitive.Codigo}@{transitive.Version}.");

                    if (transitive.Tipo == "CATALOG" && transitive.RevisionCatalogoId.HasValue)
                        frozenCatalogRevisions.Add((transitive.VersionId, transitive.RevisionCatalogoId.Value));
                }
            }

            foreach (DependenciaRecursoCalculoDto dependency in canonicalDependencies.Where(item => item.Tipo == "CATALOG"))
            {
                bool allowFrozen = dependency.RevisionCatalogoId.HasValue
                    && frozenCatalogRevisions.Contains((dependency.VersionId, dependency.RevisionCatalogoId.Value));
                await ValidatePublicationDependencyAsync(connection, transaction, dependency, allowFrozenHistoricalRevision: allowFrozen);
            }

            long publicationId = await Next(connection, transaction, "SEQ_RL_MR_CALC_PUBLICACIONES");
            await Execute(connection, transaction,
                "INSERT INTO RL_MR_CALC_PUBLICACIONES(RCP_ID,RCP_RECURSO_TIPO,RCP_VERSION_ID,RCP_CODIGO,RCP_VERSION,RCP_HASH,RCP_DEPENDENCIAS_HASH,RCP_MOTIVO,RCP_USR_ID,RCP_FECHA,RCP_VERSION_ROW) VALUES(:id,:kind,:versionId,:code,:version,:hash,:dependenciesHash,:reason,:userId,SYSDATE,1)",
                P("id", publicationId), P("kind", kind), P("versionId", versionId), P("code", code.Trim().ToUpperInvariant()), P("version", version), P("hash", hash.ToLowerInvariant()), P("dependenciesHash", dependencyHash), P("reason", trimmedMotivo), P("userId", usuarioId));

            foreach (DependenciaRecursoCalculoDto dependency in canonicalDependencies)
            {
                long dependencyId = await Next(connection, transaction, "SEQ_RL_MR_CALC_PUB_DEPS");
                await Execute(connection, transaction,
                    "INSERT INTO RL_MR_CALC_PUBLICACION_DEPS(RCD_ID,RCD_PUBLICACION_ID,RCD_TIPO,RCD_CODIGO,RCD_VERSION_ID,RCD_VERSION,RCD_HASH,RCD_REVISION_ID,RCD_RUNTIME_HASH) VALUES(:id,:publicationId,:type,:code,:versionId,:version,:hash,:revisionId,:runtimeHash)",
                    P("id", dependencyId), P("publicationId", publicationId), P("type", dependency.Tipo), P("code", dependency.Codigo),
                    P("versionId", dependency.VersionId), P("version", dependency.Version), P("hash", dependency.Hash),
                    P("revisionId", (object?)dependency.RevisionCatalogoId ?? DBNull.Value), P("runtimeHash", (object?)dependency.RuntimeHash ?? DBNull.Value));
            }

            CalculoConfiguracionValidation.ValidateVersionTransition(state, "PUBLISHED");
            int changed = await Execute(connection, transaction,
                $"UPDATE {table} SET {stateColumn}='PUBLISHED',{rowColumn}={rowColumn}+1 WHERE {idColumn}=:id AND {stateColumn}='APPROVED' AND {rowColumn}=:p_version_row AND LOWER({hashColumn})=LOWER(:hash)",
                P("id", versionId), P("p_version_row", dto.VersionRow), P("hash", dto.HashEsperado));
            if (changed != 1) { await transaction.RollbackAsync(); return false; }

            await _auditoria.RegistrarAsync(
                connection,
                transaction,
                table,
                versionId.ToString(CultureInfo.InvariantCulture),
                "UPDATE",
                AuditJson(versionId, row, "APPROVED"),
                JsonSerializer.Serialize(new
                {
                    accionNegocio = "PUBLISH",
                    versionId,
                    previousVersionRow = row,
                    versionRow = row + 1,
                    estado = "PUBLISHED",
                    state = "PUBLISHED",
                    publicationId,
                    hash = hash.ToLowerInvariant(),
                    dependencyHash,
                    motivo = trimmedMotivo
                }),
                usuarioId,
                null,
                ip,
                Modulo);
            await transaction.CommitAsync();
            return true;
        }
        catch { await transaction.RollbackAsync(); throw; }
    }

    public async Task<IReadOnlyList<CatalogRevisionSnapshot>> ListarRevisionesCatalogoPersistidasAsync()
    {
        await using var connection = _db.CreateConnection();
        await connection.OpenAsync();
        CatalogLibrarySchemaState schemaState = await CatalogWorkflowSchema.InspectAsync(connection);
        CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState);
        await CatalogWorkflowSchema.EnsureCatalogRevisionsCompleteAsync(connection);

        bool governed = schemaState == CatalogLibrarySchemaState.Governed;
        string sql = governed
            ? @"SELECT c.CAT_ID,c.CAT_CODIGO,c.CAT_ROL_SEMANTICO,c.CAT_HASH,r.CREV_ID,r.CREV_VERSION,r.CREV_HASH,r.CREV_SNAPSHOT_JSON
                  FROM RL_MR_CATALOGOS c JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID
                 WHERE c.CAT_ACTIVO=1
                   AND c.CAT_ESTADO='APPROVED'
                   AND (SELECT COUNT(*) FROM RL_MR_CATALOGOS identity_row
                         WHERE identity_row.CAT_ACTIVO=1
                           AND UPPER(TRIM(identity_row.CAT_CODIGO))=UPPER(TRIM(c.CAT_CODIGO)))=1
                   AND r.CREV_VERSION=(SELECT MAX(r2.CREV_VERSION) FROM RL_MR_CATALOGOS_REVISIONES r2 WHERE r2.CREV_CATALOGO_ID=c.CAT_ID)
                 ORDER BY c.CAT_CODIGO"
            : @"SELECT c.CAT_ID,c.CAT_CODIGO,CAST(NULL AS VARCHAR2(80)) AS CAT_ROL_SEMANTICO,CAST(NULL AS VARCHAR2(64)) AS CAT_HASH,
                       r.CREV_ID,r.CREV_VERSION,r.CREV_HASH,r.CREV_SNAPSHOT_JSON
                  FROM RL_MR_CATALOGOS c JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID
                 WHERE c.CAT_ACTIVO=1
                   AND (SELECT COUNT(*) FROM RL_MR_CATALOGOS identity_row
                         WHERE identity_row.CAT_ACTIVO=1
                           AND UPPER(TRIM(identity_row.CAT_CODIGO))=UPPER(TRIM(c.CAT_CODIGO)))=1
                   AND r.CREV_VERSION=(SELECT MAX(r2.CREV_VERSION) FROM RL_MR_CATALOGOS_REVISIONES r2 WHERE r2.CREV_CATALOGO_ID=c.CAT_ID)
                 ORDER BY c.CAT_CODIGO";

        await using var command = Command(sql, connection);
        var result = new List<CatalogRevisionSnapshot>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            long catalogId = reader.GetInt64(0);
            string code = reader.GetString(1);
            string? semanticRole = NullString(reader, 2);
            string? catalogHash = NullString(reader, 3);
            long revisionId = reader.GetInt64(4);
            int version = Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture);
            string hash = reader.GetString(6);
            string json = reader.GetString(7);

            if (governed && !string.IsNullOrWhiteSpace(catalogHash) && !catalogHash.Equals(hash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"El hash vigente del catálogo {code} no coincide con su última revisión persistida.");

            if (!CalculoConfiguracionValidation.IsCatalogRoleEligibleForCalculation(semanticRole))
                continue;

            JsonNode? parsed = JsonNode.Parse(json);
            if (parsed is JsonObject snapshotObj)
            {
                string? snapshotRole = snapshotObj["metadatosOriginales"]?["rolSemantico"]?.GetValue<string>();
                if (!CalculoConfiguracionValidation.IsCatalogRoleEligibleForCalculation(snapshotRole))
                    continue;
            }

            CatalogRevisionSnapshot candidate = ParseAndValidateCatalogRevision(
                catalogId, revisionId, version, code, hash, json, semanticRole, validateCalculationSemantics: false);
            try
            {
                CalculoConfiguracionValidation.ValidateCalculationCatalogSnapshot(candidate.Snapshot);
            }
            catch (InvalidOperationException)
            {
                // Semantically ineligible catalogs (e.g., legacy four-band risk display)
                // are not offered as calculation candidates; explicit publication still fails closed.
                continue;
            }
            result.Add(candidate);
        }
        return result;
    }

    private static async Task ValidatePublicationDependencyAsync(
        OracleConnection connection,
        OracleTransaction transaction,
        DependenciaRecursoCalculoDto dependency,
        bool allowFrozenHistoricalRevision)
    {
        string kind = dependency.Tipo.Trim().ToUpperInvariant();
        if (!CalculoConfiguracionValidation.IsValidSha256(dependency.Hash))
            throw new InvalidOperationException("La dependencia no tiene un hash válido.");
        if (kind == "FUNCTION" || kind == "PARAMETER")
        {
            string sql = kind == "FUNCTION"
                ? "SELECT v.FUV_VERSION,v.FUV_HASH,v.FUV_ESTADO,m.FUN_CODIGO,m.FUN_ESTADO FROM RL_MR_FUNCION_VERSIONES v JOIN RL_MR_FUNCIONES m ON m.FUN_ID=v.FUV_FUNCION_ID WHERE v.FUV_ID=:id FOR UPDATE"
                : "SELECT v.PAV_VERSION,v.PAV_HASH,v.PAV_ESTADO,m.PAC_CODIGO,m.PAC_ESTADO FROM RL_MR_PARAMETRO_VERSIONES v JOIN RL_MR_PARAMETROS_CALCULO m ON m.PAC_ID=v.PAV_PARAMETRO_ID WHERE v.PAV_ID=:id FOR UPDATE";
            await using var command = Command(sql, connection, transaction); command.Parameters.Add(P("id", dependency.VersionId));
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync() || reader.GetInt32(0) != dependency.Version
                || !reader.GetString(1).Equals(dependency.Hash, StringComparison.OrdinalIgnoreCase)
                || !reader.GetString(2).Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase)
                || !reader.GetString(3).Equals(dependency.Codigo, StringComparison.OrdinalIgnoreCase)
                || !reader.GetString(4).Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"La dependencia publicada {dependency.Codigo}@{dependency.Version} no coincide con su identidad, versión, hash o estado.");
            if (dependency.RevisionCatalogoId.HasValue || !string.IsNullOrWhiteSpace(dependency.RuntimeHash))
                throw new InvalidOperationException("Una dependencia de cálculo no admite metadatos de revisión de catálogo.");
            return;
        }
        if (kind != "CATALOG" || !dependency.RevisionCatalogoId.HasValue || !CalculoConfiguracionValidation.IsValidSha256(dependency.RuntimeHash))
            throw new InvalidOperationException("La dependencia de catálogo requiere una revisión y un hash runtime exactos.");

        CatalogLibrarySchemaState schemaState = await CatalogWorkflowSchema.InspectAsync(connection, transaction);
        CatalogWorkflowSchema.EnsureLibraryAvailable(schemaState);
        await CatalogWorkflowSchema.EnsureCatalogIdentityConsistencyAsync(connection, transaction, dependency.Codigo, schemaState);

        bool governed = schemaState == CatalogLibrarySchemaState.Governed;
        string latestFilter = allowFrozenHistoricalRevision
            ? string.Empty
            : " AND r.CREV_VERSION=(SELECT MAX(r2.CREV_VERSION) FROM RL_MR_CATALOGOS_REVISIONES r2 WHERE r2.CREV_CATALOGO_ID=c.CAT_ID)";
        string catalogSql = governed
            ? $@"SELECT c.CAT_ID,c.CAT_CODIGO,c.CAT_ACTIVO,c.CAT_ESTADO,c.CAT_ROL_SEMANTICO,c.CAT_HASH,r.CREV_VERSION,r.CREV_HASH,r.CREV_SNAPSHOT_JSON
                   FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID
                  WHERE r.CREV_ID=:revisionId AND c.CAT_ID=:catalogId{(allowFrozenHistoricalRevision ? string.Empty : " AND c.CAT_ACTIVO=1")}{latestFilter}
                    FOR UPDATE OF c.CAT_ID"
            : $@"SELECT c.CAT_ID,c.CAT_CODIGO,c.CAT_ACTIVO,'PERSISTED' AS CAT_ESTADO,CAST(NULL AS VARCHAR2(80)) AS CAT_ROL_SEMANTICO,CAST(NULL AS VARCHAR2(64)) AS CAT_HASH,
                        r.CREV_VERSION,r.CREV_HASH,r.CREV_SNAPSHOT_JSON
                   FROM RL_MR_CATALOGOS_REVISIONES r JOIN RL_MR_CATALOGOS c ON c.CAT_ID=r.CREV_CATALOGO_ID
                  WHERE r.CREV_ID=:revisionId AND c.CAT_ID=:catalogId{(allowFrozenHistoricalRevision ? string.Empty : " AND c.CAT_ACTIVO=1")}{latestFilter}
                    FOR UPDATE OF c.CAT_ID";

        await using var catalog = Command(catalogSql, connection, transaction);
        catalog.Parameters.Add(P("revisionId", dependency.RevisionCatalogoId.Value));
        catalog.Parameters.Add(P("catalogId", dependency.VersionId));
        await using var revision = await catalog.ExecuteReaderAsync();
        if (!await revision.ReadAsync())
            throw new InvalidOperationException($"La revisión persistida del catálogo {dependency.Codigo} no existe, no está activa o dejó de ser vigente.");

        string code = revision.GetString(1);
        int active = Convert.ToInt32(revision.GetValue(2), CultureInfo.InvariantCulture);
        string catalogState = revision.GetString(3);
        string? semanticRole = NullString(revision, 4);
        string? catalogHash = NullString(revision, 5);
        int revisionVersion = Convert.ToInt32(revision.GetValue(6), CultureInfo.InvariantCulture);
        string revisionHash = revision.GetString(7);
        string snapshotJson = revision.GetString(8);

        if (!code.Equals(dependency.Codigo, StringComparison.OrdinalIgnoreCase)
            || (!allowFrozenHistoricalRevision && active != 1)
            || revisionVersion != dependency.Version
            || !revisionHash.Equals(dependency.Hash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"La revisión persistida del catálogo {dependency.Codigo} no coincide con los pins solicitados.");

        await revision.CloseAsync();
        if (governed && allowFrozenHistoricalRevision && catalogState.Equals("RETIRED", StringComparison.OrdinalIgnoreCase)
            && !await IsSupersededCatalogAsync(connection, transaction, dependency.VersionId, code, revisionVersion))
            throw new InvalidOperationException($"La revisión histórica de '{code}' no acredita supersesión; el retiro explícito permanece bloqueado.");

        if (governed)
        {
            if (!allowFrozenHistoricalRevision && !catalogState.Equals("APPROVED", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"El catálogo '{code}' debe estar aprobado (APPROVED) para ser fijado como nueva dependencia de cálculo.");
            if (allowFrozenHistoricalRevision && catalogState.Equals("REJECTED", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"El catálogo '{code}' fue rechazado y no puede sostener una dependencia publicada.");
            if (allowFrozenHistoricalRevision && active != 1 && !catalogState.Equals("RETIRED", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"El estado histórico de '{code}' no es elegible para una dependencia congelada.");
            if (!allowFrozenHistoricalRevision && !string.IsNullOrWhiteSpace(catalogHash)
                && !catalogHash.Equals(revisionHash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"El hash del catálogo '{code}' no coincide con su revisión vigente.");
        }

        CatalogRevisionSnapshot validated = ParseAndValidateCatalogRevision(
            dependency.VersionId, dependency.RevisionCatalogoId.Value, revisionVersion, code, revisionHash, snapshotJson, semanticRole);
        if (!validated.RuntimeHash.Equals(dependency.RuntimeHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El hash runtime no coincide con el snapshot versionado del catálogo.");
    }

    private static async Task<bool> IsSupersededCatalogAsync(OracleConnection connection, OracleTransaction? transaction, long catalogId, string code, int version)
    {
        IReadOnlyList<CatalogAuditEvidence> sourceAudits = await ReadCatalogAuditEvidenceAsync(connection, transaction, catalogId);
        if (sourceAudits.Any(evidence => !evidence.IsValid)) return false;
        // A physical RETIRED event is an explicit retirement. Approval of a
        // successor retires the prior row without emitting that event; only
        // that durable distinction can authorize a frozen historical pin.
        if (sourceAudits.Any(evidence => string.Equals(evidence.Evento, "CATALOG_RETIRED", StringComparison.Ordinal))) return false;

        var successors = new List<(long Id, string Code, int Version, string CatalogHash, string RevisionHash)>();
        await using (var successor = Command(@"SELECT c.CAT_ID,c.CAT_CODIGO,c.CAT_VERSION,c.CAT_HASH,r.CREV_HASH
            FROM RL_MR_CATALOGOS c
            JOIN RL_MR_CATALOGOS_REVISIONES r ON r.CREV_CATALOGO_ID=c.CAT_ID AND r.CREV_VERSION=c.CAT_VERSION
            WHERE c.CAT_ID<>:catalogId AND UPPER(TRIM(c.CAT_CODIGO))=UPPER(TRIM(:code))
              AND c.CAT_VERSION>:version AND c.CAT_ESTADO='APPROVED'", connection, transaction))
        {
            successor.Parameters.Add(P("catalogId", catalogId)); successor.Parameters.Add(P("code", code)); successor.Parameters.Add(P("version", version));
            await using var reader = await successor.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                string? catalogHash = NullString(reader, 3);
                string? revisionHash = NullString(reader, 4);
                if (string.IsNullOrWhiteSpace(catalogHash) || string.IsNullOrWhiteSpace(revisionHash)) return false;
                successors.Add((reader.GetInt64(0), reader.GetString(1), reader.GetInt32(2), catalogHash, revisionHash));
            }
        }
        if (successors.Count == 0) return false;

        int durableMatches = 0;
        foreach (var successor in successors)
        {
            if (!successor.CatalogHash.Equals(successor.RevisionHash, StringComparison.OrdinalIgnoreCase)
                || !successor.Code.Equals(code, StringComparison.OrdinalIgnoreCase)) return false;
            IReadOnlyList<CatalogAuditEvidence> audits = await ReadCatalogAuditEvidenceAsync(connection, transaction, successor.Id);
            if (audits.Any(evidence => !evidence.IsValid)) return false;
            foreach (CatalogAuditEvidence evidence in audits.Where(item => string.Equals(item.Evento, "CATALOG_APPROVED", StringComparison.Ordinal) && item.Detalle is not null))
            {
                JsonObject detail = evidence.Detalle!;
                string? auditedHash = ReadText(detail, "hash");
                if (ReadText(detail, "codigo")?.Equals(code, StringComparison.OrdinalIgnoreCase) != true
                    || ReadInt(detail, "version") != successor.Version
                    || string.IsNullOrWhiteSpace(auditedHash)
                    || !auditedHash.Equals(successor.CatalogHash, StringComparison.OrdinalIgnoreCase)
                    || ReadLong(detail, "supersedesCatalogId") != catalogId) continue;
                durableMatches++;
            }
        }
        return durableMatches == 1;
    }

    private sealed record CatalogAuditEvidence(string? Evento, JsonObject? Detalle, bool IsValid);

    private static async Task<IReadOnlyList<CatalogAuditEvidence>> ReadCatalogAuditEvidenceAsync(OracleConnection connection, OracleTransaction? transaction, long catalogId)
    {
        var result = new List<CatalogAuditEvidence>();
        await using var command = Command(@"SELECT AUD_DATOS_NVO FROM RL_AUDITORIA
            WHERE AUD_TABLA='RL_MR_CATALOGOS' AND AUD_REGISTRO_ID=:recordId AND AUD_ACCION='UPDATE' ORDER BY AUD_ID", connection, transaction);
        command.Parameters.Add(P("recordId", catalogId.ToString(CultureInfo.InvariantCulture)));
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            if (reader.IsDBNull(0)) { result.Add(new(null, null, false)); continue; }
            try
            {
                object rawValue = reader.GetValue(0);
                string rawJson = rawValue is OracleClob clob ? clob.Value : rawValue.ToString() ?? string.Empty;
                JsonObject root = JsonNode.Parse(rawJson) as JsonObject
                    ?? throw new JsonException("La auditoría no es un objeto JSON.");
                string? evento = ReadText(root, "evento");
                JsonNode? detailNode = root["detalle"];
                if (detailNode is JsonValue value && value.TryGetValue<string>(out string? legacyDetail))
                    detailNode = JsonNode.Parse(legacyDetail);
                JsonObject? detail = detailNode as JsonObject;
                bool validEvent = evento is not null && evento.StartsWith("CATALOG_", StringComparison.Ordinal)
                    && detail is not null;
                result.Add(new(evento, detail, validEvent));
            }
            catch (JsonException) { result.Add(new(null, null, false)); }
        }
        return result;
    }

    private static string? ReadText(JsonObject value, string name) => value[name] is JsonValue node && node.TryGetValue<string>(out string? text) ? text : null;
    private static long? ReadLong(JsonObject value, string name) => value[name] is JsonValue node && node.TryGetValue<long>(out long number) ? number : null;
    private static int? ReadInt(JsonObject value, string name) => value[name] is JsonValue node && node.TryGetValue<int>(out int number) ? number : null;

    private static CatalogRevisionSnapshot ParseAndValidateCatalogRevision(
        long catalogId,
        long revisionId,
        int version,
        string code,
        string hash,
        string snapshotJson,
        string? semanticRole,
        bool validateCalculationSemantics = true)
    {
        if (!CalculoConfiguracionValidation.IsCatalogRoleEligibleForCalculation(semanticRole))
            throw new InvalidOperationException($"El catálogo '{code}' tiene rol semántico '{semanticRole}', incompatible con dependencias de cálculo.");

        JsonNode snapshotNode = JsonNode.Parse(snapshotJson) ?? throw new InvalidOperationException($"Revisión de catálogo {code} inválida.");
        if (!CatalogoSnapshotBiblioteca.CalcularHash(snapshotNode).Equals(hash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"El hash de la revisión persistida de {code} no coincide con su snapshot.");

        JsonObject snapshot = snapshotNode as JsonObject ?? throw new InvalidOperationException($"Snapshot de catálogo {code} inválido.");
        string? snapshotRole = snapshot["metadatosOriginales"]?["rolSemantico"]?.GetValue<string>();
        if (!CalculoConfiguracionValidation.IsCatalogRoleEligibleForCalculation(snapshotRole))
            throw new InvalidOperationException($"El snapshot del catálogo '{code}' declara un rol incompatible con cálculo ('{snapshotRole}').");

        string? snapshotCode = snapshot["codigo"]?.GetValue<string>() ?? snapshot["identificador"]?.GetValue<string>();
        if (!string.IsNullOrWhiteSpace(snapshotCode) && !snapshotCode.Trim().Equals(code.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"La identidad del snapshot '{snapshotCode}' no coincide con el catálogo físico '{code}'.");

        JsonArray elements = snapshot["elementos"] as JsonArray ?? throw new InvalidOperationException($"El catálogo {code} no contiene elementos.");
        var runtimeElements = elements.Select((element, index) => new RL.API.Features.Catalogos.Contracts.ElementoCatalogoMatricesDto(
            index + 1,
            element?["codigo"]?.GetValue<string>()?.Trim() ?? string.Empty,
            element?["valor"]?.GetValue<string>()?.Trim() ?? string.Empty,
            element?["orden"]?.GetValue<int>() ?? index + 1,
            element?["activo"]?.GetValue<bool>() ?? true)).ToArray();
        var runtime = new CatalogSnapshot(code.Trim().ToUpperInvariant(), true, runtimeElements);
        if (validateCalculationSemantics)
            CalculoConfiguracionValidation.ValidateCalculationCatalogSnapshot(runtime);
        return new CatalogRevisionSnapshot(catalogId, revisionId, version, code.Trim().ToUpperInvariant(), hash.ToLowerInvariant(), CatalogSnapshotHasher.Compute(runtime), runtime);
    }

    private static async Task EnsurePublicationPinsSchemaReadyAsync(OracleConnection connection, OracleTransaction? transaction)
    {
        await using var command = Command(@"SELECT
                (SELECT COUNT(*) FROM USER_TABLES WHERE TABLE_NAME IN ('RL_MR_CALC_PUBLICACIONES','RL_MR_CALC_PUBLICACION_DEPS')),
                (SELECT COUNT(*) FROM USER_TAB_COLUMNS WHERE
                    (TABLE_NAME='RL_MR_CALC_PUBLICACIONES' AND COLUMN_NAME IN ('RCP_ID','RCP_RECURSO_TIPO','RCP_VERSION_ID','RCP_CODIGO','RCP_VERSION','RCP_HASH','RCP_DEPENDENCIAS_HASH','RCP_MOTIVO','RCP_USR_ID','RCP_FECHA','RCP_VERSION_ROW')) OR
                    (TABLE_NAME='RL_MR_CALC_PUBLICACION_DEPS' AND COLUMN_NAME IN ('RCD_ID','RCD_PUBLICACION_ID','RCD_TIPO','RCD_CODIGO','RCD_VERSION_ID','RCD_VERSION','RCD_HASH','RCD_REVISION_ID','RCD_RUNTIME_HASH'))),
                (SELECT COUNT(*) FROM USER_SEQUENCES WHERE SEQUENCE_NAME IN ('SEQ_RL_MR_CALC_PUBLICACIONES','SEQ_RL_MR_CALC_PUB_DEPS')),
                (SELECT COUNT(*) FROM USER_TRIGGERS WHERE TRIGGER_NAME IN ('TRG_RL_MR_CALC_PUB_IMM','TRG_RL_MR_CALC_PIN_IMM') AND STATUS='ENABLED')
            FROM DUAL", connection, transaction);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()
            || Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture) != 2
            || Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture) != 20
            || Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture) != 2
            || Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture) != 2)
        {
            throw new InvalidOperationException(
                "El esquema de publicaciones y pins durables (RL_MR_CALC_PUBLICACIONES / RL_MR_CALC_PUBLICACION_DEPS, secuencias y triggers de inmutabilidad) está ausente o incompleto; aplique los scripts 62–63 mediante DBA autorizado antes de publicar.");
        }
    }

    private static async Task<PersistedResourcePublication?> ReadPersistedPublicationAsync(
        OracleConnection connection,
        OracleTransaction? transaction,
        string kind,
        long versionId)
    {
        long publicationId;
        string code, hash, depHash;
        int version;
        await using (var header = Command(
            "SELECT RCP_ID,RCP_CODIGO,RCP_VERSION,RCP_HASH,RCP_DEPENDENCIAS_HASH FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO=:kind AND RCP_VERSION_ID=:versionId",
            connection, transaction))
        {
            header.Parameters.Add(P("kind", kind));
            header.Parameters.Add(P("versionId", versionId));
            await using var reader = await header.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return null;
            publicationId = reader.GetInt64(0);
            code = reader.GetString(1);
            version = Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
            hash = reader.GetString(3);
            depHash = reader.GetString(4);
        }

        var dependencies = new List<DependenciaRecursoCalculoDto>();
        await using (var deps = Command(
            "SELECT RCD_TIPO,RCD_CODIGO,RCD_VERSION_ID,RCD_VERSION,RCD_HASH,RCD_REVISION_ID,RCD_RUNTIME_HASH FROM RL_MR_CALC_PUBLICACION_DEPS WHERE RCD_PUBLICACION_ID=:pubId ORDER BY RCD_TIPO,RCD_CODIGO",
            connection, transaction))
        {
            deps.Parameters.Add(P("pubId", publicationId));
            await using var reader = await deps.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                dependencies.Add(new DependenciaRecursoCalculoDto
                {
                    Tipo = reader.GetString(0),
                    Codigo = reader.GetString(1),
                    VersionId = reader.GetInt64(2),
                    Version = Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture),
                    Hash = reader.GetString(4),
                    RevisionCatalogoId = reader.IsDBNull(5) ? null : reader.GetInt64(5),
                    RuntimeHash = NullString(reader, 6)
                });
            }
        }

        return new PersistedResourcePublication(publicationId, kind, versionId, code, version, hash, depHash, dependencies);
    }

    private static async Task<bool> VerifyDurableExactRetryAsync(
        OracleConnection connection,
        OracleTransaction transaction,
        string kind,
        string table,
        long versionId,
        string code,
        int version,
        int currentRow,
        string currentHash,
        string expectedHash,
        int requestedVersionRow,
        string requestedMotivo,
        IReadOnlyList<DependenciaRecursoCalculoDto> canonicalDependencies,
        string dependencyHash,
        long usuarioId)
    {
        if (!currentHash.Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
            return false;
        if (currentRow != requestedVersionRow + 1)
            return false;

        long publicationId;
        string pubCode, pubHash, pubDepHash, pubMotivo;
        int pubVersion;
        long pubUserId;
        await using (var header = Command(
            "SELECT RCP_ID,RCP_CODIGO,RCP_VERSION,RCP_HASH,RCP_DEPENDENCIAS_HASH,RCP_MOTIVO,RCP_USR_ID FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO=:kind AND RCP_VERSION_ID=:id",
            connection, transaction))
        {
            header.Parameters.Add(P("kind", kind));
            header.Parameters.Add(P("id", versionId));
            await using var reader = await header.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return false;
            publicationId = reader.GetInt64(0);
            pubCode = reader.GetString(1);
            pubVersion = Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
            pubHash = reader.GetString(3);
            pubDepHash = reader.GetString(4);
            pubMotivo = reader.GetString(5);
            pubUserId = reader.GetInt64(6);
        }

        if (!pubCode.Equals(code, StringComparison.OrdinalIgnoreCase)
            || pubVersion != version
            || !pubHash.Equals(currentHash, StringComparison.OrdinalIgnoreCase)
            || !pubDepHash.Equals(dependencyHash, StringComparison.OrdinalIgnoreCase)
            || pubUserId != usuarioId
            || !string.Equals(pubMotivo.Trim(), requestedMotivo, StringComparison.Ordinal))
        {
            return false;
        }

        PersistedResourcePublication? persisted = await ReadPersistedPublicationAsync(connection, transaction, kind, versionId);
        if (persisted is null) return false;
        IReadOnlyList<DependenciaRecursoCalculoDto> persistedDeps =
            CalculoConfiguracionValidation.CanonicalizePublicationDependencies(persisted.Dependencies);
        if (!CalculoConfiguracionValidation.ComputeDependenciesHash(persistedDeps).Equals(pubDepHash, StringComparison.OrdinalIgnoreCase)
            || !CalculoConfiguracionValidation.ArePublicationDependencySetsEqual(persistedDeps, canonicalDependencies))
        {
            return false;
        }

        // Verify original attempt versionRow and actor against the immutable publication audit record.
        await using var audit = Command(@"SELECT AUD_USR_ID,AUD_DATOS_ANT,AUD_DATOS_NVO FROM RL_AUDITORIA
            WHERE AUD_TABLA=:tableName AND AUD_REGISTRO_ID=:recordId AND AUD_ACCION='UPDATE'
            ORDER BY AUD_ID DESC", connection, transaction);
        audit.Parameters.Add(P("tableName", table));
        audit.Parameters.Add(P("recordId", versionId.ToString(CultureInfo.InvariantCulture)));
        await using var auditReader = await audit.ExecuteReaderAsync();
        while (await auditReader.ReadAsync())
        {
            if (auditReader.IsDBNull(0) || auditReader.IsDBNull(2)) continue;
            long auditUser = auditReader.GetInt64(0);
            string? anteriorJson = NullString(auditReader, 1);
            string nuevoJson = auditReader.GetString(2);
            try
            {
                using JsonDocument nuevoDoc = JsonDocument.Parse(nuevoJson);
                JsonElement root = nuevoDoc.RootElement;
                if (!root.TryGetProperty("publicationId", out JsonElement pubProp) || !pubProp.TryGetInt64(out long auditedPubId) || auditedPubId != publicationId)
                    continue;
                if (auditUser != usuarioId) return false;
                if (!root.TryGetProperty("estado", out JsonElement stateProp) || !string.Equals(stateProp.GetString(), "PUBLISHED", StringComparison.OrdinalIgnoreCase))
                    return false;
                if (!root.TryGetProperty("hash", out JsonElement hashProp) || !string.Equals(hashProp.GetString(), pubHash, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (!root.TryGetProperty("dependencyHash", out JsonElement depProp) || !string.Equals(depProp.GetString(), pubDepHash, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (!root.TryGetProperty("versionRow", out JsonElement newRowProp) || !newRowProp.TryGetInt32(out int auditedNewRow) || auditedNewRow != currentRow)
                    return false;
                bool previousRowMatches = root.TryGetProperty("previousVersionRow", out JsonElement prevRowProp)
                    && prevRowProp.TryGetInt32(out int auditedPrevRow) && auditedPrevRow == requestedVersionRow;
                if (!previousRowMatches && !string.IsNullOrWhiteSpace(anteriorJson))
                {
                    using JsonDocument antDoc = JsonDocument.Parse(anteriorJson);
                    previousRowMatches = antDoc.RootElement.TryGetProperty("version", out JsonElement antRow)
                        && antRow.TryGetInt32(out int antRowVal) && antRowVal == requestedVersionRow
                        && antDoc.RootElement.TryGetProperty("state", out JsonElement antState)
                        && string.Equals(antState.GetString(), "APPROVED", StringComparison.OrdinalIgnoreCase);
                }
                return previousRowMatches;
            }
            catch (JsonException)
            {
                return false;
            }
        }
        return false;
    }

    private static bool PinsEqual(DependenciaRecursoCalculoDto a, DependenciaRecursoCalculoDto b) =>
        string.Equals(a.Tipo.Trim(), b.Tipo.Trim(), StringComparison.OrdinalIgnoreCase)
        && string.Equals(a.Codigo.Trim(), b.Codigo.Trim(), StringComparison.OrdinalIgnoreCase)
        && a.VersionId == b.VersionId
        && a.Version == b.Version
        && string.Equals(a.Hash.Trim(), b.Hash.Trim(), StringComparison.OrdinalIgnoreCase)
        && a.RevisionCatalogoId == b.RevisionCatalogoId
        && string.Equals(a.RuntimeHash?.Trim() ?? string.Empty, b.RuntimeHash?.Trim() ?? string.Empty, StringComparison.OrdinalIgnoreCase);

    private async Task InsertFormulaVersion(OracleConnection c,OracleTransaction tx,long formulaId,int version,CrearFormulaVersionDto dto,long usuarioId,long? id=null)
    { id ??= await Next(c,tx,"SEQ_RL_MR_FORMULA_VERSIONES");await Execute(c,tx,"INSERT INTO RL_MR_FORMULA_VERSIONES(FOV_ID,FOV_FORMULA_ID,FOV_VERSION,FOV_EXPRESION,FOV_TIPO_RESULTADO,FOV_ESTADO,FOV_HASH,FOV_FECHA_CREACION,FOV_USR_CREACION,FOV_VERSION_ROW) VALUES(:id,:formulaId,:version,:expression,:resultType,'DRAFT',:hash,SYSDATE,:userId,1)",P("id",id.Value),P("formulaId",formulaId),P("version",version),PClob("expression",dto.Expresion),P("resultType",dto.TipoResultado.Trim().ToUpperInvariant()),P("hash",FormulaHash(dto.Expresion,dto.TipoResultado)),P("userId",usuarioId)); }

    private async Task InsertFunctionVersion(OracleConnection c,OracleTransaction tx,long functionId,int version,CrearFuncionVersionDto dto,(string Tipo,string? Handler,string? Dsl,string Signature) normalized,long id,long userId)
    { string hash=CalculoConfiguracionValidation.Hash(string.Join("|",normalized.Tipo,dto.TipoResultado.Trim().ToUpperInvariant(),normalized.Handler,normalized.Dsl,normalized.Signature));await Execute(c,tx,"INSERT INTO RL_MR_FUNCION_VERSIONES(FUV_ID,FUV_FUNCION_ID,FUV_VERSION,FUV_TIPO,FUV_TIPO_RESULTADO,FUV_SIGNATURE_JSON,FUV_DEFINICION_DSL,FUV_HANDLER_KEY,FUV_MIN_ARITY,FUV_MAX_ARITY,FUV_ESTADO,FUV_HASH,FUV_FECHA_CREACION,FUV_USR_CREACION,FUV_VERSION_ROW) VALUES(:id,:functionId,:version,:type,:resultType,:signature,:dsl,:handler,:minArity,:maxArity,'DRAFT',:hash,SYSDATE,:userId,1)",P("id",id),P("functionId",functionId),P("version",version),P("type",normalized.Tipo),P("resultType",dto.TipoResultado.Trim().ToUpperInvariant()),PClob("signature",normalized.Signature),PClob("dsl",(object?)normalized.Dsl??DBNull.Value),P("handler",(object?)normalized.Handler??DBNull.Value),P("minArity",dto.MinArity),P("maxArity",(object?)dto.MaxArity??DBNull.Value),P("hash",hash),P("userId",userId));foreach(var arg in dto.Argumentos){long argId=await Next(c,tx,"SEQ_RL_MR_FUNCION_ARGUMENTOS");await Execute(c,tx,"INSERT INTO RL_MR_FUNCION_ARGUMENTOS(FUA_ID,FUA_FUNCION_VERSION_ID,FUA_POSICION,FUA_CODIGO,FUA_NOMBRE,FUA_TIPO,FUA_REQUERIDO,FUA_VARIADIC,FUA_DEFAULT_JSON,FUA_DESCRIPCION) VALUES(:id,:versionId,:position,:code,:name,:type,:required,:variadic,:defaultJson,:description)",P("id",argId),P("versionId",id),P("position",arg.Posicion),P("code",arg.Codigo.Trim().ToUpperInvariant()),P("name",arg.Nombre),P("type",arg.Tipo.Trim().ToUpperInvariant()),P("required",arg.Requerido?1:0),P("variadic",arg.Variadic?1:0),PClob("defaultJson",(object?)arg.ValorDefaultJson??DBNull.Value),P("description",(object?)arg.Descripcion??DBNull.Value));}}

    private static async Task InsertParameterVersion(OracleConnection c,OracleTransaction tx,long parameterId,int version,CrearParametroVersionDto dto,string type,long id,long userId)
    {string hash=CalculoConfiguracionValidation.ComputeParameterHash(type,dto.ValorEntero,dto.ValorDecimal,dto.ValorBooleano,dto.ValorTexto,dto.ValorFecha);await Execute(c,tx,"INSERT INTO RL_MR_PARAMETRO_VERSIONES(PAV_ID,PAV_PARAMETRO_ID,PAV_VERSION,PAV_TIPO,PAV_VALOR_ENTERO,PAV_VALOR_DECIMAL,PAV_VALOR_BOOLEANO,PAV_VALOR_TEXTO,PAV_VALOR_FECHA,PAV_ESTADO,PAV_HASH,PAV_FECHA_CREACION,PAV_USR_CREACION,PAV_VERSION_ROW) VALUES(:id,:parameterId,:version,:type,:integerValue,:decimalValue,:booleanValue,:textValue,:dateValue,'DRAFT',:hash,SYSDATE,:userId,1)",P("id",id),P("parameterId",parameterId),P("version",version),P("type",type),P("integerValue",(object?)dto.ValorEntero??DBNull.Value),P("decimalValue",(object?)dto.ValorDecimal??DBNull.Value),P("booleanValue",dto.ValorBooleano.HasValue?(dto.ValorBooleano.Value?1:0):(object)DBNull.Value),P("textValue",(object?)dto.ValorTexto??DBNull.Value),P("dateValue",(object?)dto.ValorFecha??DBNull.Value),P("hash",hash),P("userId",userId));}

    private enum VersionResource { Formula, Function, Parameter }

    private sealed record VersionMasterLock(long Id, string State, string Code);

    private static (string VersionTable, string VersionIdColumn, string VersionMasterColumn,
        string MasterTable, string MasterIdColumn, string MasterStateColumn, string MasterCodeColumn)
        VersionLockMetadata(VersionResource resource) => resource switch
        {
            VersionResource.Formula => ("RL_MR_FORMULA_VERSIONES", "FOV_ID", "FOV_FORMULA_ID", "RL_MR_FORMULAS", "FOR_ID", "FOR_ESTADO", "FOR_CODIGO"),
            VersionResource.Function => ("RL_MR_FUNCION_VERSIONES", "FUV_ID", "FUV_FUNCION_ID", "RL_MR_FUNCIONES", "FUN_ID", "FUN_ESTADO", "FUN_CODIGO"),
            VersionResource.Parameter => ("RL_MR_PARAMETRO_VERSIONES", "PAV_ID", "PAV_PARAMETRO_ID", "RL_MR_PARAMETROS_CALCULO", "PAC_ID", "PAC_ESTADO", "PAC_CODIGO"),
            _ => throw new ArgumentOutOfRangeException(nameof(resource))
        };

    /// <summary>Serializes version writes with master retirement using master-then-version lock order.</summary>
    private static async Task<VersionMasterLock?> LockVersionMasterAsync(
        OracleConnection connection, OracleTransaction transaction, VersionResource resource, long versionId)
    {
        var spec = VersionLockMetadata(resource);
        long masterId;
        await using (var owner = Command(
            $"SELECT {spec.VersionMasterColumn} FROM {spec.VersionTable} WHERE {spec.VersionIdColumn}=:id", connection, transaction))
        {
            owner.Parameters.Add(P("id", versionId));
            object? value = await owner.ExecuteScalarAsync();
            if (value is null or DBNull) return null;
            masterId = Convert.ToInt64(value, CultureInfo.InvariantCulture);
        }

        string state;
        string code;
        await using (var master = Command(
            $"SELECT {spec.MasterStateColumn},{spec.MasterCodeColumn} FROM {spec.MasterTable} WHERE {spec.MasterIdColumn}=:masterId FOR UPDATE", connection, transaction))
        {
            master.Parameters.Add(P("masterId", masterId));
            await using var reader = await master.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) return null;
            state = reader.GetString(0).Trim().ToUpperInvariant();
            code = reader.GetString(1);
        }

        await using (var child = Command(
            $"SELECT {spec.VersionMasterColumn} FROM {spec.VersionTable} WHERE {spec.VersionIdColumn}=:id FOR UPDATE", connection, transaction))
        {
            child.Parameters.Add(P("id", versionId));
            object? value = await child.ExecuteScalarAsync();
            if (value is null or DBNull || Convert.ToInt64(value, CultureInfo.InvariantCulture) != masterId) return null;
        }
        return new VersionMasterLock(masterId, state, code);
    }

    private async Task<bool> DeleteDraftVersionState(VersionResource resource, long id, EliminarBorradorConfiguracionDto dto, long userId, string? ip)
    {
        if (dto is null || dto.VersionRow < 1)
            throw new ArgumentException("La eliminación requiere una versión de fila válida.", nameof(dto));

        (string table, string idColumn, string stateColumn, string rowColumn,
            string versionColumn, string hashColumn, string kind, string? childTable, string? childColumn) = resource switch
        {
            VersionResource.Formula => ("RL_MR_FORMULA_VERSIONES", "FOV_ID", "FOV_ESTADO", "FOV_VERSION_ROW", "FOV_VERSION", "FOV_HASH", "FORMULA", null, null),
            VersionResource.Function => ("RL_MR_FUNCION_VERSIONES", "FUV_ID", "FUV_ESTADO", "FUV_VERSION_ROW", "FUV_VERSION", "FUV_HASH", "FUNCTION", "RL_MR_FUNCION_ARGUMENTOS", "FUA_FUNCION_VERSION_ID"),
            VersionResource.Parameter => ("RL_MR_PARAMETRO_VERSIONES", "PAV_ID", "PAV_ESTADO", "PAV_VERSION_ROW", "PAV_VERSION", "PAV_HASH", "PARAMETER", null, null),
            _ => throw new ArgumentOutOfRangeException(nameof(resource))
        };

        await using var c = _db.CreateConnection(); await c.OpenAsync(); await using var tx = c.BeginTransaction();
        try
        {
            VersionMasterLock? master = await LockVersionMasterAsync(c, tx, resource, id);
            if (master is null || master.State == "RETIRED") { await tx.RollbackAsync(); return false; }
            string select = $"SELECT {stateColumn},{rowColumn},{versionColumn},{hashColumn} FROM {table} WHERE {idColumn}=:id FOR UPDATE";
            string state; int row; int version; string hash;
            await using (var read = Command(select, c, tx))
            {
                read.Parameters.Add(P("id", id));
                await using var reader = await read.ExecuteReaderAsync();
                if (!await reader.ReadAsync()) { await tx.RollbackAsync(); return false; }
                state = reader.GetString(0); row = reader.GetInt32(1); version = reader.GetInt32(2); hash = reader.GetString(3);
            }
            if (row != dto.VersionRow || !state.Equals("DRAFT", StringComparison.OrdinalIgnoreCase))
            { await tx.RollbackAsync(); return false; }

            string referenceSql = kind == "FORMULA"
                ? "SELECT (SELECT COUNT(*) FROM RL_MR_FORMULA_USOS WHERE FUS_FORMULA_VERSION_ID=:id) + (SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO='FORMULA' AND RCP_VERSION_ID=:id) FROM DUAL"
                : "SELECT (SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO=:kind AND RCP_VERSION_ID=:id) + (SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACION_DEPS WHERE RCD_TIPO=:kind AND RCD_VERSION_ID=:id) FROM DUAL";
            await using (var refs = Command(referenceSql, c, tx))
            {
                refs.Parameters.Add(P("id", id));
                if (kind != "FORMULA") refs.Parameters.Add(P("kind", kind));
                if (Convert.ToInt32(await refs.ExecuteScalarAsync(), CultureInfo.InvariantCulture) != 0)
                {
                    await tx.RollbackAsync();
                    return false;
                }
            }

            JsonObject deletedContent = await ReadRowSnapshotAsync(c, tx, table, idColumn, id);
            JsonArray deletedChildren = childTable is not null && childColumn is not null
                ? await ReadChildRowsSnapshotAsync(c, tx, childTable, childColumn, id)
                : new JsonArray();

            if (childTable is not null && childColumn is not null)
                await Execute(c, tx, $"DELETE FROM {childTable} WHERE {childColumn}=:id", P("id", id));

            int deleted = await Execute(c, tx, $"DELETE FROM {table} WHERE {idColumn}=:id AND {rowColumn}=:p_version_row AND {stateColumn}='DRAFT'", P("id", id), P("p_version_row", dto.VersionRow));
            if (deleted != 1) { await tx.RollbackAsync(); return false; }

            string before = JsonSerializer.Serialize(new { evento = "DELETE_DRAFT", id, masterId = master.Id, code = master.Code, version, hash, state, versionRow = row, contenido = deletedContent, argumentos = deletedChildren });
            string after = JsonSerializer.Serialize(new { evento = "DELETE_DRAFT", id, masterId = master.Id, code = master.Code, version, state = "DELETED" });
            await _auditoria.RegistrarAsync(c, tx, table, id.ToString(CultureInfo.InvariantCulture), "DELETE", before, after, userId, null, ip, Modulo);
            await tx.CommitAsync();
            return true;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    private async Task<bool> DiscardVersionState(VersionResource resource, long id, CambiarEstadoConfiguracionDto dto, long userId, string? ip)
    {
        if (dto is null || dto.VersionRow < 1 || !string.Equals(dto.Estado?.Trim(), "ARCHIVED", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("El descarte requiere ARCHIVED y una versión de fila válida.", nameof(dto));

        (string table, string idColumn, string stateColumn, string rowColumn, string masterColumn,
            string masterTable, string masterIdColumn, string masterStateColumn, string codeColumn, string kind) = resource switch
        {
            VersionResource.Formula => ("RL_MR_FORMULA_VERSIONES", "FOV_ID", "FOV_ESTADO", "FOV_VERSION_ROW", "FOV_FORMULA_ID", "RL_MR_FORMULAS", "FOR_ID", "FOR_ESTADO", "FOR_CODIGO", "FORMULA"),
            VersionResource.Function => ("RL_MR_FUNCION_VERSIONES", "FUV_ID", "FUV_ESTADO", "FUV_VERSION_ROW", "FUV_FUNCION_ID", "RL_MR_FUNCIONES", "FUN_ID", "FUN_ESTADO", "FUN_CODIGO", "FUNCTION"),
            VersionResource.Parameter => ("RL_MR_PARAMETRO_VERSIONES", "PAV_ID", "PAV_ESTADO", "PAV_VERSION_ROW", "PAV_PARAMETRO_ID", "RL_MR_PARAMETROS_CALCULO", "PAC_ID", "PAC_ESTADO", "PAC_CODIGO", "PARAMETER"),
            _ => throw new ArgumentOutOfRangeException(nameof(resource))
        };

        await using var c = _db.CreateConnection();
        await c.OpenAsync();
        await using var tx = c.BeginTransaction();
        try
        {
            VersionMasterLock? lockedMaster = await LockVersionMasterAsync(c, tx, resource, id);
            if (lockedMaster is null || lockedMaster.State != "ACTIVE") { await tx.RollbackAsync(); return false; }
            string select = $"SELECT v.{stateColumn},v.{rowColumn},v.{masterColumn},v.{table switch { "RL_MR_FORMULA_VERSIONES" => "FOV_VERSION", "RL_MR_FUNCION_VERSIONES" => "FUV_VERSION", _ => "PAV_VERSION" }},v.{table switch { "RL_MR_FORMULA_VERSIONES" => "FOV_HASH", "RL_MR_FUNCION_VERSIONES" => "FUV_HASH", _ => "PAV_HASH" }},m.{masterStateColumn},m.{codeColumn} FROM {table} v JOIN {masterTable} m ON m.{masterIdColumn}=v.{masterColumn} WHERE v.{idColumn}=:id FOR UPDATE";
            await using var read = Command(select, c, tx);
            read.Parameters.Add(P("id", id));
            await using var reader = await read.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) { await tx.RollbackAsync(); return false; }
            string currentState = reader.GetString(0);
            int currentRow = reader.GetInt32(1);
            long masterId = reader.GetInt64(2);
            int version = reader.GetInt32(3);
            string hash = reader.GetString(4);
            string masterState = reader.GetString(5);
            string code = reader.GetString(6);

            if (currentRow != dto.VersionRow || !currentState.Equals("DRAFT", StringComparison.OrdinalIgnoreCase)
                || !masterState.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
            { await tx.RollbackAsync(); return false; }

            string? referenceMessage = kind switch
            {
                "FORMULA" => "No se puede descartar la fórmula porque el borrador ya tiene usos o una publicación durable.",
                _ => $"No se puede descartar el {kind.ToLowerInvariant()} porque el borrador ya tiene una publicación o dependencia durable."
            };
            string referenceSql = kind == "FORMULA"
                ? "SELECT (SELECT COUNT(*) FROM RL_MR_FORMULA_USOS WHERE FUS_FORMULA_VERSION_ID=:id) + (SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO='FORMULA' AND RCP_VERSION_ID=:id) FROM DUAL"
                : $"SELECT (SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACIONES WHERE RCP_RECURSO_TIPO=:kind AND RCP_VERSION_ID=:id) + (SELECT COUNT(*) FROM RL_MR_CALC_PUBLICACION_DEPS WHERE RCD_TIPO=:kind AND RCD_VERSION_ID=:id) FROM DUAL";
            await using var refs = Command(referenceSql, c, tx);
            refs.Parameters.Add(P("id", id));
            if (kind != "FORMULA") refs.Parameters.Add(P("kind", kind));
            if (Convert.ToInt32(await refs.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) != 0)
                throw new InvalidOperationException(referenceMessage);

            string update = $"UPDATE {table} SET {stateColumn}='ARCHIVED',{rowColumn}={rowColumn}+1 WHERE {idColumn}=:id AND {rowColumn}=:p_version_row AND {stateColumn}='DRAFT'";
            int affected = await Execute(c, tx, update, P("id", id), P("p_version_row", dto.VersionRow));
            if (affected != 1) { await tx.RollbackAsync(); return false; }
            string before = JsonSerializer.Serialize(new { code, version, hash, state = "DRAFT", masterId, versionRow = dto.VersionRow });
            string after = JsonSerializer.Serialize(new { evento = "DISCARD_DRAFT", code, version, hash, state = "ARCHIVED", masterId, versionRow = dto.VersionRow + 1 });
            await _auditoria.RegistrarAsync(c, tx, table, id.ToString(), "UPDATE", before, after, userId, null, ip, Modulo);
            await tx.CommitAsync();
            return true;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    private async Task<bool> ChangeVersionState(VersionResource resource,long id,CambiarEstadoConfiguracionDto dto,long userId,string? ip)
    {
        if (dto is null)
            throw new ArgumentNullException(nameof(dto));
        string requestedState = dto.Estado ?? throw new ArgumentException("El estado de transición es obligatorio.", nameof(dto));
        if (requestedState.Trim().Equals("PUBLISHED", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("La publicación requiere validación del Publication Gate único.");
        (string table,string idColumn,string stateColumn,string rowColumn) = resource switch
        {
            VersionResource.Formula => ("RL_MR_FORMULA_VERSIONES", "FOV_ID", "FOV_ESTADO", "FOV_VERSION_ROW"),
            VersionResource.Function => ("RL_MR_FUNCION_VERSIONES", "FUV_ID", "FUV_ESTADO", "FUV_VERSION_ROW"),
            VersionResource.Parameter => ("RL_MR_PARAMETRO_VERSIONES", "PAV_ID", "PAV_ESTADO", "PAV_VERSION_ROW"),
            _ => throw new ArgumentOutOfRangeException(nameof(resource))
        };

        await using var c=_db.CreateConnection();await c.OpenAsync();await using var tx=c.BeginTransaction();
        try
        {
            VersionMasterLock? master = await LockVersionMasterAsync(c, tx, resource, id);
            if (master is null || master.State == "RETIRED") { await tx.RollbackAsync(); return false; }
            string select = $"SELECT {stateColumn},{rowColumn} FROM {table} WHERE {idColumn}=:id FOR UPDATE";
            await using var read=Command(select,c,tx);read.Parameters.Add(P("id",id));
            string currentState;
            int currentRow;
            await using (var reader=await read.ExecuteReaderAsync())
            {
                if (!await reader.ReadAsync()) { await tx.RollbackAsync(); return false; }
                currentState=reader.GetString(0);
                currentRow=reader.GetInt32(1);
            }
            if (currentRow != dto.VersionRow) { await tx.RollbackAsync(); return false; }
            CalculoConfiguracionValidation.ValidateVersionTransition(currentState,requestedState);
            string targetState=requestedState.Trim().ToUpperInvariant();
            string update=$"UPDATE {table} SET {stateColumn}=:state,{rowColumn}={rowColumn}+1 WHERE {idColumn}=:id AND {rowColumn}=:p_version_row AND {stateColumn}=:currentState";
            int n=await Execute(c,tx,update,P("state",targetState),P("id",id),P("p_version_row",dto.VersionRow),P("currentState",currentState));
            if(n!=1){await tx.RollbackAsync();return false;}
            await _auditoria.RegistrarAsync(c,tx,table,id.ToString(),"UPDATE",null,AuditJson(id,dto.VersionRow+1,targetState),userId,null,ip,Modulo);
            await tx.CommitAsync();return true;
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    private static async Task<IReadOnlyList<FormulaVersionDto>> ReadFormulaVersions(OracleCommand cmd){var x=new List<FormulaVersionDto>();await using var r=await cmd.ExecuteReaderAsync();while(await r.ReadAsync())x.Add(new FormulaVersionDto{Id=r.GetInt64(0),FormulaId=r.GetInt64(1),Version=r.GetInt32(2),Expresion=r.GetString(3),TipoResultado=r.GetString(4),Estado=r.GetString(5),Hash=r.GetString(6),FechaInicio=NullableDate(r,7),FechaFin=NullableDate(r,8),FechaCreacion=r.GetDateTime(9),VersionRow=r.GetInt32(10)});return x;}
    private static FormulaDto ReadFormula(OracleDataReader r)=>new(){Id=r.GetInt64(0),Codigo=r.GetString(1),Nombre=r.GetString(2),Descripcion=NullString(r,3),Estado=r.GetString(4),FechaCreacion=r.GetDateTime(5),VersionRow=r.GetInt32(6)};
    private static FuncionVersionDto ReadFunctionVersion(OracleDataReader r)=>new(){Id=r.GetInt64(0),FuncionId=r.GetInt64(1),Version=r.GetInt32(2),Tipo=r.GetString(3),TipoResultado=r.GetString(4),SignatureJson=NullString(r,5),DefinicionDsl=NullString(r,6),HandlerKey=NullString(r,7),MinArity=r.GetInt32(8),MaxArity=NullableInt(r,9),Estado=r.GetString(10),Hash=r.GetString(11),VersionRow=r.GetInt32(12)};
    private static OracleCommand Command(string sql,OracleConnection c,OracleTransaction? tx=null){var cmd=c.CreateCommand();cmd.BindByName=true;cmd.CommandText=sql;cmd.Transaction=tx;return cmd;}
    private static OracleParameter P(string name,object value)=>new(name,value);
    private static OracleParameter PClob(string name,object value)=>new(name,OracleDbType.Clob){Value=value};
    private static async Task<int> Execute(OracleConnection c,OracleTransaction tx,string sql,params OracleParameter[] ps){await using var cmd=Command(sql,c,tx);cmd.Parameters.AddRange(ps);return await cmd.ExecuteNonQueryAsync();}
    private static async Task Lock(OracleConnection c,OracleTransaction tx,string sql,long id){await using var cmd=Command(sql,c,tx);cmd.Parameters.Add(P("id",id));await using var r=await cmd.ExecuteReaderAsync();if(!await r.ReadAsync())throw new KeyNotFoundException("Recurso no encontrado o inactivo.");}
    private static async Task LockAnyActiveFormula(OracleConnection c, OracleTransaction tx)
    {
        await using var command = Command("SELECT FOR_ID FROM RL_MR_FORMULAS WHERE FOR_ID=(SELECT MIN(FOR_ID) FROM RL_MR_FORMULAS WHERE FOR_ESTADO='ACTIVE') FOR UPDATE", c, tx);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync() || reader.IsDBNull(0)) throw new InvalidOperationException("No existe un maestro de fórmulas activo para serializar el registro manual.");
    }

    private static async Task<string?> LockFormulaMasterStateAsync(OracleConnection c, OracleTransaction tx, long formulaId)
    {
        await using var command = Command("SELECT FOR_ESTADO FROM RL_MR_FORMULAS WHERE FOR_ID=:id FOR UPDATE", c, tx);
        command.Parameters.Add(P("id", formulaId));
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? reader.GetString(0).Trim().ToUpperInvariant() : null;
    }

    private static void EnsureFormulaUsageFieldExists(string definitionJson, string fieldKey)
    {
        JsonNode root;
        try
        {
            root = JsonNode.Parse(definitionJson)
                ?? throw new InvalidOperationException("La definición del formulario no contiene un JSON verificable.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("No se pudo verificar el campo del uso de fórmula; no se guardó ningún uso.", ex);
        }

        bool found = false;
        void Visit(JsonNode? node)
        {
            if (node is JsonObject obj)
            {
                foreach (string property in new[] { "clave", "campoClave", "fieldKey" })
                    if (obj[property] is JsonValue value && value.TryGetValue<string>(out string? key)
                        && string.Equals(key?.Trim(), fieldKey, StringComparison.OrdinalIgnoreCase))
                        found = true;
                foreach (JsonNode? child in obj.Select(pair => pair.Value)) Visit(child);
            }
            else if (node is JsonArray array)
                foreach (JsonNode? child in array) Visit(child);
        }

        Visit(root);
        if (!found)
            throw new InvalidOperationException($"El campo '{fieldKey}' ya no existe en el borrador del formulario; recárguelo antes de asociar una fórmula.");
    }

    private static async Task EnsurePublishedFormulaVersion(OracleConnection c, OracleTransaction tx, long versionId)
    {
        await using var command = Command("SELECT v.FOV_ID FROM RL_MR_FORMULA_VERSIONES v JOIN RL_MR_FORMULAS f ON f.FOR_ID=v.FOV_FORMULA_ID WHERE v.FOV_ID=:id AND v.FOV_ESTADO='PUBLISHED' AND f.FOR_ESTADO='ACTIVE' FOR UPDATE OF f.FOR_ID", c, tx);
        command.Parameters.Add(P("id", versionId));
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new InvalidOperationException("Solo se pueden vincular versiones de fórmula PUBLICADAS y activas. Las fórmulas manuales nuevas permanecen en borrador.");
    }
    private static FormulaManualRegistroDto ToManualRegistration(string field, ManualFormulaCandidate candidate, bool reutilizada, bool creada) => new()
    {
        CampoClave = field.Trim(), FormulaId = candidate.FormulaId, FormulaVersionId = candidate.VersionId,
        FormulaVersion = candidate.Version, Codigo = candidate.Code, Nombre = candidate.Name,
        Expresion = candidate.Expression, TipoResultado = candidate.ResultType, Estado = candidate.VersionState,
        Hash = candidate.Hash, Reutilizada = reutilizada, Creada = creada
    };
    private sealed record ManualFormulaCandidate(string CanonicalExpression, string ResultType, long FormulaId, string MasterState, string Code, string Name, long VersionId, int Version, string Expression, string VersionState, string Hash);
    internal static string ResolveSequenceSql(string sequence) => sequence switch
    {
        "SEQ_RL_MR_FORMULAS" => "SELECT SEQ_RL_MR_FORMULAS.NEXTVAL FROM DUAL",
        "SEQ_RL_MR_FORMULA_VERSIONES" => "SELECT SEQ_RL_MR_FORMULA_VERSIONES.NEXTVAL FROM DUAL",
        "SEQ_RL_MR_FORMULA_USOS" => "SELECT SEQ_RL_MR_FORMULA_USOS.NEXTVAL FROM DUAL",
        "SEQ_RL_MR_FUNCIONES" => "SELECT SEQ_RL_MR_FUNCIONES.NEXTVAL FROM DUAL",
        "SEQ_RL_MR_FUNCION_VERSIONES" => "SELECT SEQ_RL_MR_FUNCION_VERSIONES.NEXTVAL FROM DUAL",
        "SEQ_RL_MR_FUNCION_ARGUMENTOS" => "SELECT SEQ_RL_MR_FUNCION_ARGUMENTOS.NEXTVAL FROM DUAL",
        "SEQ_RL_MR_PARAMETROS" => "SELECT SEQ_RL_MR_PARAMETROS.NEXTVAL FROM DUAL",
        "SEQ_RL_MR_PARAMETRO_VERSIONES" => "SELECT SEQ_RL_MR_PARAMETRO_VERSIONES.NEXTVAL FROM DUAL",
        "SEQ_RL_MR_CALC_PUBLICACIONES" => "SELECT SEQ_RL_MR_CALC_PUBLICACIONES.NEXTVAL FROM DUAL",
        "SEQ_RL_MR_CALC_PUB_DEPS" => "SELECT SEQ_RL_MR_CALC_PUB_DEPS.NEXTVAL FROM DUAL",
        _ => throw new ArgumentOutOfRangeException(nameof(sequence))
    };

    private static async Task<long> Next(OracleConnection c,OracleTransaction tx,string sequence){await using var cmd=Command(ResolveSequenceSql(sequence),c,tx);return Convert.ToInt64(await cmd.ExecuteScalarAsync());}
    private static async Task<int> NextVersion(OracleConnection c,OracleTransaction tx,string versionColumn,string foreignColumn,string table,long id)
    {
        string auditTable = table;
        await using var cmd = Command($"SELECT NVL(MAX({versionColumn}),0) FROM {table} WHERE {foreignColumn}=:masterId", c, tx);
        cmd.Parameters.Add(P("masterId", id));
        int current = Convert.ToInt32(await cmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
        // A physically deleted DRAFT releases its visible number, not its immutable ID.
        // Preserve fail-closed validation of DELETE audit; it no longer reserves numbers.
        // Existing published/archived/retired rows still count.
        _ = await MaxDeletedVersionAsync(c, tx, auditTable, id);
        return checked(current + 1);
    }

    private static async Task<int> MaxDeletedVersionAsync(OracleConnection connection, OracleTransaction transaction, string auditTable, long masterId)
    {
        await using var command = Command("SELECT AUD_ID,AUD_REGISTRO_ID,AUD_DATOS_ANT,AUD_DATOS_NVO FROM RL_AUDITORIA WHERE AUD_TABLA=:auditTable AND AUD_ACCION='DELETE'", connection, transaction);
        command.Parameters.Add(P("auditTable", auditTable));
        int max = 0;
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            long auditId = Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture);
            if (auditId <= 0) throw new InvalidOperationException("AUD_ID inválido en auditoría de eliminación.");
            string? auditRecordId = reader.IsDBNull(1) ? null : reader.GetValue(1).ToString();
            string? beforeJson = reader.IsDBNull(2) ? null : ReadAuditClobValue(reader.GetValue(2));
            string? afterJson = reader.IsDBNull(3) ? null : ReadAuditClobValue(reader.GetValue(3));
            if (beforeJson is null)
            {
                if (HasCalculationReservationEvent(afterJson))
                    throw new InvalidOperationException($"Reserva DELETE_DRAFT {auditId} sin snapshot anterior; numeración bloqueada.");
                throw new InvalidOperationException($"Auditoría DELETE {auditId} sin snapshot clasificable; numeración bloqueada.");
            }

            using JsonDocument before = ParseCalculationAudit(beforeJson, auditId, "anterior");
            JsonElement root = before.RootElement;
            JsonElement eventValue = OptionalUniqueProperty(root, "evento", out bool hasEvent);
            if (!hasEvent)
                throw new InvalidOperationException($"Auditoría DELETE {auditId} sin evento no coincide con un formato histórico admitido; numeración bloqueada.");
            if (eventValue.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(eventValue.GetString()))
                throw new InvalidOperationException($"Evento inválido en auditoría DELETE {auditId}; numeración bloqueada.");
            if (!eventValue.GetString()!.Equals("DELETE_DRAFT", StringComparison.Ordinal))
            {
                if (HasCalculationReservationEvent(afterJson) || HasCalculationReservationFields(root))
                    throw new InvalidOperationException($"Evento contradictorio en auditoría DELETE {auditId}; numeración bloqueada.");
                throw new InvalidOperationException($"Evento DELETE no reconocido en {auditTable}; numeración bloqueada.");
            }

            if (!long.TryParse(auditRecordId, NumberStyles.Integer, CultureInfo.InvariantCulture, out long recordId) || recordId <= 0)
                throw new InvalidOperationException($"AUD_REGISTRO_ID inválido en reserva DELETE_DRAFT {auditId}.");
            long versionRowId = ReadPositiveAuditInt64(root, "id", auditId);
            long identity = ReadPositiveAuditInt64(root, "masterId", auditId);
            int number = ReadPositiveAuditInt32(root, "version", auditId);
            string code = ReadRequiredAuditString(root, "code", auditId);
            string state = ReadRequiredAuditString(root, "state", auditId);
            if (recordId != versionRowId || !state.Equals("DRAFT", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Identidad/estado contradictorios en reserva DELETE_DRAFT {auditId}.");

            if (afterJson is null) throw new InvalidOperationException($"Reserva DELETE_DRAFT {auditId} sin snapshot posterior.");
            using JsonDocument after = ParseCalculationAudit(afterJson, auditId, "posterior");
            JsonElement afterRoot = after.RootElement;
            if (!ReadRequiredAuditString(afterRoot, "evento", auditId).Equals("DELETE_DRAFT", StringComparison.Ordinal)
                || ReadPositiveAuditInt64(afterRoot, "id", auditId) != versionRowId
                || ReadPositiveAuditInt64(afterRoot, "masterId", auditId) != identity
                || ReadPositiveAuditInt32(afterRoot, "version", auditId) != number
                || !ReadRequiredAuditString(afterRoot, "code", auditId).Equals(code, StringComparison.Ordinal)
                || !ReadRequiredAuditString(afterRoot, "state", auditId).Equals("DELETED", StringComparison.Ordinal))
                throw new InvalidOperationException($"Snapshots anterior/posterior contradictorios en reserva DELETE_DRAFT {auditId}.");
            if (identity == masterId) max = Math.Max(max, number);
        }
        return max;
    }

    private static JsonElement UniqueReservationProperty(JsonElement root, string name)
    {
        JsonElement result = default;
        int count = 0;
        foreach (JsonProperty property in root.EnumerateObject())
            if (property.NameEquals(name)) { result = property.Value; count++; }
        if (count != 1) throw new InvalidOperationException($"Propiedad de reserva '{name}' ausente o ambigua.");
        return result;
    }

    private static JsonElement OptionalUniqueProperty(JsonElement root, string name, out bool found)
    {
        JsonElement result = default; int count = 0;
        foreach (JsonProperty property in root.EnumerateObject()) if (property.NameEquals(name)) { result = property.Value; count++; }
        if (count > 1) throw new InvalidOperationException($"Propiedad '{name}' duplicada en reserva.");
        found = count == 1; return result;
    }

    private static bool HasCalculationReservationEvent(string? json)
    {
        if (json is null) return false;
        using JsonDocument document = ParseCalculationAudit(json, 0, "posterior");
        JsonElement eventValue = OptionalUniqueProperty(document.RootElement, "evento", out bool found);
        return found && eventValue.ValueKind == JsonValueKind.String && eventValue.GetString() == "DELETE_DRAFT";
    }

    private static bool HasCalculationReservationFields(JsonElement root) =>
        root.TryGetProperty("id", out _) || root.TryGetProperty("masterId", out _)
        || root.TryGetProperty("version", out _) || root.TryGetProperty("versionRow", out _)
        || root.TryGetProperty("hash", out _) || root.TryGetProperty("contenido", out _)
        || root.TryGetProperty("argumentos", out _);

    private static JsonDocument ParseCalculationAudit(string json, long auditId, string direction)
    {
        try
        {
            JsonDocument document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                document.Dispose();
                throw new InvalidOperationException($"Snapshot {direction} de auditoría {auditId} no es un objeto JSON.");
            }
            return document;
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"Snapshot {direction} de auditoría {auditId} ilegible; numeración bloqueada.", exception);
        }
    }

    private static string? ReadAuditClobValue(object value) => value is OracleClob clob ? clob.Value : value.ToString();

    private static string ReadRequiredAuditString(JsonElement root, string name, long auditId)
    {
        JsonElement property = UniqueReservationProperty(root, name);
        return property.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(property.GetString())
            ? property.GetString()!
            : throw new InvalidOperationException($"Propiedad '{name}' inválida en auditoría {auditId}.");
    }

    private static long ReadPositiveAuditInt64(JsonElement root, string name, long auditId)
    {
        JsonElement property = UniqueReservationProperty(root, name);
        return property.ValueKind == JsonValueKind.Number && property.TryGetInt64(out long value) && value > 0
            ? value
            : throw new InvalidOperationException($"Propiedad '{name}' inválida en auditoría {auditId}.");
    }

    private static int ReadPositiveAuditInt32(JsonElement root, string name, long auditId)
    {
        JsonElement property = UniqueReservationProperty(root, name);
        return property.ValueKind == JsonValueKind.Number && property.TryGetInt32(out int value) && value > 0
            ? value
            : throw new InvalidOperationException($"Propiedad '{name}' inválida en auditoría {auditId}.");
    }

    private static async Task<JsonObject> ReadRowSnapshotAsync(OracleConnection connection, OracleTransaction transaction, string table, string idColumn, long id)
    {
        await using var command = Command($"SELECT * FROM {table} WHERE {idColumn}=:id", connection, transaction);
        command.Parameters.Add(P("id", id));
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            throw new InvalidOperationException($"No se pudo capturar el contenido durable de {table} antes de eliminar el borrador.");
        var result = new JsonObject();
        for (int ordinal = 0; ordinal < reader.FieldCount; ordinal++)
        {
            object value = reader.GetValue(ordinal);
            result[reader.GetName(ordinal)] = SnapshotValue(value);
        }
        return result;
    }

    private static async Task<JsonArray> ReadChildRowsSnapshotAsync(OracleConnection connection, OracleTransaction transaction, string table, string foreignColumn, long id)
    {
        await using var command = Command($"SELECT * FROM {table} WHERE {foreignColumn}=:id ORDER BY 1", connection, transaction);
        command.Parameters.Add(P("id", id));
        await using var reader = await command.ExecuteReaderAsync();
        var result = new JsonArray();
        while (await reader.ReadAsync())
        {
            var row = new JsonObject();
            for (int ordinal = 0; ordinal < reader.FieldCount; ordinal++)
                row[reader.GetName(ordinal)] = SnapshotValue(reader.GetValue(ordinal));
            result.Add(row);
        }
        return result;
    }

    private static JsonNode? SnapshotValue(object value)
    {
        if (value is DBNull) return null;
        if (value is OracleClob clob) return JsonValue.Create(clob.Value);
        if (value is DateTime date) return JsonValue.Create(date.ToString("O", CultureInfo.InvariantCulture));
        if (value is IFormattable formattable) return JsonValue.Create(formattable.ToString(null, CultureInfo.InvariantCulture));
        return JsonValue.Create(value.ToString());
    }
    private static string FormulaHash(string expression,string resultType)=>CalculoConfiguracionValidation.Hash(expression.Trim()+"|"+resultType.Trim().ToUpperInvariant());
    private static string AuditJson(object code,int version,string state)=>JsonSerializer.Serialize(new{code,version,state});
    private static string AuditFormulaMetadataJson(string code,string nombre,string? descripcion,int versionRow)=>JsonSerializer.Serialize(new{code,nombre,descripcion,versionRow});
    private static async Task<bool> FormulaDraftMatches(OracleConnection c, OracleTransaction tx, long versionId, CrearFormulaVersionDto dto)
    {
        await using var command = Command("SELECT FOV_EXPRESION,FOV_TIPO_RESULTADO,FOV_HASH FROM RL_MR_FORMULA_VERSIONES WHERE FOV_ID=:id AND FOV_ESTADO='DRAFT'", c, tx);
        command.Parameters.Add(P("id", versionId));
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return false;
        string expression = reader.GetString(0).Trim();
        string resultType = reader.GetString(1).Trim().ToUpperInvariant();
        string hash = reader.GetString(2).Trim();
        return string.Equals(expression, dto.Expresion.Trim(), StringComparison.Ordinal)
            && string.Equals(resultType, dto.TipoResultado.Trim().ToUpperInvariant(), StringComparison.Ordinal)
            && string.Equals(hash, FormulaHash(dto.Expresion, dto.TipoResultado), StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<bool> FunctionDraftMatches(OracleConnection c, OracleTransaction tx, long versionId, CrearFuncionVersionDto dto, (string Tipo,string? Handler,string? Dsl,string Signature) normalized)
    {
        await using var command = Command("SELECT FUV_TIPO,FUV_TIPO_RESULTADO,FUV_SIGNATURE_JSON,FUV_DEFINICION_DSL,FUV_HANDLER_KEY,FUV_MIN_ARITY,FUV_MAX_ARITY,FUV_HASH FROM RL_MR_FUNCION_VERSIONES WHERE FUV_ID=:id AND FUV_ESTADO='DRAFT'", c, tx);
        command.Parameters.Add(P("id", versionId));
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return false;
        string type = reader.GetString(0).Trim().ToUpperInvariant();
        string resultType = reader.GetString(1).Trim().ToUpperInvariant();
        string? signature = NullString(reader, 2);
        string? dsl = NullString(reader, 3);
        string? handler = NullString(reader, 4);
        int minArity = reader.GetInt32(5);
        int? maxArity = NullableInt(reader, 6);
        string hash = reader.GetString(7).Trim();
        string expectedHash = CalculoConfiguracionValidation.Hash(string.Join("|", normalized.Tipo, dto.TipoResultado.Trim().ToUpperInvariant(), normalized.Handler, normalized.Dsl, normalized.Signature));
        return string.Equals(type, normalized.Tipo, StringComparison.Ordinal)
            && string.Equals(resultType, dto.TipoResultado.Trim().ToUpperInvariant(), StringComparison.Ordinal)
            && string.Equals(signature?.Trim(), normalized.Signature.Trim(), StringComparison.Ordinal)
            && string.Equals(dsl?.Trim() ?? null, normalized.Dsl?.Trim() ?? null, StringComparison.Ordinal)
            && string.Equals(handler?.Trim() ?? null, normalized.Handler?.Trim() ?? null, StringComparison.Ordinal)
            && minArity == dto.MinArity
            && maxArity == dto.MaxArity
            && string.Equals(hash, expectedHash, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<bool> ParameterDraftMatches(OracleConnection c, OracleTransaction tx, long versionId, CrearParametroVersionDto dto, string type)
    {
        await using var command = Command("SELECT PAV_TIPO,PAV_VALOR_ENTERO,PAV_VALOR_DECIMAL,PAV_VALOR_BOOLEANO,PAV_VALOR_TEXTO,PAV_VALOR_FECHA,PAV_HASH FROM RL_MR_PARAMETRO_VERSIONES WHERE PAV_ID=:id AND PAV_ESTADO='DRAFT'", c, tx);
        command.Parameters.Add(P("id", versionId));
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return false;
        string storedType = reader.GetString(0).Trim().ToUpperInvariant();
        int? integerValue = NullableInt(reader, 1);
        decimal? decimalValue = NullableDecimal(reader, 2);
        bool? booleanValue = NullableBool(reader, 3);
        string? textValue = NullString(reader, 4);
        DateTime? dateValue = NullableDate(reader, 5);
        string hash = reader.GetString(6).Trim();
        string expectedHash = CalculoConfiguracionValidation.ComputeParameterHash(type, dto.ValorEntero, dto.ValorDecimal, dto.ValorBooleano, dto.ValorTexto, dto.ValorFecha);
        return string.Equals(storedType, type, StringComparison.Ordinal)
            && integerValue == dto.ValorEntero
            && decimalValue == dto.ValorDecimal
            && booleanValue == dto.ValorBooleano
            && string.Equals(textValue, dto.ValorTexto, StringComparison.Ordinal)
            && dateValue == dto.ValorFecha
            && string.Equals(hash, expectedHash, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<(long? Id, string? State)> PendingVersion(OracleConnection c, OracleTransaction tx, string table, string idColumn, string foreignColumn, string stateColumn, long masterId)
    {
        await using var command = Command($"SELECT {idColumn},{stateColumn} FROM {table} WHERE {foreignColumn}=:id AND {stateColumn} IN ('DRAFT','IN_REVIEW') ORDER BY {idColumn} FOR UPDATE", c, tx);
        command.Parameters.Add(P("id", masterId));
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return (null, null);
        long id = reader.GetInt64(0);
        string state = reader.GetString(1).Trim().ToUpperInvariant();
        if (await reader.ReadAsync()) throw new InvalidOperationException("Existen múltiples versiones administrativas pendientes; la operación se detuvo para no elegir una de forma arbitraria.");
        return (id, state);
    }
    private static string? NullString(DbDataReader r,int i)=>r.IsDBNull(i)?null:r.GetString(i);
    private static int? NullableInt(DbDataReader r,int i)=>r.IsDBNull(i)?null:Convert.ToInt32(r.GetValue(i),CultureInfo.InvariantCulture);
    private static bool? NullableBool(DbDataReader r,int i)=>r.IsDBNull(i)?null:Convert.ToInt32(r.GetValue(i),CultureInfo.InvariantCulture)==1;
    private static decimal? NullableDecimal(DbDataReader r,int i)=>r.IsDBNull(i)?null:Convert.ToDecimal(r.GetValue(i),CultureInfo.InvariantCulture);
    private static DateTime? NullableDate(DbDataReader r,int i)=>r.IsDBNull(i)?null:r.GetDateTime(i);
}
