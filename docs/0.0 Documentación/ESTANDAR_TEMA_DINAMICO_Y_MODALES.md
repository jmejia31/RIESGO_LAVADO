# Estándar de tema dinámico y modales institucionales

## Fuente de identidad

Los colores institucionales de todos los modales se obtienen exclusivamente del tema dinámico del sistema. La configuración persistida `ConfigSistema.colorPrimario` alimenta la identidad primaria y `ConfigSistema.colorSecundario` alimenta el acento. `ConfiguracionService` aplica el mismo tema al cargar y guardar la configuración; no existe un color de modal independiente.

Los valores de respaldo son `#1e3a8a` y `#1d4ed8`. Un HEX inválido conserva el último color válido aplicado; al iniciar, se usa el valor institucional de respaldo. No se realiza ninguna escritura de base de datos adicional para este estándar.

## Paleta dinámica

`system-theme.util.ts` genera de forma determinista los once niveles `ihss-50` a `ihss-950` mezclando el primario configurado con blanco o negro en proporciones fijas por nivel. Los tonos `on-*` seleccionan el foreground negro o blanco con mayor contraste. Tailwind consume tokens CSS, no hex azules fijos.

Las superficies del header y footer modal usan tonos calculados de la misma familia cromática del primario. El generador ajusta luminosidad en HSL y conserva el matiz; el contraste de texto se calcula con luminancia relativa. `colorSecundario` genera su propia escala y alimenta el acento, el highlight y el foco cuando la combinación es armónica. Si primario y secundario difieren mucho, el gradiente principal permanece en la familia primaria y el secundario no introduce un salto de matiz. Las pruebas incluyen azul, rojo, verde, claro, oscuro e inválido.

## Estándar modal existente

No crear un sistema paralelo. Las clases canónicas son:

- `modal-backdrop-overlay`
- `modal-container-card`
- `modal-header-institutional`
- `modal-body-scrollable`
- `modal-footer-institutional`
- `modal-size-sm`, `modal-size-md`, `modal-size-lg`, `modal-size-xl`, `modal-size-workspace`

Un modal nuevo debe usar esas clases y no definir colores de marca ni gradientes locales. El header aplica highlight radial, gradiente primario de tres tonos y geometría CSS discreta; el footer usa un gradiente más calmado de la misma familia. Header, footer, cierre, botón primario, foco y acentos heredan el tema global. El cuerpo, backdrop y sombras conservan sus superficies neutras; error, éxito y advertencia mantienen su semántica. **Toda acción interactiva del footer usa un botón icon-only** con `app-action-icon`, una variante `modal-action-icon--*`, `aria-label` y `title`/tooltip; no muestra texto de acción permanente. El texto `sr-only` es opcional y no reemplaza esos atributos. Esto incluye cerrar, cancelar, guardar, navegar, descargar, aprobar y rechazar. Los textos informativos y metadatos del footer no son acciones y permanecen legibles.

Las variantes globales son `primary`, `secondary`, `neutral`, `danger` y `success`. Los controles miden 44×44 px, conservan un icono de 20 px, superficie y borde identificables en estado disabled, hover y foco visible. Las superficies y foregrounds consumen el tema dinámico; los templates no deben añadir utilitarios locales de color ni estilos inline de marca.

Los templates con header estándar no requieren cambios para cambiar de tema. Los shells antiguos que usaban un header distinto deben migrar una vez a la clase canónica; el resto de su estructura, bindings, eventos, tamaños y scroll se conserva. La Matriz completa no tiene override de color propio.

## Identidad azul semántica

Los tonos azules usados como identidad, foco, acción o selección migran a `ihss-*` o tokens dinámicos. Los tonos azules de mensajes informativos permanecen como semántica informativa. Las opciones de confirmación SweetAlert consumen `--ihss-primary-color`; los defaults de Configuración se importan de `system-theme.util.ts`. El validador revisa templates externos e inline de TypeScript, estilos y colores de confirmación, y falla ante utilitarios de marca `blue-*` o HEX de marca fijo fuera de los defaults centrales.

## Navegación institucional B01

Las barras de navegación del módulo Matrices de Riesgos utilizan los tokens dinámicos existentes y no una paleta local por componente. Se mantienen tres niveles visuales coherentes:

