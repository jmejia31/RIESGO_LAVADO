const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
let ExcelJS;
try {
  ExcelJS = require(path.join(__dirname, '..', 'frontend', 'rl-app', 'node_modules', 'exceljs'));
} catch {
  ExcelJS = require(path.join(__dirname, 'node_modules', 'exceljs'));
}


const EXPECTED_SHA256 = '5c3fc00864947afe1e34d3d6ffdfc6da008eaa3c8f1c6c764161014d5ef9a385';

async function exportExcel() {
  const repoRoot = path.resolve(__dirname, '..');
  const excelPath = path.join(repoRoot, 'Matrices de Riesgos.xlsx');

  const fileBuffer = fs.readFileSync(excelPath);
  const actualHash = crypto.createHash('sha256').update(fileBuffer).digest('hex').toLowerCase();

  if (actualHash !== EXPECTED_SHA256) {
    console.error(`ERROR: SHA256 mismatch. Expected ${EXPECTED_SHA256}, got ${actualHash}`);
    process.exit(1);
  }

  const wb = new ExcelJS.Workbook();
  await wb.xlsx.load(fileBuffer);
  const ws = wb.getWorksheet('Matriz Consolidada');
  if (!ws) {
    console.error('ERROR: Worksheet "Matriz Consolidada" not found.');
    process.exit(1);
  }

  const headers = [];
  const headerRow = ws.getRow(1);
  let columnCount = headerRow.cellCount;
  while (columnCount > 0 && headerRow.getCell(columnCount).value == null) columnCount--;
  for (let c = 1; c <= columnCount; c++) {
    const val = headerRow.getCell(c).value;
    headers.push(val != null ? String(val).trim() : '');
  }
  if (headers.length === 0 || headers.some(header => header.length === 0)) {
    throw new Error('The workbook header contains no fields or an empty field label.');
  }

  const matrix = [];
  const lastRow = ws.lastRow?.number ?? 1;
  for (let r = 2; r <= lastRow; r++) {
    const row = ws.getRow(r);
    const riskNo = Number(row.getCell(1).value);
    const rawCode = row.getCell(2).value;
    const riskCode = rawCode != null ? String(rawCode).trim() : '';
    if (!riskCode) continue;

    const rowCells = [];
    for (let c = 1; c <= headers.length; c++) {
      const cell = row.getCell(c);
      let formula = null;
      let cachedResult = null;
      let rawValue = cell.value;
      let textValue = '';

      if (rawValue !== null && rawValue !== undefined) {
        if (typeof rawValue === 'object') {
          if (rawValue.formula) {
            formula = rawValue.formula;
            cachedResult = rawValue.result !== undefined ? rawValue.result : null;
          }
          if (rawValue.text !== undefined) {
            textValue = String(rawValue.text);
          } else if (rawValue.richText && Array.isArray(rawValue.richText)) {
            textValue = rawValue.richText.map(t => t.text || '').join('');
          } else if (cachedResult !== null) {
            textValue = String(cachedResult);
          } else {
            textValue = '';
          }
        } else {
          textValue = String(rawValue);
        }
      }

      rowCells.push({
        row: r,
        col: c,
        fieldNumber: c,
        fieldLabel: headers[c - 1],
        formula: formula,
        cachedResult: cachedResult,
        rawValue: rawValue,
        textValue: textValue
      });
    }

    matrix.push({
      row: r,
      riskNo: riskNo,
      riskCode: riskCode,
      cells: rowCells
    });
  }

  const controlRisk = matrix.find(r => r.riskCode === 'ROP-CUMP-59');
  const areaColumn = headers.findIndex(header => header.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase() === 'area') + 1;
  const field03 = areaColumn > 0 ? controlRisk?.cells.find(c => c.fieldNumber === areaColumn)?.textValue : undefined;
  if (field03 !== 'Sección de Cumplimiento') {
    throw new Error(`ROP-CUMP-59 Área must be read from the workbook column labeled Área as "Sección de Cumplimiento"; got "${field03 ?? ''}".`);
  }

  const outputArgIndex = process.argv.indexOf('--output');
  const outputPath = outputArgIndex >= 0 && process.argv[outputArgIndex + 1]
    ? path.resolve(process.argv[outputArgIndex + 1])
    : path.join(repoRoot, 'scratch_excel_matrix.json');
  fs.writeFileSync(outputPath, JSON.stringify({
    sourceHash: actualHash,
    sheet: 'Matriz Consolidada',
    headers: headers,
    riskCount: matrix.length,
    fieldCount: headers.length,
    matrix: matrix
  }, null, 2), 'utf8');

  console.log(`FIELD_03_SOURCE_CHECK=PASS (${field03})`);
  console.log(`EXPORT_SUCCESS: ${matrix.length} risks x ${headers.length} source fields saved to ${outputPath}`);
}

exportExcel().catch(err => {
  console.error('FATAL:', err);
  process.exit(1);
});
