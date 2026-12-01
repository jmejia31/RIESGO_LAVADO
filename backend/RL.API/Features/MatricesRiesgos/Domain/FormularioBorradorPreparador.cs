using System.Text.Json;
using System.Text.Json.Nodes;

namespace RL.API.Features.MatricesRiesgos.Domain;

public static class FormularioBorradorPreparador
{
    public static string PrepararCamposAdministrables(string jsonConfig)
    {
        JsonNode? parsed = JsonNode.Parse(jsonConfig);
        if (parsed is not JsonObject)
        {
            throw new JsonException("La definición del formulario debe ser un objeto JSON.");
        }

        // La preparación de un borrador no es una migración de definición.
        // La semilla institucional se construye únicamente al crear una nueva
        // versión; al clonar, el JSON debe conservar identidad, metadatos,
        // catálogos y vínculos de la versión de origen sin reescrituras.
        return jsonConfig;
    }
}