- navegación principal del ciclo integral: superficie activa `bg-ihss-700`;
- navegación secundaria de Evaluaciones: superficie activa `bg-ihss-900`;
- navegación terciaria de Configuración de cálculo: superficie activa `bg-ihss-700`.

Las clases `text-white` sobre superficies `bg-ihss-*` reciben el foreground calculado por `--ihss-on-*-rgb`. Por ello el texto se adapta cuando cambia el tema, incluyendo primarios claros u oscuros. Las reglas responsive no deben establecer `background: transparent !important` sobre botones activos, porque eso anula la superficie dinámica y puede producir texto blanco sobre fondo claro.

Los estados hover y focus utilizan tonos derivados `--ihss-50-rgb`, `--ihss-200-rgb` y `--ihss-900-rgb`; los neutros se reservan para superficies y texto auxiliar. La lógica de selección, roles, `aria-selected`, teclado y navegación no forma parte del contrato visual y permanece sin cambios.

## Validación obligatoria

Quality Gates ejecuta:

```powershell
node tools/validate_institutional_modal_standard.js
node tools/validate_dynamic_system_theme.js
node tools/validate_premium_modal_design.js
node --test tools/validate_modal_icon_contrast.test.js
node tools/validate_modal_icon_contrast.js
```

También se ejecutan desde `tools/run_quality_gates.ps1`. Los validadores comprueban shell único, herencia de tokens, gradientes multicapa, ausencia de overrides locales y acciones icon-only por cada botón del footer. Los fixtures prueban texto visible, falta de aria, falta de tooltip, botón solo de texto, override de marca, `sr-only` y región compuesta. Playwright mide superficie, icono, contraste, disabled, foco y cambio de tema; las regresiones de los modales comprueban que cerrar, guardar y navegar preservan sus handlers.

## Tono y contraste del estándar premium

Los tokens `--ihss-modal-primary-start-rgb`, `--ihss-modal-primary-mid-rgb` y `--ihss-modal-primary-end-rgb` se generan desde `colorPrimario`; `--ihss-modal-secondary-*` se genera desde `colorSecundario`. `--ihss-modal-highlight-rgb` sólo usa el secundario si su matiz queda dentro del umbral armónico configurado. Los valores iniciales de respaldo viven en `:root`; las reglas del shell consumen tokens y no copian hex ni RGB de marca.

El texto del header usa foreground dinámico con contraste normal mínimo de 4.5:1; el borde y el botón de cierre mantienen contraste de interfaz visible. Los estados de error, éxito y advertencia conservan color semántico. El cuerpo de contenido permanece blanco/neutro y los tamaños, scroll, capas y handlers no cambian al cambiar tema.

La auditoría actual contó 22 modales, todos con shell institucional; no quedan shells no estándar ni overrides locales de marca. Los valores azul, rojo, verde y claro pasaron los cálculos de contraste y las pruebas de actualización en vivo. Un modal ya conforme hereda el diseño sin cambios de template.

## Shells modales compuestos

Un shell puede estar dividido entre una plantilla de página y componentes hijos. Cada región delegada debe declararse con `data-modal-shell-region` y consumir las clases canónicas; una etiqueta `<header>` arbitraria nunca acredita un header institucional.

El Form Builder declara `data-modal-composite-shell="true"` en su host dentro del diálogo. Su toolbar publica la región `header` con `modal-header-institutional`; las cuatro variantes del contenido declaran la región `body`; el statusbar publica la región `footer` con `modal-footer-institutional`. La fila de título/versión hereda el gradiente dinámico; la navegación del workspace permanece neutra. El botón de cierre usa los tokens globales sólo dentro de un header institucional marcado.

Las acciones del footer del Form Builder son icon-only. En modo editable se conservan los botones Cancelar y Guardar con sus mismos outputs; en solo lectura se muestra Cerrar y se omite Guardar, que no puede actuar. Cada botón tiene nombre accesible y tooltip; los textos de estado (solo lectura, versión y conteos) siguen visibles. El header conserva su cierre icon-only accesible.

### Contrato y validación por instancia

