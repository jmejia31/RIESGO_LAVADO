using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using System.Text;
using RL.API.Infrastructure.Caching;
using RL.API.Infrastructure.Database;
using RL.API.Infrastructure.Files;
using RL.API.Infrastructure.Health;
using RL.API.Infrastructure.Http;
using RL.API.Infrastructure.RateLimiting;
using RL.API.Infrastructure.Reporting;
using RL.API.Middleware;
using RL.API.Features.Auditoria.Application;
using RL.API.Features.Auditoria.Persistence;
using RL.API.Features.Catalogos.Application;
using RL.API.Features.Catalogos.Persistence;
using RL.API.Features.Configuracion.Application;
using RL.API.Features.Configuracion.Persistence;
using RL.API.Features.Identidad.Application;
using RL.API.Features.Identidad.Integrations.ActiveDirectory;
using RL.API.Features.Identidad.Integrations.Email;
using RL.API.Features.Identidad.Persistence;
using RL.API.Features.Listas.Application;
using RL.API.Features.Listas.Persistence;
using RL.API.Features.MatricesRiesgos.Application;
using RL.API.Features.MatricesRiesgos.Domain;
using RL.API.Features.MatricesRiesgos.Persistence;
using System.Runtime.Versioning;

[assembly: SupportedOSPlatform("windows")]

var builder = WebApplication.CreateBuilder(args);

// Las instancias aisladas pueden escoger una ubicación privada para sus claves;
// si no se configura, ASP.NET Core conserva su repositorio predeterminado.
var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    if (!OperatingSystem.IsWindows())
        throw new InvalidOperationException("DataProtection:KeysPath requiere cifrado DPAPI en este entorno.");

    var resolvedDataProtectionKeysPath = Path.GetFullPath(dataProtectionKeysPath);
    Directory.CreateDirectory(resolvedDataProtectionKeysPath);
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(resolvedDataProtectionKeysPath))
        .ProtectKeysWithDpapi();
}

// Proceso de arranque: configura la bitácora técnica del API antes de registrar servicios.
// Los eventos funcionales y sensibles se registran por RL_AUDITORIA desde los servicios/repositorios.
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/rl-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

builder.Host.UseSerilog();

// Proceso HTTP: habilita controladores y serialización JSON para exponer contratos REST limpios.
builder.Services.AddControllersWithViews()
    .AddNewtonsoftJson(opts =>
    {
        opts.SerializerSettings.ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore;
        opts.SerializerSettings.NullValueHandling     = Newtonsoft.Json.NullValueHandling.Ignore;
    });

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
    // ASP.NET Core conserva el cookie criptográfico separado del request token
    // que Angular lee para enviarlo en el encabezado X-XSRF-TOKEN.
    options.Cookie.Name = "RL-Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.Path = "/api/auth";
});

// Reconciles any evidence file journal entries left by a terminated request or ambiguous Oracle commit.
builder.Services.AddHostedService<DurableFileOperationRecoveryHostedService>();

builder.Services.AddEndpointsApiExplorer();

// Proceso de documentación técnica: Swagger queda preparado para probar endpoints con JWT.
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title       = "RIESGO_LAVADO API",
        Version     = "v1",
        Description = "API para el Sistema de Gestión de Riesgo de Lavado de Activos del IHSS"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization. Ingrese: Bearer {token}",
        Name        = "Authorization",
        In          = ParameterLocation.Header,
        Type        = SecuritySchemeType.ApiKey,
        Scheme      = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

// Proceso de seguridad: valida emisor, audiencia, vigencia y firma del token JWT en cada solicitud protegida.
var jwtSettings = builder.Configuration.GetSection("Jwt");
var secretKey   = Encoding.UTF8.GetBytes(jwtSettings["SecretKey"]!);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer           = true,
            ValidateAudience         = true,
            ValidateLifetime         = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer              = jwtSettings["Issuer"],
            ValidAudience            = jwtSettings["Audience"],
            IssuerSigningKey         = new SymmetricSecurityKey(secretKey),
            ClockSkew                = TimeSpan.Zero
        };
    });

