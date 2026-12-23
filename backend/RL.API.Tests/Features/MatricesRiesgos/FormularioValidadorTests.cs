using System;
using System.Threading.Tasks;
using Xunit;
using RL.API.Features.MatricesRiesgos.Domain;

namespace RL.API.Tests.Features.MatricesRiesgos;

public sealed class FormularioValidadorTests
{
    private readonly FormularioValidador _validador = new();

    private const string ConfigValida = @"
    {
        ""codigoFormulario"": ""TEST_FORM"",
        ""nombreFormulario"": ""Formulario de Prueba"",
        ""secciones"": [
            {
                ""id"": ""sec1"",
                ""titulo"": ""Sección 1"",
                ""campos"": [
                    { ""id"": ""campo_texto"", ""etiqueta"": ""Texto"", ""tipo"": ""texto"", ""obligatorio"": true },
                    { ""id"": ""campo_num"", ""etiqueta"": ""Número"", ""tipo"": ""numero"", ""obligatorio"": false },
                    { ""id"": ""campo_regex"", ""etiqueta"": ""Regex"", ""tipo"": ""texto"", ""obligatorio"": false, ""regexValidacion"": ""^[A-Z]{3}-\\d{3}$"" }
                ]
            }
        ]
    }";

    [Fact]
    public async Task ValidarDefinicionPublicable_IdentidadCompartidaEntreCampos_RetornaError()
    {
        const string config = """
        {
          "codigoFormulario": "COLISION_IDENTIDAD",
          "nombreFormulario": "Prueba de colisiones",
          "secciones": [
            {
              "clave": "sec1",
              "titulo": "Sección 1",
              "campos": [
                { "clave": "campo_a", "rutaDatos": "identidad_compartida", "etiqueta": "Campo A", "tipo": "texto" },
                { "clave": "campo_b", "rutaDatos": "identidad_compartida", "etiqueta": "Campo B", "tipo": "texto" }
              ]
            }
          ]
        }
        """;

        var result = await _validador.ValidarDefinicionPublicableAsync(config);

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Mensaje.Contains("colisiona con el campo 'campo_a'"));
    }

    [Fact]
    public async Task ValidarRespuestas_ConfigNula_RetornaError()
    {
        var result = await _validador.ValidarRespuestasAsync("{}", "");
        
        Assert.False(result.Valido);
        Assert.Contains(result.Errores, e => e.Campo == "Configuracion");
    }

    [Fact]
    public async Task ValidarRespuestas_RespuestasVacias_CamposObligatorios_RetornaError()
    {
        // El campo 'campo_texto' es obligatorio y no está presente
        var result = await _validador.ValidarRespuestasAsync("{}", ConfigValida);
        
        Assert.False(result.Valido);
        Assert.Contains(result.Errores, e => e.Campo == "campo_texto" && e.Mensaje.Contains("obligatorio"));
    }

    [Fact]
    public async Task ValidarRespuestas_BorradorParcial_PermiteRequeridosPendientes()
    {
        var result = await _validador.ValidarRespuestasAsync(
            "{}",
            ConfigValida,
            permitirObligatoriosPendientes: true);

        Assert.True(result.Valido);
        Assert.Empty(result.Errores);
        Assert.Equal(new[] { "campo_texto" }, result.ObligatoriosPendientes);
    }

    [Fact]
    public async Task ValidarRespuestas_BorradorParcial_SigueRechazandoDatosEstructuralmenteInvalidos()
    {
        var result = await _validador.ValidarRespuestasAsync(
            """{"campo_num":"no-es-numero","campo_sucio":"no-permitido"}""",
            ConfigValida,
            permitirObligatoriosPendientes: true);

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Campo == "campo_num");
        Assert.Contains(result.Errores, error => error.Campo == "campo_sucio");
        Assert.Equal(new[] { "campo_texto" }, result.ObligatoriosPendientes);
    }

    [Fact]
    public async Task ValidarRespuestas_RespuestasValidas_RetornaOk()
    {
        var respuestas = @"{
            ""campo_texto"": ""Hola mundo"",
            ""campo_num"": 123.45,
            ""campo_regex"": ""ABC-123""
        }";

        var result = await _validador.ValidarRespuestasAsync(respuestas, ConfigValida);
        
        Assert.True(result.Valido);
        Assert.Empty(result.Errores);
    }

    [Fact]
    public async Task ValidarRespuestas_CamposSucios_RetornaError()
    {
        // 'campo_sucio' no está definido en el esquema
        var respuestas = @"{
            ""campo_texto"": ""Hola"",
            ""campo_sucio"": ""Basura""
        }";

        var result = await _validador.ValidarRespuestasAsync(respuestas, ConfigValida);
        
        Assert.False(result.Valido);
        Assert.Contains(result.Errores, e => e.Campo == "campo_sucio" && e.Mensaje.Contains("no está definida"));
    }

    [Fact]
    public async Task ValidarRespuestas_TiposDeDatosIncorrectos_RetornaError()
    {
        // 'campo_num' debe ser un número pero se envía un string que no parsea
        var respuestas = @"{
            ""campo_texto"": ""Hola"",
            ""campo_num"": ""no-un-numero""
        }";

        var result = await _validador.ValidarRespuestasAsync(respuestas, ConfigValida);
        
        Assert.False(result.Valido);
        Assert.Contains(result.Errores, e => e.Campo == "campo_num" && e.Mensaje.Contains("numérico"));
    }

    [Fact]
    public async Task ValidarRespuestas_RegexInvalido_RetornaError()
    {
        // 'campo_regex' no cumple con el formato
        var respuestas = @"{
            ""campo_texto"": ""Hola"",
            ""campo_regex"": ""abc-12""
        }";

        var result = await _validador.ValidarRespuestasAsync(respuestas, ConfigValida);
        
        Assert.False(result.Valido);
        Assert.Contains(result.Errores, e => e.Campo == "campo_regex" && e.Mensaje.Contains("formato requerido"));
    }

    [Fact]
    public async Task ValidarRespuestas_RegexConfigIncorrecta_RetornaError()
    {
        // Expresión regular con sintaxis rota en la plantilla del formulario
        const string configRegexRota = @"
        {
            ""secciones"": [
                {
                    ""campos"": [
                        { ""id"": ""c1"", ""etiqueta"": ""C1"", ""tipo"": ""texto"", ""obligatorio"": false, ""regexValidacion"": ""["" }
                    ]
                }
            ]
        }";

        var respuestas = @"{ ""c1"": ""valor"" }";
        var result = await _validador.ValidarRespuestasAsync(respuestas, configRegexRota);

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, e => e.Campo == "c1" && e.Mensaje.Contains("Expresión regular de validación inválida"));
    }

    [Fact]
    public async Task ObtenerCamposDefinidos_SeccionesNoEsArray_RetornaVacio()
    {
        // Secciones es un objeto, no un array
        const string config = @"{ ""secciones"": {} }";
        var result = await _validador.ValidarRespuestasAsync("{}", config);
        // Debe ser válido porque no hay campos declarados/requeridos
        Assert.True(result.Valido);
    }

    [Fact]
    public async Task ObtenerCamposDefinidos_CamposNoEsArray_RetornaVacio()
    {
        // Campos es un objeto, no un array
        const string config = @"{
            ""secciones"": [
                { ""campos"": {} }
            ]
        }";
        var result = await _validador.ValidarRespuestasAsync("{}", config);
        Assert.True(result.Valido);
    }

    [Fact]
    public async Task ObtenerCamposDefinidos_CampoSinId_IgnoraCampo()
    {
        // El campo no tiene la propiedad ID
        const string config = @"{
            ""secciones"": [
                {
                    ""campos"": [
                        { ""etiqueta"": ""Sin Id"", ""tipo"": ""texto"", ""obligatorio"": true }
                    ]
                }
            ]
        }";
        var result = await _validador.ValidarRespuestasAsync("{}", config);
        Assert.True(result.Valido); // No hay errores porque el campo sin ID se ignora en la definición
    }

    [Fact]
    public async Task ObtenerCamposDefinidos_CampoConIdVacio_IgnoraCampo()
    {
        const string config = @"{
            ""secciones"": [
                {
                    ""campos"": [
                        { ""id"": "" "", ""etiqueta"": ""Vacio"", ""tipo"": ""texto"", ""obligatorio"": true }
                    ]
                }
            ]
        }";
        var result = await _validador.ValidarRespuestasAsync("{}", config);
        Assert.True(result.Valido);
    }

    [Fact]
    public async Task ObtenerCamposDefinidos_CampoSinEtiqueta_UsaIdComoEtiqueta()
    {
        const string config = @"{
            ""secciones"": [
                {
                    ""campos"": [
                        { ""id"": ""c1"", ""tipo"": ""texto"", ""obligatorio"": true }
                    ]
                }
            ]
        }";
        var result = await _validador.ValidarRespuestasAsync("{}", config);
        Assert.False(result.Valido);
        // Debe usar 'c1' como etiqueta en el mensaje
        Assert.Contains(result.Errores, e => e.Campo == "c1" && e.Mensaje.Contains("'c1' es obligatorio"));
    }

    [Fact]
    public async Task ObtenerCamposDefinidos_CampoSinTipo_UsaTextoComoTipo()
    {
        const string config = @"{
            ""secciones"": [
                {
                    ""campos"": [
                        { ""id"": ""c1"", ""obligatorio"": true }
                    ]
                }
            ]
        }";
        var result = await _validador.ValidarRespuestasAsync(@"{ ""c1"": 123 }", config);
        // Dado que por defecto el tipo es 'texto' y se envía un número, debe dar error de tipo texto
        Assert.False(result.Valido);
        Assert.Contains(result.Errores, e => e.Campo == "c1" && e.Mensaje.Contains("debe ser de tipo texto"));
    }

    [Fact]
    public async Task ValidarRespuestas_CampoNumericoComoStringValido_ValidaCorrectamente()
    {
        const string config = @"{
            ""secciones"": [
                {
                    ""campos"": [
                        { ""id"": ""c1"", ""tipo"": ""numero"", ""obligatorio"": true }
                    ]
                }
            ]
        }";
        // Se envía un número en string
        var result = await _validador.ValidarRespuestasAsync(@"{ ""c1"": ""123.45"" }", config);
        Assert.True(result.Valido);
    }

    [Fact]
    public async Task ObtenerCamposDefinidos_EstructuraJsonTotalmenteInvalida_RetornaVacio()
    {
        // El JSON raíz no es un objeto, sino un array
        const string config = @"[]";
        var result = await _validador.ValidarRespuestasAsync("{}", config);
        Assert.True(result.Valido);
    }

    [Fact]
    public async Task ValidarRespuestas_TipoTextoLargo_ValidaCorrectamente()
    {
        const string config = @"{
            ""secciones"": [
                {
                    ""campos"": [
                        { ""id"": ""c1"", ""tipo"": ""texto-largo"", ""obligatorio"": true }
                    ]
                }
            ]
        }";
        var result = await _validador.ValidarRespuestasAsync(@"{ ""c1"": ""Un texto muy largo de prueba"" }", config);
        Assert.True(result.Valido);
    }

    [Fact]
    public async Task ValidarRespuestas_TipoTextoLargoConTipoIncorrecto_RetornaError()
    {
        const string config = @"{
            ""secciones"": [
                {
                    ""campos"": [
                        { ""id"": ""c1"", ""tipo"": ""texto-largo"", ""obligatorio"": true }
                    ]
                }
            ]
        }";
        // Se envía un boolean en vez de texto
        var result = await _validador.ValidarRespuestasAsync(@"{ ""c1"": true }", config);
        Assert.False(result.Valido);
        Assert.Contains(result.Errores, e => e.Campo == "c1" && e.Mensaje.Contains("debe ser de tipo texto"));
    }

    [Fact]
    public async Task ValidarRespuestas_TipoCatalogoValido_RetornaValido()
    {
        const string config = @"{
            ""secciones"": [
                {
                    ""campos"": [
                        { ""id"": ""c1"", ""tipo"": ""catalogo"", ""obligatorio"": true }
                    ]
                }
            ]
        }";
        // Catalogo espera un número entero (ID)
        var result = await _validador.ValidarRespuestasAsync(@"{ ""c1"": 45 }", config);
        Assert.True(result.Valido);
    }

    [Fact]
    public async Task ValidarRespuestas_TipoCatalogoInvalido_RetornaError()
    {
        const string config = @"{
            ""secciones"": [
                {
                    ""campos"": [
                        { ""id"": ""c1"", ""tipo"": ""catalogo"", ""obligatorio"": true }
                    ]
                }
            ]
        }";
        // Catalogo con tipo no primitivo ni string/numero (un booleano o lista)
        var result = await _validador.ValidarRespuestasAsync(@"{ ""c1"": true }", config);
        Assert.False(result.Valido);
        Assert.Contains(result.Errores, e => e.Campo == "c1" && e.Mensaje.Contains("texto o número"));
    }

    [Fact]
    public async Task ValidarRespuestas_TipoCatalogoMultipleValido_RetornaValido()
    {
        const string config = @"{
            ""secciones"": [
                {
                    ""campos"": [
                        { ""id"": ""c1"", ""tipo"": ""catalogo-multiple"", ""obligatorio"": true }
                    ]
                }
            ]
        }";
        // Espera un array de números enteros
        var result = await _validador.ValidarRespuestasAsync(@"{ ""c1"": [1, 2, 3] }", config);
        Assert.True(result.Valido);
    }

    [Fact]
    public async Task ValidarRespuestas_TipoCatalogoMultipleNoArray_RetornaError()
    {
        const string config = @"{
            ""secciones"": [
                {
                    ""campos"": [
                        { ""id"": ""c1"", ""tipo"": ""catalogo-multiple"", ""obligatorio"": true }
                    ]
                }
            ]
        }";
        // Se envía un entero plano en vez de array
        var result = await _validador.ValidarRespuestasAsync(@"{ ""c1"": 1 }", config);
        Assert.False(result.Valido);
        Assert.Contains(result.Errores, e => e.Campo == "c1" && e.Mensaje.Contains("lista de enteros"));
    }

    [Fact]
    public async Task ValidarRespuestas_TipoCatalogoMultipleElementosNoEnteros_RetornaError()
    {
        const string config = @"{
            ""secciones"": [
                {
                    ""campos"": [
                        { ""id"": ""c1"", ""tipo"": ""catalogo-multiple"", ""obligatorio"": true }
                    ]
                }
            ]
        }";
        // Array contiene elementos que no son números (un boolean)
        var result = await _validador.ValidarRespuestasAsync(@"{ ""c1"": [1, ""dos"", 3] }", config);
        Assert.False(result.Valido);
        Assert.Contains(result.Errores, e => e.Campo == "c1" && e.Mensaje.Contains("deben ser números enteros"));
    }
    [Fact]
    public async Task ValidarDefinicion_SelectorConValorManual_ValidaContrato()
    {
        const string config = """
        {
          "secciones":[{
            "clave":"identificacion",
            "titulo":"Identificación",
            "campos":[{
              "clave":"dueno_riesgo",
              "etiqueta":"Responsable o dueño del riesgo (área responsable)",
              "tipo":"selector-catalogo",
              "codigoCatalogo":"MR_AREA_RESPONSABLE",
              "permiteValorManual":true,
              "obligatorio":true
            }]
          }],
          "catalogos":[{
            "codigo":"MR_AREA_RESPONSABLE",
            "nombre":"Áreas responsables",
            "elementos":[{"codigo":"GTIC","valor":"Gerencia de Tecnología","orden":1}]
          }]
        }
        """;

        var result = await _validador.ValidarDefinicionPublicableAsync(config);

        Assert.True(result.Valido);
        Assert.Empty(result.Errores);
    }

    [Fact]
    public async Task ValidarRespuestas_SelectorConValorManual_AceptaAreaFueraDelCatalogo()
    {
        const string config = """
        {
          "secciones":[{
            "clave":"identificacion",
            "titulo":"Identificación",
            "campos":[{
              "clave":"dueno_riesgo",
              "etiqueta":"Responsable o dueño del riesgo",
              "tipo":"selector-catalogo",
              "codigoCatalogo":"MR_AREA_RESPONSABLE",
              "permiteValorManual":true,
              "obligatorio":true
            }]
          }],
          "catalogos":[{
            "codigo":"MR_AREA_RESPONSABLE",
            "nombre":"Áreas responsables",
            "elementos":[{"codigo":"GTIC","valor":"Gerencia de Tecnología","orden":1}]
          }]
        }
        """;

        var result = await _validador.ValidarRespuestasAsync(
            """{"dueno_riesgo":"Área responsable escrita manualmente"}""",
            config);

        Assert.True(result.Valido);
        Assert.Empty(result.Errores);
    }

    [Fact]
    public async Task ValidarRespuestas_SelectorSinValorManual_RechazaValorFueraDelCatalogo()
    {
        const string config = """
        {
          "secciones":[{
            "clave":"identificacion",
            "titulo":"Identificación",
            "campos":[{
              "clave":"respuesta_riesgo",
              "etiqueta":"Respuesta al riesgo",
              "tipo":"selector-catalogo",
              "codigoCatalogo":"MR_RESPUESTA_RIESGO",
              "obligatorio":true
            }]
          }],
          "catalogos":[{
            "codigo":"MR_RESPUESTA_RIESGO",
            "nombre":"Respuestas",
            "elementos":[{"codigo":"MITIGAR","valor":"Mitigar","orden":1}]
          }]
        }
        """;

        var result = await _validador.ValidarRespuestasAsync(
            """{"respuesta_riesgo":"OTRA"}""",
            config);

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, e => e.Campo == "respuesta_riesgo");
    }

    [Fact]
    public async Task ValidarDefinicion_CampoCanonicoAreaTextualInicial_NoExigeSnapshot()
    {
        const string config = """
        {
          "secciones":[{
            "clave":"identificacion",
            "titulo":"Identificación",
            "campos":[{
              "clave":"area_principal",
              "etiqueta":"Área",
              "tipo":"texto",
              "campoCanonicoId":3,
              "claveCanonica":"area",
              "fuenteInstitucional":"EVALUATION",
              "atributoInstitucional":"RL_MR_EVALUACIONES_RIESGO.EVA_DATOS_JSON -> area_principal",
              "fuenteVinculada":"RL_MR_EVALUACIONES_RIESGO.EVA_DATOS_JSON -> area_principal",
              "cardinalidad":"1:1",
              "modoInstitucional":"INPUT",
              "tipoDatoInstitucional":"CATALOG",
              "condicionalidad":"APPLIES_ALWAYS",
              "obligatorio":true,
              "soloLectura":false,
              "persistirRespuesta":true,
              "permiteValorManual":false
            }]
          }],
          "catalogos":[]
        }
        """;

        var result = await _validador.ValidarDefinicionPublicableAsync(config);

        Assert.True(result.Valido);
        Assert.Empty(result.Errores);

        string selectorConfig = config
            .Replace("\"tipo\":\"texto\"", "\"tipo\":\"selector-catalogo\"", StringComparison.Ordinal)
            .Replace("\"permiteValorManual\":false", "\"permiteValorManual\":false,\"codigoCatalogo\":\"MR_AREA_PRINCIPAL\"", StringComparison.Ordinal)
            .Replace("\"catalogos\":[]", "\"catalogos\":[{\"codigo\":\"MR_AREA_PRINCIPAL\",\"nombre\":\"Áreas principales\",\"elementos\":[]}]", StringComparison.Ordinal);
        var selectorResult = await _validador.ValidarDefinicionPublicableAsync(selectorConfig);
        Assert.True(selectorResult.Valido, string.Join("; ", selectorResult.Errores.Select(error => error.Mensaje)));
    }

    [Fact]
    public async Task ValidarDefinicion_CampoCanonicoEfectividad_RechazaSnapshotAreaAunqueExista()
    {
        const string config = """
        {
          "secciones":[{"clave":"controles","titulo":"Controles","campos":[{
            "clave":"escala_detectivo","etiqueta":"Escala de efectividad de control(es) detectivo(s)",
            "tipo":"selector-catalogo","campoCanonicoId":25,"claveCanonica":"escalaControlDetectivo",
            "fuenteInstitucional":"CONTROLS",
            "atributoInstitucional":"RL_MR_EVALUACIONES.EVA_DATA_JSON -> escala_detectivo",
            "cardinalidad":"1:1","modoInstitucional":"INPUT","tipoDatoInstitucional":"CATALOG",
            "condicionalidad":"ONLY_WHEN_DETECTIVE_CONTROL_EXISTS","obligatorio":false,
            "soloLectura":false,"persistirRespuesta":true,"codigoCatalogo":"AREA"
          }]}],
          "catalogos":[{"codigo":"AREA","nombre":"Áreas","elementos":[{"codigo":"G-IVM","valor":"Área institucional","orden":1}]}]
        }
        """;

        var result = await _validador.ValidarDefinicionPublicableAsync(config);

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Campo == "escala_detectivo"
            && error.Mensaje.Contains("no es compatible", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(21)]
    [InlineData(25)]
    [InlineData(29)]
    public void CatalogoCanonicoEfectividad_RechazaAreaEnLosTresTiposDeControl(long campoCanonicoId)
    {
        Assert.False(MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(campoCanonicoId, "AREA"));
        Assert.True(MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(campoCanonicoId, "MR_EFECTIVIDAD_CONTROL"));
        Assert.True(MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(campoCanonicoId, "MR_EFECTIVIDAD_CONTROLES"));
    }

    [Theory]
    [InlineData(3, "MR_AREA_PRINCIPAL")]
    [InlineData(4, "MR_AREA_CONSOLIDADA")]
    [InlineData(5, "MR_TIPO_RIESGO")]
    [InlineData(10, "MR_FRECUENCIA_1_5")]
    [InlineData(11, "MR_IMPACTO_1_5")]
    [InlineData(15, "MR_REGIMEN_AFECTADO")]
    [InlineData(39, "MR_RESPUESTA_RIESGO")]
    public void CatalogoCanonico_AceptaIdentidadDeclaradaPorContrato(long campoCanonicoId, string codigoCatalogo)
    {
        Assert.True(MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(campoCanonicoId, codigoCatalogo));
    }

    [Fact]
    public void CatalogoCanonico_Campo14SoloEsCompatibleConIdentidadExactaMrAreaResponsable()
    {
        Assert.True(MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(14, "MR_AREA_RESPONSABLE"));
        Assert.False(MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(14, "MR_AREA_PRINCIPAL"));
        Assert.False(MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(14, "AREA"));
        Assert.False(MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(14, "mr_area_responsable"));
        Assert.False(MatrizRiesgosCatalogoCanonico.EsCatalogoCompatibleConCampo(3, "MR_AREA_RESPONSABLE"));
    }

    [Fact]
    public async Task ValidarDefinicion_CampoCanonicoArea_RechazaCapturaManualYContratoIncompleto()
    {
        const string config = """
        {
          "secciones":[{
            "clave":"identificacion",
            "titulo":"Identificación",
            "campos":[{
              "clave":"area_principal",
              "etiqueta":"Área",
              "tipo":"selector-catalogo",
              "campoCanonicoId":3,
              "obligatorio":false,
              "soloLectura":true,
              "permiteValorManual":true,
              "codigoCatalogo":"AREA"
            }]
          }],
          "catalogos":[{"codigo":"AREA","nombre":"Áreas","elementos":[{"codigo":"G-IVM","valor":"Área","orden":1}]}]
        }
        """;

        var result = await _validador.ValidarDefinicionPublicableAsync(config);

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Campo == "area_principal" && error.Mensaje.Contains("obligatorio"));
        Assert.Contains(result.Errores, error => error.Campo == "area_principal" && error.Mensaje.Contains("solo lectura"));
        Assert.Contains(result.Errores, error => error.Campo == "area_principal" && error.Mensaje.Contains("manual"));
    }

    [Fact]
    public async Task ValidarRespuestas_EscalasInherentes_AceptaEnterosDelCatalogoYRechazaFueraDeRango()
    {
        const string config = """
        {
          "secciones":[{
            "clave":"riesgo_inherente",
            "titulo":"Riesgo inherente",
            "campos":[
              {"clave":"frecuencia_inherente","etiqueta":"Frecuencia","tipo":"selector-catalogo","codigoCatalogo":"MR_FRECUENCIA_1_5","obligatorio":true},
              {"clave":"impacto_inherente","etiqueta":"Impacto","tipo":"selector-catalogo","codigoCatalogo":"MR_IMPACTO_1_5","obligatorio":true}
            ]
          }],
          "catalogos":[
            {"codigo":"MR_FRECUENCIA_1_5","nombre":"Frecuencia","elementos":[{"codigo":"1","valor":"1","orden":1},{"codigo":"2","valor":"2","orden":2},{"codigo":"3","valor":"3","orden":3},{"codigo":"4","valor":"4","orden":4},{"codigo":"5","valor":"5","orden":5}]},
            {"codigo":"MR_IMPACTO_1_5","nombre":"Impacto","elementos":[{"codigo":"1","valor":"1","orden":1},{"codigo":"2","valor":"2","orden":2},{"codigo":"3","valor":"3","orden":3},{"codigo":"4","valor":"4","orden":4},{"codigo":"5","valor":"5","orden":5}]}
          ]
        }
        """;

        FormularioValidationResult valido = await _validador.ValidarRespuestasAsync(
            "{\"frecuencia_inherente\":1,\"impacto_inherente\":5}", config);
        FormularioValidationResult invalido = await _validador.ValidarRespuestasAsync(
            "{\"frecuencia_inherente\":0,\"impacto_inherente\":6}", config);

        Assert.True(valido.Valido, string.Join(" | ", valido.Errores.Select(e => e.Mensaje)));
        Assert.False(invalido.Valido);
        Assert.Equal(2, invalido.Errores.Count);
    }

    [Fact]
    public async Task ValidarDefinicion_AceptaCampoFormulaConVinculacionCentralVersionada()
    {
        const string config = """
        {
          "secciones":[{"clave":"riesgo","titulo":"Riesgo","campos":[
            {"clave":"frecuencia_inherente","etiqueta":"Frecuencia","tipo":"numero"},
            {"clave":"impacto_inherente","etiqueta":"Impacto","tipo":"numero"},
            {"clave":"valor_riesgo_inherente","etiqueta":"VRI","tipo":"formula","formulaVersionId":101,"formulaCodigo":"F01_VALOR_RIESGO_INHERENTE","formulaVersion":1}
          ]}]
        }
        """;

        FormularioDefinitionValidationResult result = await _validador.ValidarDefinicionPublicableAsync(config);

        Assert.True(result.Valido, string.Join(" | ", result.Errores.Select(error => error.Mensaje)));
    }

    [Fact]
    public async Task ValidarDefinicion_AceptaCampo32ComoProyeccionInstitucional1N()
    {
        const string config = """
        {
          "secciones":[{"clave":"controles","titulo":"Controles","campos":[
            {"clave":"nivel_automatizacion_controles","etiqueta":"Nivel de Automatización de los Controles","tipo":"controles-vinculados","campoCanonicoId":32,"fuenteVinculada":"RL_MR_CONTROLES_RIESGO.CON_AUTOMATIZACION","cardinalidad":"1:N","obligatorio":false,"soloLectura":true,"persistirRespuesta":false}
          ]}]
        }
        """;

        var result = await _validador.ValidarDefinicionPublicableAsync(config);

        Assert.True(result.Valido, string.Join(" | ", result.Errores.Select(error => error.Mensaje)));
    }

    [Fact]
    public async Task ValidarRespuestas_RechazaRespuestaEscalarDelCampo32()
    {
        const string config = """
        {
          "secciones":[{"clave":"controles","titulo":"Controles","campos":[
            {"clave":"nivel_automatizacion_controles","etiqueta":"Nivel de Automatización de los Controles","tipo":"controles-vinculados","campoCanonicoId":32,"fuenteVinculada":"RL_MR_CONTROLES_RIESGO.CON_AUTOMATIZACION","cardinalidad":"1:N","obligatorio":false,"soloLectura":true,"persistirRespuesta":false}
          ]}]
        }
        """;

        var result = await _validador.ValidarRespuestasAsync(
            "{\"nivel_automatizacion_controles\":\"Manual\"}", config);

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Campo == "nivel_automatizacion_controles" && error.Mensaje.Contains("no admite respuestas escalares"));
    }

    [Fact]
    public async Task ValidarDefinicion_AceptaCampos40Al49ComoProyeccionesInstitucionales()
    {
        var campos = string.Join(",", Enumerable.Range(40, 10).Select(CampoMitigacionJson));
        var config = $"{{\"secciones\":[{{\"clave\":\"mitigacion\",\"titulo\":\"Mitigación\",\"campos\":[{campos}]}}]}}";

        var result = await _validador.ValidarDefinicionPublicableAsync(config);

        Assert.True(result.Valido, string.Join(" | ", result.Errores.Select(error => error.Mensaje)));
    }

    [Fact]
    public async Task ValidarDefinicion_AceptaEtiquetaVisiblePersonalizadaSinAlterarContratoDeVinculo()
    {
        const string config = """
        {
          "secciones":[{"clave":"mitigacion","titulo":"Mitigación","campos":[
            {"clave":"plan_fecha_inicio","etiqueta":"Inicio del plan","etiquetaCanonica":"Fecha inicio","tipo":"mitigacion-vinculada","campoCanonicoId":46,"fuenteVinculada":"RL_MR_PLANES.PLA_FECHA_INICIO","cardinalidad":"1:N","obligatorio":false,"soloLectura":true,"persistirRespuesta":false,"descripcion":"Fecha operacional","textoAyuda":"Se obtiene del plan","orden":4,"anchoColumnas":2}
          ]}]
        }
        """;

        FormularioDefinitionValidationResult result = await _validador.ValidarDefinicionPublicableAsync(config);

        Assert.True(result.Valido, string.Join(" | ", result.Errores.Select(error => error.Mensaje)));
    }

    [Fact]
    public async Task ValidarDefinicion_RechazaAlteracionDeEtiquetaCanonicaAunqueLaVisibleSeaPermitida()
    {
        const string config = """
        {
          "secciones":[{"clave":"mitigacion","titulo":"Mitigación","campos":[
            {"clave":"plan_fecha_inicio","etiqueta":"Inicio del plan","etiquetaCanonica":"Fuente adulterada","tipo":"mitigacion-vinculada","campoCanonicoId":46,"fuenteVinculada":"RL_MR_PLANES.PLA_FECHA_INICIO","cardinalidad":"1:N","obligatorio":false,"soloLectura":true,"persistirRespuesta":false}
          ]}]
        }
        """;

        FormularioDefinitionValidationResult result = await _validador.ValidarDefinicionPublicableAsync(config);

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Mensaje.Contains("etiqueta canónica"));
    }

    [Fact]
    public async Task ValidarDefinicion_AceptaEtiquetaVisiblePersonalizadaParaCampo32()
    {
        const string config = """
        {
          "secciones":[{"clave":"controles","titulo":"Controles","campos":[
            {"clave":"nivel_automatizacion_controles","etiqueta":"Automatización por control","etiquetaCanonica":"Nivel de Automatización de los Controles","tipo":"controles-vinculados","campoCanonicoId":32,"fuenteVinculada":"RL_MR_CONTROLES_RIESGO.CON_AUTOMATIZACION","cardinalidad":"1:N","obligatorio":false,"soloLectura":true,"persistirRespuesta":false}
          ]}]
        }
        """;

        FormularioDefinitionValidationResult result = await _validador.ValidarDefinicionPublicableAsync(config);

        Assert.True(result.Valido, string.Join(" | ", result.Errores.Select(error => error.Mensaje)));
    }

    [Fact]
    public async Task ValidarRespuestas_RechazaRespuestaEscalarDeCampo40()
    {
        var config = $"{{\"secciones\":[{{\"clave\":\"mitigacion\",\"titulo\":\"Mitigación\",\"campos\":[{CampoMitigacionJson(40)}]}}]}}";

        var result = await _validador.ValidarRespuestasAsync(
            "{\"plan_mitigacion_descripcion\":\"no debe persistir\"}", config);

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Campo == "plan_mitigacion_descripcion" && error.Mensaje.Contains("no admite respuestas escalares"));
    }

    [Fact]
    public async Task ValidarDefinicion_CampoCanonico14Dueno_AlternaTextoYSelectorConMrAreaResponsableYManual()
    {
        const string textoConfig = """
        {
          "secciones":[{
            "clave":"identificacion",
            "titulo":"Identificación",
            "campos":[{
              "clave":"dueno_riesgo",
              "etiqueta":"Responsable o dueño del riesgo",
              "tipo":"texto",
              "campoCanonicoId":14,
              "claveCanonica":"duenoRiesgo",
              "fuenteInstitucional":"EVALUATION",
              "atributoInstitucional":"RL_MR_EVALUACIONES.EVA_DATA_JSON -> dueno_riesgo",
              "fuenteVinculada":"RL_MR_EVALUACIONES.EVA_DATA_JSON -> dueno_riesgo",
              "cardinalidad":"1:1",
              "modoInstitucional":"INPUT",
              "tipoDatoInstitucional":"TEXT",
              "condicionalidad":"APPLIES_ALWAYS",
              "obligatorio":true,
              "soloLectura":false,
              "persistirRespuesta":true
            }]
          }],
          "catalogos":[]
        }
        """;

        var textoResult = await _validador.ValidarDefinicionPublicableAsync(textoConfig);
        Assert.True(textoResult.Valido, string.Join("; ", textoResult.Errores.Select(error => error.Mensaje)));

        string selectorStrictConfig = textoConfig
            .Replace("\"tipo\":\"texto\"", "\"tipo\":\"selector-catalogo\",\"codigoCatalogo\":\"MR_AREA_RESPONSABLE\"", StringComparison.Ordinal)
            .Replace("\"catalogos\":[]", "\"catalogos\":[{\"codigo\":\"MR_AREA_RESPONSABLE\",\"nombre\":\"Áreas responsables\",\"elementos\":[{\"codigo\":\"GTIC\",\"valor\":\"Gerencia de Tecnología\",\"orden\":1}]}]", StringComparison.Ordinal);
        var strictResult = await _validador.ValidarDefinicionPublicableAsync(selectorStrictConfig);
        Assert.True(strictResult.Valido, string.Join("; ", strictResult.Errores.Select(error => error.Mensaje)));

        string selectorManualConfig = selectorStrictConfig
            .Replace("\"persistirRespuesta\":true", "\"persistirRespuesta\":true,\"permiteValorManual\":true", StringComparison.Ordinal);
        var manualResult = await _validador.ValidarDefinicionPublicableAsync(selectorManualConfig);
        Assert.True(manualResult.Valido, string.Join("; ", manualResult.Errores.Select(error => error.Mensaje)));

        var manualAnswerResult = await _validador.ValidarRespuestasAsync(
            """{"dueno_riesgo":"Oficialía de Cumplimiento (manual)"}""",
            selectorManualConfig);
        Assert.True(manualAnswerResult.Valido, string.Join("; ", manualAnswerResult.Errores.Select(error => error.Mensaje)));

        var wrongCatalogResult = await _validador.ValidarDefinicionPublicableAsync(
            selectorStrictConfig
                .Replace("\"codigoCatalogo\":\"MR_AREA_RESPONSABLE\"", "\"codigoCatalogo\":\"MR_AREA_PRINCIPAL\"", StringComparison.Ordinal)
                .Replace("\"codigo\":\"MR_AREA_RESPONSABLE\"", "\"codigo\":\"MR_AREA_PRINCIPAL\"", StringComparison.Ordinal));
        Assert.False(wrongCatalogResult.Valido);

        var missingSnapshotResult = await _validador.ValidarDefinicionPublicableAsync(
            textoConfig.Replace("\"tipo\":\"texto\"", "\"tipo\":\"selector-catalogo\",\"codigoCatalogo\":\"MR_AREA_RESPONSABLE\"", StringComparison.Ordinal));
        Assert.False(missingSnapshotResult.Valido);

        var conflictConfig = selectorStrictConfig.Replace(
            "\"codigoCatalogo\":\"MR_AREA_RESPONSABLE\"",
            "\"codigoCatalogo\":\"MR_AREA_RESPONSABLE\",\"catalogoCodigo\":\"MR_AREA_PRINCIPAL\"",
            StringComparison.Ordinal);
        var conflictResult = await _validador.ValidarDefinicionPublicableAsync(conflictConfig);
        Assert.False(conflictResult.Valido);

        var staleTextCatalogResult = await _validador.ValidarDefinicionPublicableAsync(
            textoConfig.Replace("\"tipo\":\"texto\"", "\"tipo\":\"texto\",\"codigoCatalogo\":\"MR_AREA_RESPONSABLE\"", StringComparison.Ordinal));
        Assert.False(staleTextCatalogResult.Valido);

        var invalidTypeResult = await _validador.ValidarDefinicionPublicableAsync(
            textoConfig.Replace("\"tipo\":\"texto\"", "\"tipo\":\"numero\"", StringComparison.Ordinal));
        Assert.False(invalidTypeResult.Valido);
    }

    [Fact]
    public async Task ValidarDefinicion_RechazaSeccionMitigacionVaciaAlPublicar()
    {
        const string config = "{\"secciones\":[{\"clave\":\"mitigacion\",\"titulo\":\"Mitigación\",\"campos\":[]}] }";

        var result = await _validador.ValidarDefinicionPublicableAsync(config);

        Assert.False(result.Valido);
        Assert.Contains(result.Errores, error => error.Mensaje.Contains("secciones vacías"));
    }

    [Fact]
    public async Task ValidarDefinicionYRespuestas_CamposGtic17a19_OpcionalesPorDefectoYConfigurables()
    {
        const string gticOpcionales = """
        {
          "secciones":[{
            "clave":"identificacion",
            "titulo":"1. Identificación y Riesgo Inherente",
            "campos":[
              {"clave":"amenazas_gtic","etiqueta":"Amenazas (Solo para riesgos de GTIC)","tipo":"texto-largo","campoCanonicoId":17,"claveCanonica":"amenazasGtic","fuenteInstitucional":"EVALUATION","atributoInstitucional":"RL_MR_EVALUACIONES.EVA_DATA_JSON -> amenazas_gtic","cardinalidad":"1:1","modoInstitucional":"CONDITIONAL","tipoDatoInstitucional":"LONG_TEXT","condicionalidad":"ONLY_GTIC","obligatorio":false,"soloLectura":false,"persistirRespuesta":true},
              {"clave":"vulnerabilidades_gtic","etiqueta":"Vulnerabilidades (Solo para riesgos de GTIC)","tipo":"texto-largo","campoCanonicoId":18,"claveCanonica":"vulnerabilidadesGtic","fuenteInstitucional":"EVALUATION","atributoInstitucional":"RL_MR_EVALUACIONES.EVA_DATA_JSON -> vulnerabilidades_gtic","cardinalidad":"1:1","modoInstitucional":"CONDITIONAL","tipoDatoInstitucional":"LONG_TEXT","condicionalidad":"ONLY_GTIC","obligatorio":false,"soloLectura":false,"persistirRespuesta":true},
              {"clave":"activos_informacion_gtic","etiqueta":"Activos de Información (Solo para riesgos de GTIC)","tipo":"texto-largo","campoCanonicoId":19,"claveCanonica":"activosInformacionGtic","fuenteInstitucional":"EVALUATION","atributoInstitucional":"RL_MR_EVALUACIONES.EVA_DATA_JSON -> activos_informacion_gtic","cardinalidad":"1:1","modoInstitucional":"CONDITIONAL","tipoDatoInstitucional":"LONG_TEXT","condicionalidad":"ONLY_GTIC","obligatorio":false,"soloLectura":false,"persistirRespuesta":true}
            ]
          }],
          "catalogos":[]
        }
        """;

        var defOpc = await _validador.ValidarDefinicionPublicableAsync(gticOpcionales);
        Assert.True(defOpc.Valido, string.Join("; ", defOpc.Errores.Select(e => e.Mensaje)));

        var respVaciasOpc = await _validador.ValidarRespuestasAsync("{}", gticOpcionales);
        Assert.True(respVaciasOpc.Valido, string.Join("; ", respVaciasOpc.Errores.Select(e => e.Mensaje)));

        string gticObligatorios = gticOpcionales.Replace("\"obligatorio\":false", "\"obligatorio\":true", StringComparison.Ordinal);
        var defOblig = await _validador.ValidarDefinicionPublicableAsync(gticObligatorios);
        Assert.True(defOblig.Valido, string.Join("; ", defOblig.Errores.Select(e => e.Mensaje)));

        var respVaciasOblig = await _validador.ValidarRespuestasAsync("{}", gticObligatorios);
        Assert.False(respVaciasOblig.Valido);
        Assert.Contains(respVaciasOblig.Errores, e => e.Campo == "amenazas_gtic");
        Assert.Contains(respVaciasOblig.Errores, e => e.Campo == "vulnerabilidades_gtic");
        Assert.Contains(respVaciasOblig.Errores, e => e.Campo == "activos_informacion_gtic");
    }

    private static string CampoMitigacionJson(int id) => id switch
    {
        40 => "{\"clave\":\"plan_mitigacion_descripcion\",\"etiqueta\":\"Plan de Mitigación/Acciones Correctivas\",\"tipo\":\"mitigacion-vinculada\",\"campoCanonicoId\":40,\"fuenteVinculada\":\"RL_MR_PLANES.PLA_DESCRIPCION\",\"cardinalidad\":\"1:N\",\"obligatorio\":false,\"soloLectura\":true,\"persistirRespuesta\":false}",
        41 => "{\"clave\":\"cantidad_acciones_mitigacion\",\"etiqueta\":\"No. Acciones de Mitigación\",\"tipo\":\"mitigacion-vinculada\",\"campoCanonicoId\":41,\"fuenteVinculada\":\"COUNT(RL_MR_PLANES)\",\"cardinalidad\":\"1:1\",\"obligatorio\":false,\"soloLectura\":true,\"persistirRespuesta\":false}",
        42 => "{\"clave\":\"actividades_descripcion\",\"etiqueta\":\"Actividades\",\"tipo\":\"mitigacion-vinculada\",\"campoCanonicoId\":42,\"fuenteVinculada\":\"RL_MR_ACTIVIDADES.ACT_DESCRIPCION\",\"cardinalidad\":\"1:N\",\"obligatorio\":false,\"soloLectura\":true,\"persistirRespuesta\":false}",
        43 => "{\"clave\":\"cantidad_actividades\",\"etiqueta\":\"Cantidad de Actividades\",\"tipo\":\"mitigacion-vinculada\",\"campoCanonicoId\":43,\"fuenteVinculada\":\"COUNT(RL_MR_ACTIVIDADES)\",\"cardinalidad\":\"1:N\",\"obligatorio\":false,\"soloLectura\":true,\"persistirRespuesta\":false}",
        44 => "{\"clave\":\"plan_monitoreo_seguimiento\",\"etiqueta\":\"Monitoreo/ Seguimiento\",\"tipo\":\"mitigacion-vinculada\",\"campoCanonicoId\":44,\"fuenteVinculada\":\"RL_MR_PLANES.PLA_MONITOREO_SEGUIMIENTO\",\"cardinalidad\":\"1:N\",\"obligatorio\":false,\"soloLectura\":true,\"persistirRespuesta\":false}",
        45 => "{\"clave\":\"plan_responsables\",\"etiqueta\":\"Responsables\",\"tipo\":\"mitigacion-vinculada\",\"campoCanonicoId\":45,\"fuenteVinculada\":\"RL_MR_PLANES.PLA_RESPONSABLES\",\"cardinalidad\":\"1:N\",\"obligatorio\":false,\"soloLectura\":true,\"persistirRespuesta\":false}",
        46 => "{\"clave\":\"plan_fecha_inicio\",\"etiqueta\":\"Fecha inicio\",\"tipo\":\"mitigacion-vinculada\",\"campoCanonicoId\":46,\"fuenteVinculada\":\"RL_MR_PLANES.PLA_FECHA_INICIO\",\"cardinalidad\":\"1:N\",\"obligatorio\":false,\"soloLectura\":true,\"persistirRespuesta\":false}",
        47 => "{\"clave\":\"plan_fecha_fin\",\"etiqueta\":\"Fecha final\",\"tipo\":\"mitigacion-vinculada\",\"campoCanonicoId\":47,\"fuenteVinculada\":\"RL_MR_PLANES.PLA_FECHA_FIN\",\"cardinalidad\":\"1:N\",\"obligatorio\":false,\"soloLectura\":true,\"persistirRespuesta\":false}",
        48 => "{\"clave\":\"plan_recursos\",\"etiqueta\":\"Recursos\",\"tipo\":\"mitigacion-vinculada\",\"campoCanonicoId\":48,\"fuenteVinculada\":\"RL_MR_PLANES.PLA_RECURSOS\",\"cardinalidad\":\"1:N\",\"obligatorio\":false,\"soloLectura\":true,\"persistirRespuesta\":false}",
        49 => "{\"clave\":\"plan_presupuesto\",\"etiqueta\":\"Presupuesto\",\"tipo\":\"mitigacion-vinculada\",\"campoCanonicoId\":49,\"fuenteVinculada\":\"RL_MR_PLANES.PLA_PRESUPUESTO\",\"cardinalidad\":\"1:N\",\"obligatorio\":false,\"soloLectura\":true,\"persistirRespuesta\":false}",
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

}

