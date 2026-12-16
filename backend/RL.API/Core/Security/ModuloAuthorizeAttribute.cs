using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Security.Claims;
using RL.API.Features.Identidad.Persistence;

namespace RL.API.Core.Security;

/// <summary>
/// Valida contra el estado actual de Oracle que el usuario siga activo y tenga
/// asignado al menos uno de los módulos requeridos por el endpoint.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class ModuloAuthorizeAttribute : Attribute, IAsyncAuthorizationFilter
{
    private readonly HashSet<int> _moduloIds;

    public ModuloAuthorizeAttribute(params int[] moduloIds)
    {
        _moduloIds = moduloIds.Where(id => id > 0).ToHashSet();
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        // Los claims del JWT son una fotografía tomada al iniciar/renovar sesión;
        // no bastan para conservar acceso tras una revocación.
        var user = context.HttpContext.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            context.Result = CrearUnauthorized();
            return;
        }

        if (_moduloIds.Count == 0)
        {
            context.Result = CrearServiceUnavailable();
            return;
        }

        if (!long.TryParse(
                user.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var userId)
            || userId <= 0)
        {
            context.Result = CrearUnauthorized();
            return;
        }

        var services = context.HttpContext.RequestServices;
        // The production container already exposes UsuarioRepository through
        // IUsuarioRepository. Test/alternate hosts can register the narrower
        // authorization store directly without replacing identity persistence.
        var store = services.GetService<ICurrentUserAuthorizationStore>()
            ?? services.GetService<IUsuarioRepository>() as ICurrentUserAuthorizationStore;
        var logger = services.GetService<ILogger<ModuloAuthorizeAttribute>>();
        if (store is null)
        {
            logger?.LogError("Current authorization store is unavailable for TraceId {TraceId}.", context.HttpContext.TraceIdentifier);
            context.Result = CrearServiceUnavailable();
            return;
        }

        try
        {
            // Una lectura pequeña por petición evita permisos obsoletos en caché.
            var snapshot = await store.GetCurrentAsync(userId, context.HttpContext.RequestAborted);
            if (snapshot is null || !snapshot.UserIsActive)
            {
                context.Result = CrearUnauthorized();
                return;
            }

            if (!_moduloIds.Any(snapshot.ActiveModuleIds.Contains))
                context.Result = CrearForbidden("No tiene permiso para acceder a este módulo.");
        }
        catch (OperationCanceledException) when (context.HttpContext.RequestAborted.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // No registrar excepción Oracle potencialmente sensible. La respuesta
            // falla cerrada y solo expone un mensaje genérico y un TraceId.
            logger?.LogError(
                "Current authorization lookup failed ({ErrorType}) for TraceId {TraceId}.",
                ex.GetType().Name,
                context.HttpContext.TraceIdentifier);
            context.Result = CrearServiceUnavailable();
        }
    }

    private static UnauthorizedObjectResult CrearUnauthorized() => new(new
    {
        success = false,
        mensaje = "La sesión no está autorizada o ya no se encuentra activa."
    });

    private static ObjectResult CrearForbidden(string mensaje)
    {
        return new ObjectResult(new
        {
            success = false,
            mensaje
        })
        {
            StatusCode = StatusCodes.Status403Forbidden
        };
    }

    private static ObjectResult CrearServiceUnavailable() => new(new
    {
        success = false,
        mensaje = "No fue posible verificar los permisos actuales. Intente nuevamente."
    })
    {
        StatusCode = StatusCodes.Status503ServiceUnavailable
    };
}