// BE-04: aplica rate limiting por operación sensible. Las solicitudes anónimas se particionan
// por RemoteIpAddress y las autenticadas por identificador de usuario, sin confiar en headers spoofeables.
builder.Services.AddApplicationRateLimiting(builder.Configuration);

// La IP de auditoría sólo acepta headers reenviados desde proxies configurados explícitamente.
builder.Services.Configure<ClientIpOptions>(builder.Configuration.GetSection(ClientIpOptions.SectionName));
builder.Services.AddScoped<IClientIpResolver, ClientIpResolver>();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    var trustedProxies = builder.Configuration.GetSection($"{ClientIpOptions.SectionName}:TrustedProxies")
        .Get<string[]>() ?? Array.Empty<string>();
    foreach (var value in trustedProxies)
    {
        if (System.Net.IPAddress.TryParse(value, out var proxy))
            options.KnownProxies.Add(proxy);
    }
});

// BE-02: caché en memoria solo para lecturas estables con TTL acotado e invalidación explícita.
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IApplicationCache, ApplicationMemoryCache>();
builder.Services.AddSingleton(
    builder.Configuration.GetSection("Caching").Get<ApplicationCacheSettings>()
    ?? new ApplicationCacheSettings());

// Proceso de integración frontend-backend: limita los orígenes permitidos según configuración.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? new[] { "http://localhost:4200" };
if (builder.Environment.IsDevelopment())
{
    var devOrigins = new HashSet<string>(allowedOrigins, StringComparer.OrdinalIgnoreCase)
    {
        "http://localhost:4200",
        "http://localhost:4201",
        "http://127.0.0.1:4200",
        "http://127.0.0.1:4201"
    };
    allowedOrigins = devOrigins.ToArray();
}
builder.Services.AddCors(options =>
{
    options.AddPolicy("RLPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Proceso de infraestructura: registra la conexión Oracle usada por repositorios y servicios.
var databaseConnection = DatabaseProfileResolver.Resolve(builder.Configuration);
Log.Information("DatabaseProfile={DatabaseProfile}", databaseConnection.ProfileName);

builder.Services.AddSingleton<OracleDbContext>(sp =>
    new OracleDbContext(databaseConnection.ConnectionString));
builder.Services.AddSingleton(databaseConnection);

// BE-03: registra readiness con timeout acotado. /healthz no depende de Oracle;
// /readyz usa una consulta mínima de solo lectura y devuelve únicamente estado agregado.
builder.Services.Configure<HealthProbeOptions>(builder.Configuration.GetSection("HealthChecks"));
builder.Services.AddSingleton<ISystemReadinessProbe, OracleReadinessProbe>();

// Proceso de persistencia: registra repositorios responsables de acceso a tablas y consultas Oracle.
builder.Services.AddScoped<IUsuarioRepository, UsuarioRepository>();
builder.Services.AddScoped<ICatalogoRepository, CatalogoRepository>();
builder.Services.AddScoped<IConfiguracionRepository, ConfiguracionRepository>();
builder.Services.AddScoped<IAuditoriaRepository, AuditoriaRepository>();
builder.Services.AddScoped<IListasRepository, ListasRepository>();
builder.Services.AddScoped<MatricesRiesgosRepository>();
// Conserva el registro canónico exigido por el contrato institucional y, a continuación,
// aplica el decorador de hardening como resolución final de IMatricesRiesgosRepository.
builder.Services.AddScoped<IMatricesRiesgosRepository, MatricesRiesgosRepository>();
builder.Services.AddScoped<IFamiliasFormularioLifecycleRepository, FamiliasFormularioLifecycleRepository>();
builder.Services.AddScoped<IMatricesRiesgosRepository, SafeMatricesRiesgosRepository>();
builder.Services.AddScoped<IMatricesRiesgosGestionRepository, MatricesRiesgosGestionRepository>();
builder.Services.AddScoped<IMatricesRiesgosMitigacionRepository, MatricesRiesgosMitigacionRepository>();
builder.Services.AddScoped<IMatricesRiesgosMonitoreoRepository, MatricesRiesgosMonitoreoRepository>();
builder.Services.AddSingleton<InstitutionalProjectionMapper>();
builder.Services.AddScoped<IInstitutionalProjectionReadRepository, InstitutionalProjectionReadRepository>();
builder.Services.AddScoped<IInstitutionalProjectionService, InstitutionalProjectionService>();
builder.Services.AddScoped<IDynamicCanonicalFieldProjectionService, DynamicCanonicalFieldProjectionService>();
builder.Services.AddSingleton<DynamicEvaluationProjectionMapper>();
builder.Services.AddScoped<IDynamicEvaluationProjectionReadRepository, DynamicEvaluationProjectionReadRepository>();
builder.Services.AddScoped<IDynamicEvaluationProjectionService, DynamicEvaluationProjectionService>();
builder.Services.AddScoped<ICalculoConfiguracionRepository, CalculoConfiguracionRepository>();
builder.Services.AddScoped<DbDrivenCalculationRuntimeFactory>();
builder.Services.AddScoped<VersionedCalculationRuntimeService>();

// Proceso de negocio: registra servicios que concentran validaciones, auditoría y reglas funcionales.
builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddScoped<IActivoDirectorioService, ActiveDirectorioService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IAuditoriaService, AuditoriaService>();
builder.Services.AddScoped<ICatalogoService, CatalogoService>();
builder.Services.AddScoped<ConfiguracionService>();
builder.Services.AddScoped<IConfiguracionService, CachedConfiguracionService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IListasService, ListasService>();
builder.Services.AddScoped<IEvidenciasService, EvidenciasService>();
builder.Services.AddScoped<ICoincidenciasService, CoincidenciasService>();
builder.Services.AddScoped<IMatricesRiesgoService, MatricesRiesgoService>();
builder.Services.AddScoped<IFormularioValidador, FormularioValidador>();
builder.Services.AddScoped<MatricesRiesgosAppService>();
builder.Services.AddScoped<IMatricesRiesgosAppService, CachedMatricesRiesgosAppService>();
builder.Services.AddScoped<FamiliasFormularioLifecycleService>();
builder.Services.AddScoped<IMatricesRiesgosGestionService, MatricesRiesgosGestionService>();
builder.Services.AddScoped<IMatricesRiesgosMitigacionService, MatricesRiesgosMitigacionService>();
builder.Services.AddScoped<IMatricesRiesgosMonitoreoService, MatricesRiesgosMonitoreoService>();
builder.Services.AddScoped<ICalculoConfiguracionService, CalculoConfiguracionService>();
builder.Services.AddScoped<IInstitutionalLogoDownloader, InstitutionalLogoDownloader>();
builder.Services.AddScoped<IInstitutionalBrandingResolver, InstitutionalBrandingResolver>();
builder.Services.AddScoped<IMatricesRiesgosReportExportService, MatricesRiesgosReportExportService>();

// Proceso de contexto: permite obtener IP, usuario y datos de solicitud para auditoría.
builder.Services.AddHttpContextAccessor();

var app = builder.Build();

// Debe ejecutarse antes de autenticación, rate limiting y cualquier auditoría que consuma RemoteIpAddress.
app.UseForwardedHeaders();

// Proceso de ejecución HTTP: aplica manejo de errores, routing, CORS, autenticación,
// rate limiting y autorización en un orden explícito para que las políticas por endpoint
// puedan usar identidad autenticada sin debilitar la protección de rutas.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "RIESGO_LAVADO API v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseStaticFiles();
app.UseRouting();
app.UseCors("RLPolicy");
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
app.Run();