`tools/modal_composite_shell_contract.json` registra el selector compuesto y las plantillas que deben probar su header, body y footer. El validador comprueba cada instancia modal por separado y resuelve componentes compuestos únicamente si están marcados y registrados. No considera un `<header>` genérico ni la presencia de una clase en otra parte del archivo como evidencia.

`node --test tools/validate_institutional_modal_standard.test.js` contiene los casos de modal correcto junto a modal incorrecto, header anidado arbitrario, composite válido, composite sin registro, modal inline y regiones compuestas incompletas. Quality Gates ejecuta esas pruebas y los tres validadores modales.

La causa corregida fue que el wrapper exterior del Form Builder era estándar, pero su toolbar y statusbar anidados conservaban fondos blancos; el token de cierre blanco se aplicaba a la barra blanca. Ahora ambas superficies consumen el shell global, y los tokens de cierre se limitan a regiones institucionales certificadas.

## Alineación estructural de Matriz completa y evaluación

Las vistas de Matriz completa, ver y editar evaluación usan el mismo patrón de identidad del prototipo: tile vectorial de contexto, eyebrow, título dominante, subtítulo y cierre `close` en el header. La metadata de evaluación es una tarjeta contextual de bajo contraste (`modal-metadata-card`); no se presenta como un grupo de inputs. Los datos de Matriz completa conservan su orden canónico y se muestran como tarjetas de información (`data-matrix-field`), con texto largo envolvente y una retícula de una o dos columnas según el ancho. Este patrón no convierte inputs realmente editables en campos de solo lectura.

## Iconografía semántica de acciones

`ACTION_ICON_PATHS` en `action-icon.component.ts` es el registro central de iconos. `close` identifica el cierre convencional del header; `exit` identifica cerrar/salir desde el footer; `cancel` usa una marca de cancelación distinta de la X; `back`/`previous`, `next`, `save` y `reject` conservan sus significados propios. Footer close/exit y cancel no deben reutilizar el glifo `close`. Los botones del footer permanecen icon-only, con `aria-label`, `title`/tooltip, foco visible y su handler original. El validador comprueba las acciones por botón y falla ante colisiones entre X, cancelar y salir.

### Canon de iconos, acciones y feedback P11-R8

- Toda acción de comandos usa `app-action-icon` y el registro `ACTION_ICON_PATHS`; enlaces de navegación, controles de selección, indicadores de estado e ilustraciones decorativas conservan su semántica propia y no se convierten en comandos por compartir una geometría SVG.
- La intención y el nombre accesible (`aria-label`, `title` o texto visible) determinan el significado. Geometrías iguales registradas como alias no hacen equivalentes las acciones: por ejemplo, `close` no equivale a `cancel` ni `exit`; `refresh` y `retry` describen contextos diferentes aunque compartan trayectoria; `view`/`preview` y los controles de contraseña reciben etiquetas del contexto.
- `reject` es el símbolo del resultado de error. El botón para reconocer/cerrar una notificación usa `exit`; no representa que el usuario haya cancelado la operación. `confirm` se reserva para decisión afirmativa, `cancel` para retirar la confirmación y `close` para cerrar una superficie.
- Los avisos, confirmaciones y errores se muestran con `InstitutionalNotificationService`, `InstitutionalConfirmationService` y los scopes del interceptor HTTP. Un flujo con feedback inline usa scope HTTP local para evitar duplicar el error con la banda global; los consumidores que no manejan el error local mantienen el aviso global.
- Los mensajes de cara al usuario pasan por `mensajeUsuarioSeguro`/`mensajeErrorHttpUsuario`: son breves, en español y no exponen SQL, códigos internos, rutas, hashes, excepciones, tokens ni datos técnicos. La trazabilidad técnica queda en diagnósticos protegidos y saneados; no se convierte un fallo en éxito.
- Cada mutación tiene un único dueño de confirmación. Cuando la interfaz ya recibió confirmación explícita, el servicio marca esa petición para que el interceptor no vuelva a preguntar y elimina la cabecera interna antes de enviar HTTP. No se deshabilita el interceptor ni las etapas distintas de autorización, aprobación, auditoría o publicación.
- Inventarios reproducibles por archivos, rutas, consumidores y geometrías, así como las excepciones y conciliaciones de P11-R8, están en [`docs/certificaciones/ISSUE-66-P11-R8-2026-12-19/`](../certificaciones/ISSUE-66-P11-R8-2026-12-19/). La matriz es una auditoría estática; no acredita por sí misma contraste renderizado ni aceptación visual.

