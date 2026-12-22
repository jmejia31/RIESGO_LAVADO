import { DomSanitizer } from '@angular/platform-browser';
import * as ExcelJS from 'exceljs';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ReportPreviewService } from './report-preview.service';

describe('ReportPreviewService', () => {
  const notification = { notify: vi.fn().mockResolvedValue(undefined) } as any;

  beforeEach(() => {
    vi.restoreAllMocks();
    vi.clearAllMocks();
  });

  it('revoca la URL PDF al cerrar la vista previa', () => {
    const create = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:report-preview');
    const revoke = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    const sanitizer = { bypassSecurityTrustResourceUrl: (value: string) => value } as unknown as DomSanitizer;
    const service = new ReportPreviewService(sanitizer, notification);

    service.openPdf(new Blob(['pdf']), 'reporte.pdf', 'Vista previa PDF', 'Descripción');
    expect(service.state()?.kind).toBe('pdf');
    service.close();

    expect(create).toHaveBeenCalledOnce();
    expect(revoke).toHaveBeenCalledWith('blob:report-preview');
  });

  it('prepara Excel sin descargar hasta que el usuario lo solicita', async () => {
    const sanitizer = { bypassSecurityTrustResourceUrl: (value: string) => value } as unknown as DomSanitizer;
    const service = new ReportPreviewService(sanitizer, notification);
    const workbook = { sheets: [{ name: 'Reporte', sheet: { data: [['Código'], ['R-1']] } }] };

    await service.openExcel(workbook, 'reporte.xlsx', 'Vista previa Excel', 'Descripción');
    expect(service.state()?.kind).toBe('excel');
    expect(service.state()?.sheets?.[0].rows).toEqual([['Código'], ['R-1']]);
  });
  it('abre PDF y Excel sin notificar una descarga prematura', async () => {
    const sanitizer = { bypassSecurityTrustResourceUrl: (value: string) => value } as unknown as DomSanitizer;
    const service = new ReportPreviewService(sanitizer, notification);

    await service.openExcel({ sheets: [{ name: 'Reporte', sheet: { data: [['Codigo'], ['R-1']] } }] }, 'reporte.xlsx', 'Vista previa del reporte', 'Revise el reporte.');
    service.openPdf(new Blob(['pdf'], { type: 'application/pdf' }), 'reporte.pdf', 'Vista previa del reporte PDF', 'Revise el reporte.');

    expect(notification.notify).not.toHaveBeenCalled();
  });

  it('notifica la descarga iniciada solamente después de descargar', async () => {
    const sanitizer = { bypassSecurityTrustResourceUrl: (value: string) => value } as unknown as DomSanitizer;
    const service = new ReportPreviewService(sanitizer, notification);
    const click = vi.fn();
    const link = { href: '', download: '', click };
    vi.stubGlobal('document', {
      createElement: () => link,
      body: { appendChild: vi.fn(), removeChild: vi.fn() }
    });
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:download');
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);

    service.openPdf(new Blob(['pdf'], { type: 'application/pdf' }), 'reporte.pdf', 'Vista previa del reporte PDF', 'Revise el reporte.');
    expect(notification.notify).not.toHaveBeenCalled();
    await expect(service.download()).resolves.toBe(true);
    expect(click).toHaveBeenCalledOnce();
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({ icon: 'success', title: 'Descarga iniciada' }));

    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it('informa el error sin anunciar éxito cuando falla el inicio de descarga', async () => {
    const sanitizer = { bypassSecurityTrustResourceUrl: (value: string) => value } as unknown as DomSanitizer;
    const service = new ReportPreviewService(sanitizer, notification);
    vi.spyOn(URL, 'createObjectURL').mockImplementation(() => { throw new Error('fallo'); });

    service.state.set({
      kind: 'pdf',
      title: 'Vista previa del reporte PDF',
      description: 'Revise el reporte.',
      fileName: 'reporte.pdf',
      blob: new Blob(['pdf'], { type: 'application/pdf' })
    });
    await expect(service.download()).resolves.toBe(false);
    expect(notification.notify).toHaveBeenCalledWith(expect.objectContaining({ icon: 'error' }));
    expect(notification.notify).not.toHaveBeenCalledWith(expect.objectContaining({ title: 'Descarga iniciada' }));
    vi.restoreAllMocks();
  });

  it('respeta rangos combinados, cuenta registros reales y formatea fechas Excel sin desfase de zona horaria', async () => {
    const sanitizer = { bypassSecurityTrustResourceUrl: (value: string) => value } as unknown as DomSanitizer;
    const service = new ReportPreviewService(sanitizer, notification);

    const workbook = new ExcelJS.Workbook();
    const resumen = workbook.addWorksheet('Resumen');
    resumen.addRow(['Evaluaciones consolidadas — resumen autorizado']);
    resumen.addRow(['INSTITUTO HONDUREÑO DE SEGURIDAD SOCIAL · Generado 22/12/2026 13:56']);
    resumen.addRow(['Filtros aplicados: Familia=49 | Estado=APROBADA']);
    resumen.mergeCells('A1:G1');
    resumen.mergeCells('A2:G2');
    resumen.mergeCells('A3:G3');
    resumen.addRow(['EVA_ID', 'Código de riesgo', 'Familia', 'Versión', 'Fecha de registro', 'Estado', 'Hoja de datos']);
    const resumenRow = resumen.addRow([
      '116',
      'R-116',
      'CERTIFICACION',
      'CERT_V1',
      new Date(Date.UTC(2026, 11, 22, 13, 56, 52)),
      'APROBADA',
      'CERTIFICACION_v173_A1B2C3D4'
    ]);
    resumenRow.getCell(5).numFmt = 'dd/mm/yyyy hh:mm';

    const detalle = workbook.addWorksheet('CERTIFICACION_v173_A1B2C3D4');
    detalle.addRow(['CERTIFICACION — CERT_V1 — campos del formulario']);
    detalle.addRow(['INSTITUTO HONDUREÑO DE SEGURIDAD SOCIAL · Generado 22/12/2026 13:56']);
    detalle.addRow(['Filtros aplicados: Familia=49 | Estado=APROBADA']);
    detalle.mergeCells('A1:J1');
    detalle.mergeCells('A2:J2');
    detalle.mergeCells('A3:J3');
    detalle.addRow([
      'EVA_ID',
      'Fecha de registro',
      'Certificación · Selector — Valor',
      'Certificación · Selector — Presentación',
      'Certificación · Fecha captura — Valor',
      'Certificación · Fecha captura — Presentación',
      'Certificación · Código con ceros — Valor',
      'Certificación · Conteo cero — Valor',
      'Certificación · Medianoche — Valor',
      'Certificación · Texto seguro — Valor'
    ]);
    const detalleRow = detalle.addRow([
      '116',
      new Date(Date.UTC(2026, 11, 22, 13, 56, 52)),
      'OPCION_B',
      'Opción B',
      new Date(Date.UTC(2026, 11, 22, 0, 0, 0)),
      '22/12/2026',
      '00123',
      0,
      new Date(Date.UTC(2026, 11, 22, 0, 0, 0)),
      '=HYPERLINK("https://invalid.example")'
    ]);
    detalleRow.getCell(2).numFmt = 'dd/mm/yyyy hh:mm';
    detalleRow.getCell(5).numFmt = 'dd/mm/yyyy';
    detalleRow.getCell(9).numFmt = 'dd/mm/yyyy hh:mm';

    const buffer = await workbook.xlsx.writeBuffer();
    const blob = new Blob([buffer as BlobPart], {
      type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
    });

    await service.openExcelBlob(
      blob,
      'Evaluaciones_Consolidadas.xlsx',
      'Vista previa de Evaluaciones Consolidadas',
      'Revise el libro antes de descargar.'
    );

    const sheets = service.state()?.sheets ?? [];
    expect(sheets).toHaveLength(2);

    const summarySheet = sheets[0];
    expect(summarySheet.name).toBe('Resumen');
    expect(summarySheet.displayName).toBe('Resumen');
    expect(summarySheet.contextRows).toEqual([
      ['Evaluaciones consolidadas — resumen autorizado'],
      ['INSTITUTO HONDUREÑO DE SEGURIDAD SOCIAL · Generado 22/12/2026 13:56'],
      ['Filtros aplicados: Familia=49 | Estado=APROBADA']
    ]);
    expect(summarySheet.headerRow?.[0]).toBe('EVA_ID');
    expect(summarySheet.totalRows).toBe(1);
    expect(summarySheet.dataRows).toHaveLength(1);
    expect(summarySheet.dataRows[0][4]).toBe('22/12/2026 13:56');

    const detailSheet = sheets[1];
    expect(detailSheet.name).toBe('CERTIFICACION_v173_A1B2C3D4');
    expect(detailSheet.displayName).toBe('CERTIFICACION — CERT_V1');
    expect(detailSheet.contextRows).toHaveLength(3);
    expect(detailSheet.contextRows.every(row => row.length === 1)).toBe(true);
    expect(detailSheet.totalRows).toBe(1);
    expect(detailSheet.dataRows[0][1]).toBe('22/12/2026 13:56');
    expect(detailSheet.dataRows[0][2]).toBe('OPCION_B');
    expect(detailSheet.dataRows[0][3]).toBe('Opción B');
    expect(detailSheet.dataRows[0][4]).toBe('22/12/2026');
    expect(detailSheet.dataRows[0][5]).toBe('22/12/2026');
    expect(detailSheet.dataRows[0][6]).toBe('00123');
    expect(detailSheet.dataRows[0][7]).toBe(0);
    expect(detailSheet.dataRows[0][8]).toBe('22/12/2026 00:00');
    expect(detailSheet.dataRows[0][9]).toBe('=HYPERLINK("https://invalid.example")');
  });

  it('soporta hojas vacías y múltiples hojas de módulos no matriciales en openExcelBlob', async () => {
    const sanitizer = { bypassSecurityTrustResourceUrl: (value: string) => value } as unknown as DomSanitizer;
    const service = new ReportPreviewService(sanitizer, notification);

    const workbook = new ExcelJS.Workbook();
    workbook.addWorksheet('HojaVacia');
    const listas = workbook.addWorksheet('Coincidencias');
    listas.addRow(['Reporte de Coincidencias']);
    listas.mergeCells('A1:C1');
    listas.addRow(['Identidad', 'Nombre', 'Fecha']);
    const r = listas.addRow(['0801199012345', 'Persona Prueba', new Date(Date.UTC(2026, 11, 22, 0, 0, 0))]);
    r.getCell(3).numFmt = 'dd/mm/yyyy';

    const buffer = await workbook.xlsx.writeBuffer();
    const blob = new Blob([buffer as BlobPart], {
      type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
    });

    await service.openExcelBlob(blob, 'Coincidencias.xlsx', 'Vista previa', 'Descripción');

    const sheets = service.state()?.sheets ?? [];
    expect(sheets).toHaveLength(2);
    expect(sheets[0].name).toBe('HojaVacia');
    expect(sheets[0].totalRows).toBe(0);
    expect(sheets[1].name).toBe('Coincidencias');
    expect(sheets[1].contextRows).toEqual([['Reporte de Coincidencias']]);
    expect(sheets[1].totalRows).toBe(1);
    expect(sheets[1].dataRows[0]).toEqual(['0801199012345', 'Persona Prueba', '22/12/2026']);
  });
});
