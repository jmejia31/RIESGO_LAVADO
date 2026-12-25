const fs = require('node:fs');
const path = require('node:path');

const root = path.resolve(__dirname, '..');
const read = relative => fs.readFileSync(path.join(root, relative), 'utf8');

function walk(relative, extensions, files = []) {
  const absolute = path.join(root, relative);
  for (const entry of fs.readdirSync(absolute, { withFileTypes: true })) {
    const child = path.join(relative, entry.name);
    if (entry.isDirectory()) {
      walk(child, extensions, files);
    } else if (extensions.some(extension => entry.name.endsWith(extension))
      && !entry.name.endsWith('.spec.ts')) {
      files.push(child);
    }
  }
  return files;
}

const productSources = [
  ...walk('backend/RL.API/Features/MatricesRiesgos', ['.cs']),
  ...walk('frontend/rl-app/src/app/features/admin/matrices-riesgos', ['.ts', '.html', '.scss']),
  'backend/RL.API/Program.cs',
  'backend/RL.API/RL.API.csproj'
];

const forbidden = [
  ['legacy 82-field selectors', /\bEsContratoInstitucional82(?:Acreditado)?\b|\bCAMPOS_CANONICOS_82\b/],
  ['legacy fixed projection service or manifest', /\bInstitutionalProjectionService\b|matriz_riesgos_82_campos_manifest/],
  ['fixed block partitions', /\bBLOCK_RANGES\b|\bMATRIX_BLOCK_[1-6]_FIELDS\b|\bCAMPOS_[A-Z0-9_]*BLOQUE_[1-6]\b|\bETIQUETAS_VISIBLES_BLOQUE_/],
  ['fixed matrix exporters', /\bCrear(?:Excel|Pdf)MatrizCompleta\b|Matriz completa 82 campos/i],
  ['fixed field cardinality', /(?:\.Count|\.Length|\.length)\s*(?:!==?|===?)\s*82\b|\b(?:fieldCount|fieldsCount)\s*[:=]\s*82\b/],
  ['fixed field iteration', /for\s*\([^;]*;[^;]*(?:<=\s*82|<\s*82)\s*;/],
  ['fixed field range', /Enumerable\.Range\s*\(\s*1\s*,\s*82\s*\)|Array\.from\s*\(\s*\{\s*length\s*:\s*82\s*\}/i],
  ['fixed six-section form shape', /(?:secciones|sections)\s*(?:\.Count|\.Length|\.length)?\s*(?:!==?|===?)\s*6\b/i]
];

const errors = [];
for (const relative of productSources) {
  const source = read(relative);
  for (const [name, pattern] of forbidden) {
    if (pattern.test(source)) errors.push(`${relative}: ${name}`);
  }
}

const builder = read('frontend/rl-app/src/app/features/admin/matrices-riesgos/components/form-builder/form-builder.component.html');
const detail = read('frontend/rl-app/src/app/features/admin/matrices-riesgos/components/evaluacion-detalle-dinamico/evaluacion-detalle-dinamico.component.ts');
const matricesPage = read('frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.html');
const matricesPageTs = read('frontend/rl-app/src/app/features/admin/matrices-riesgos/pages/matrices-riesgos/matrices-riesgos.component.ts');
const exporter = read('backend/RL.API/Features/MatricesRiesgos/Application/MatricesRiesgosReportExportService.cs');
const canonicalBuilder = read('frontend/rl-app/src/app/features/admin/matrices-riesgos/models/campo-canonico-registry.ts');
const builderModels = read('frontend/rl-app/src/app/features/admin/matrices-riesgos/models/form-builder.models.ts');
const canonicalBackendRegistry = read('backend/RL.API/Features/MatricesRiesgos/Domain/CampoCanonicoRegistry.cs');
const projectionService = read('backend/RL.API/Features/MatricesRiesgos/Application/DynamicEvaluationProjectionService.cs');
const projectionRepository = read('backend/RL.API/Features/MatricesRiesgos/Persistence/DynamicEvaluationProjectionReadRepository.cs');
const reportController = read('backend/RL.API/Features/MatricesRiesgos/MatricesRiesgosReportesController.cs');
const extractor = read('tools/export_excel_matrix.js');
const baselineTool = read('tools/ReconcileMatricesBaseline/Program.cs');
const dynamicExportTests = read('backend/RL.API.Tests/Features/MatricesRiesgos/MatricesRiesgosP12DynamicExportTests.cs');
const oracleIntegration = read('backend/RL.API.Tests/Features/MatricesRiesgos/InstitutionalProjectionOracleIntegrationTests.cs');

if (!builder.includes('@for (seccion of model().secciones') || !builder.includes('@for (campo of seccion.campos')) {
  errors.push('Form builder does not iterate the current definition section and field collections.');
}
if (!detail.includes('@for (seccion of data.secciones') || !detail.includes('@for (campo of seccion.campos')) {
  errors.push('Read-only detail does not iterate the selected dynamic projection.');
}
if (!matricesPage.includes('<app-evaluacion-detalle-dinamico [proyeccion]="proyeccionDinamica" />')
    || !matricesPageTs.includes('obtenerProyeccionDinamicaEvaluacion(resumen.evaId)')) {
  errors.push('Evaluation detail is not wired to the selected evaluation dynamic projection.');
}
if (!projectionService.includes('DynamicEvaluationProjectionMapper') || !projectionService.includes('VersionId')) {
  errors.push('Backend detail projection does not bind to the persisted form version.');
}
if (!projectionRepository.includes('e.EVA_VERSION_ID') || !/v\.VER_ID\s*=\s*e\.EVA_VERSION_ID/i.test(projectionRepository)) {
  errors.push('Historical projection repository does not join the evaluation to its exact persisted version.');
}
if (!exporter.includes('CrearExcelMatrizDinamicaAsync') || !exporter.includes('CrearPdfMatrizDinamicaAsync')
    || !exporter.includes('CrearExcelEvaluacionesConsolidadasAsync')
    || !exporter.includes('CrearPdfEvaluacionesConsolidadasAsync')
    || !exporter.includes('DynamicEvaluationProjectionDto') || !exporter.includes('CrearFirmaEsquema')) {
  errors.push('PDF/XLSX report routes do not use version-scoped dynamic projections and schema grouping.');
}
if (!reportController.includes('_exportador.CrearExcelMatrizDinamicaAsync')
    || !reportController.includes('_exportador.CrearPdfMatrizDinamicaAsync')
    || !reportController.includes('_exportador.CrearExcelEvaluacionesConsolidadasAsync')
    || !reportController.includes('_exportador.CrearPdfEvaluacionesConsolidadasAsync')) {
  errors.push('Report controller has a route that does not call the dynamic exporter.');
}
if (!extractor.includes('c <= headers.length') || !extractor.includes('ws.lastRow?.number')
    || !baselineTool.includes('export_excel_matrix.js')) {
  errors.push('The offline workbook audit must use its header-driven extractor; it is not a product PDF/XLSX export route.');
}
if (/\b(?:bloqueEtiqueta|bloqueInstitucional|grupoInstitucional|obtenerTituloBloqueInstitucional)\b/.test(canonicalBuilder)
    || /\b(?:bloqueEtiqueta|bloqueInstitucional|grupoInstitucional)\b/.test(builderModels)
    || /JsonPropertyName\("bloque"\)|\bstring\s+Bloque\b/.test(canonicalBackendRegistry)) {
  errors.push('Canonical field metadata still assigns fields to a preset form section or block.');
}
if (!/secciones:\s*\[\]/.test(builderModels)
    || !builderModels.includes('tieneSeccionesExplicitas ? secciones')) {
  errors.push('The builder must preserve an empty new definition and the exact explicitly persisted section list.');
}
if (!dynamicExportTests.includes('DynamicForms_ExportEveryDeclaredFieldToPhysicalXlsxAndPdf')
    || !dynamicExportTests.includes('[InlineData(150)]')
    || !dynamicExportTests.includes('MixedFamiliesAndHistoricalVersions_AreSeparatedAndPreserveFilteredIdentityAndTypedValues')
    || !dynamicExportTests.includes('MissingHistoricalProjection_FailsClosedWithoutReturningAFile')
    || !oracleIntegration.includes('P13_ManualFormWithoutCalculationFullLifecycleAndPhysicalExportsOnLocalXe')) {
  errors.push('Physical export and persisted-version coverage for variable structures, history, and no-calculation forms is missing.');
}

if (errors.length) {
  for (const error of errors) console.error(`FAIL ${error}`);
  process.exitCode = 1;
} else {
  console.log(`DYNAMIC_MATRIX_PRODUCT_SCAN=${productSources.length} source files`);
  console.log('DYNAMIC_MATRIX_FORM_AND_EXPORT_CONTRACT=PASS');
}
