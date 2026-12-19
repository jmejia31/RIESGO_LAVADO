using System;
using System.Globalization;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc;
using RL.API.Features.MatricesRiesgos.Contracts;

namespace RL.API.Core.Security;

/// <summary>
/// Binds the "own records" query mode to the authenticated actor. This is a
/// filter only; endpoint authentication and live module authorization remain
/// enforced by [Authorize] and [ModuloAuthorize].
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class AuthenticatedRegistrarScopeActionFilter : Attribute, IAsyncActionFilter
{
    private const string AllInScopeMode = "TODOS_EN_ALCANCE";
    private const string OwnRecordsMode = "PROPIOS";
    private const string SpecificRegistrarMode = "ESPECIFICO";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (object? argument in context.ActionArguments.Values)
        {
            switch (argument)
            {
                case ConsultaEvaluacionesConsolidadasDto consultaConsolidada:
                    IActionResult? consolidatedResult = ValidarYNormalizarFiltro(
                        context,
                        consultaConsolidada.ModoRegistrador,
                        consultaConsolidada.RegistradorId,
                        id => consultaConsolidada.RegistradorId = id,
                        modo => consultaConsolidada.ModoRegistrador = modo);
                    if (consolidatedResult is not null)
                    {
                        context.Result = consolidatedResult;
                        return;
                    }
                    break;

                case ConsultaEvaluacionPaginadaDto consultaPaginada:
                    IActionResult? pagedResult = ValidarYNormalizarFiltro(
                        context,
                        consultaPaginada.ModoRegistrador,
                        consultaPaginada.RegistradorId,
                        id => consultaPaginada.RegistradorId = id,
                        modo => consultaPaginada.ModoRegistrador = modo);
                    if (pagedResult is not null)
                    {
                        context.Result = pagedResult;
                        return;
                    }
                    break;
            }
        }

        await next();
    }

    private static IActionResult? ValidarYNormalizarFiltro(
        ActionExecutingContext context,
        string? modoRegistrador,
        long? registradorId,
        Action<long?> asignarRegistrador,
        Action<string> asignarModo)
    {
        string modo = string.IsNullOrWhiteSpace(modoRegistrador)
            ? (registradorId.HasValue ? SpecificRegistrarMode : AllInScopeMode)
            : modoRegistrador.Trim().ToUpperInvariant();

        if (modo != AllInScopeMode && modo != OwnRecordsMode && modo != SpecificRegistrarMode)
        {
            return BadRequest();
        }

        if (modo == AllInScopeMode)
        {
            if (registradorId.HasValue) return BadRequest();
            asignarRegistrador(null);
            asignarModo(AllInScopeMode);
            return null;
        }

        if (modo == SpecificRegistrarMode)
        {
            if (!registradorId.HasValue || registradorId.Value <= 0) return BadRequest();
            asignarModo(SpecificRegistrarMode);
            return null;
        }

        if (context.HttpContext.User?.Identity?.IsAuthenticated != true
            || !long.TryParse(
                context.HttpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out long actorId)
            || actorId <= 0)
        {
            return Unauthorized();
        }

        // Deliberately overwrite any registradorId supplied by the client.
        asignarRegistrador(actorId);
        asignarModo(OwnRecordsMode);
        return null;
    }

    private static UnauthorizedObjectResult Unauthorized() => new(new
    {
        success = false,
        mensaje = "La sesión no está autorizada o ya no se encuentra activa."
    });

    private static BadRequestObjectResult BadRequest() => new(new
    {
        success = false,
        mensaje = "El filtro de registrador no es válido."
    });
}