## Contrato B01 de navegacion y seleccion

El contrato reutilizable de B01 vive en `frontend/rl-app/src/styles.css` y se consume mediante:

- `institutional-selection` como contrato base.
- `institutional-selection--compact` para grupos pequenos y hojas de Excel.
- `institutional-selection--regular` para navegacion horizontal de vistas.
- `institutional-selection--card` para tarjetas seleccionables y bloques de evaluacion.
- `institutional-selection--sidebar` para la navegacion primaria vertical, conservando su geometria propia.
- `institutional-selection__item` para cada opcion.
- `institutional-selection__label`, `institutional-selection__description` e `institutional-selection__counter` para roles tipograficos de tarjetas.

Los fondos, foregrounds, bordes, foco y sombras consumen tokens `--ihss-*` y sus variantes `--ihss-on-*`. Los estados se expresan con `aria-selected`, `aria-pressed`, `aria-current` o `is-selected` segun la semantica del control. El estado activo conserva su superficie durante hover y focus-visible. Las variantes modifican geometria, espaciado y distribucion; no crean paletas locales.

### Inventario B01 ejecutado

| Grupo | Componente | Variante | Estado |
|---|---|---|---|
| Navegacion primaria | `shared/layout/main-layout` | sidebar | Migrado |
| Ciclo Matrices | `matrices-riesgos-ciclo-integral` | regular | Migrado |
| Evaluaciones | `matrices-riesgos` | compact | Migrado |
| Configuracion de calculo | `configuracion-calculo` | regular | Migrado |
| Configuracion del sistema | `configuracion` | regular | Migrado |
| Monitoreo de listas | `monitoreo-listas` | card | Migrado; conserva `tipoActivo()` y `cambiarTipo()` |
| Hojas Excel | `shared/report-preview` | compact | Migrado |
| Constructor: lienzo/catalogos | `form-builder-toolbar` | compact | Migrado |
| Constructor: editor/preview | `form-builder-toolbar` | compact | Migrado |
| Bloques de evaluacion | modal de edicion/nueva evaluacion | card | Migrado; conserva `irABloqueEvaluacion()` |
| Paginacion, CRUD, exportacion y menus | varios | No aplicable | Excluidos por contrato |

Los selectores de registros internos de configuracion y los controles de formulario que no representan navegacion entre vistas se mantienen como controles de dominio; no se convierten indiscriminadamente en barras. Los estados semanticos, botones CRUD, paginacion y acciones de modal permanecen fuera del contrato B01.

El validador preventivo es `tools/validate_b01_global_selection.test.js`, integrado en `tools/run_quality_gates.ps1`, junto con `tools/validate_b01_navigation_styles.test.js`. Ambos rechazan decisiones cromaticas locales en los consumidores migrados y detectan la anulacion de una superficie activa por fondos transparentes.

## Selectores largos limitados al viewport

El campo Riesgo Institucional a Evaluar de Nueva Evaluación usa el componente compartido `app-bounded-select`: un combobox con overlay DOM posicionado contra el campo y limitado al viewport y al cuerpo scrollable del modal. El panel abre arriba o abajo según el espacio, mantiene scroll vertical interno, envuelve nombres largos y se reposiciona en resize/scroll; cierra si el ancla ya no está visible o no queda espacio seguro. La opción conserva el ID numérico de riesgo: la salida del componente se normaliza a número antes de actualizar el estado existente. Se mantiene el select nativo enlazado en forma no visual como puente de compatibilidad del mismo valor para integraciones y pruebas existentes. No se intenta controlar el popup nativo del sistema operativo mediante CSS.

La certificación responsive verifica el modal representativo en 1366x768, 1440x900, 1536x864, 1920x1080 y 2560x1440, además de la selección de un nombre largo en 390x844. La contención se refiere al viewport activo del navegador; solo se declara prueba de dos monitores si se ejecuta en hardware físico con dos pantallas.
