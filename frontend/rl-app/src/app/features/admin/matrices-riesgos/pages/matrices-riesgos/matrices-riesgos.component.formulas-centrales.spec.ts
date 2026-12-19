import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, finalize, of } from 'rxjs';
import { describe, expect, it, beforeEach, vi } from 'vitest';
import { AuthService } from '../../../../../core/auth/auth.service';
import { CalculoConfiguracionService } from '../../data-access/calculo-configuracion.service';
import { MatricesRiesgosService } from '../../data-access/matrices-riesgos.service';
import { FormulaDto, FormulaVersionDto } from '../../models/calculo-configuracion.models';
import { VersionFormularioDto } from '../../models/matrices-riesgos.models';
import { InstitutionalConfirmationService } from '../../../../../shared/confirmation/institutional-confirmation.service';

import { InstitutionalNotificationService } from '../../../../../shared/notification/institutional-notification.service';
import { MatricesRiesgosComponent } from './matrices-riesgos.component';

describe('MatricesRiesgosComponent — carga controlada de fórmulas centrales', () => {
  let fixture: ComponentFixture<MatricesRiesgosComponent>;
  let component: MatricesRiesgosComponent;
  let calculoConfigMock: {
    listarFormulas: ReturnType<typeof vi.fn>;
    listarFormulaVersiones: ReturnType<typeof vi.fn>;
  };

  const version: VersionFormularioDto = {
    verId: 10,
    verFamiliaId: 1,
    verCodigo: 'FORM_TEST',
    verVersion: 1,
    verJson: '{"secciones":[]}',
    verHash: 'hash',
    verEstado: 'DRAFT',
    verVigente: false,
    verFechaCreacion: '2026-11-30',
    verUsrCreacion: 1
  };

  const formulas: FormulaDto[] = Array.from({ length: 6 }, (_, index) => ({
    id: index + 1,
    codigo: `F0${index + 1}`,
    nombre: `Fórmula ${index + 1}`,
    descripcion: `Descripción ${index + 1}`,
    estado: 'ACTIVE',
    versionRow: 1
  }));

  const versionFor = (formulaId: number): FormulaVersionDto[] => [{
    id: formulaId * 10,
    formulaId,
    version: 1,
    expresion: `${formulaId}`,
    tipoResultado: 'NUMERIC',
    estado: 'PUBLISHED',
    hash: `hash-${formulaId}`,
    versionRow: 1
  }];

  beforeEach(async () => {
    calculoConfigMock = {
      listarFormulas: vi.fn().mockReturnValue(of(formulas)),
      listarFormulaVersiones: vi.fn()
    };

    const serviceMock = {
      obtenerVersionFormulario: vi.fn().mockReturnValue(of(version))
    };

    TestBed.overrideProvider(InstitutionalNotificationService, { useValue: { notify: vi.fn().mockResolvedValue(undefined) } });

    await TestBed.configureTestingModule({
      imports: [MatricesRiesgosComponent],
      providers: [
        { provide: MatricesRiesgosService, useValue: serviceMock },
        { provide: CalculoConfiguracionService, useValue: calculoConfigMock },
        { provide: AuthService, useValue: { tieneRol: vi.fn().mockReturnValue(true) } },
        { provide: InstitutionalConfirmationService, useValue: { confirm: vi.fn().mockResolvedValue(true) } }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(MatricesRiesgosComponent);
    component = fixture.componentInstance;
  });

  it('limita la concurrencia, mantiene el orden y usa errores locales', () => {
    let activeRequests = 0;
    let maxActiveRequests = 0;
    const pending = new Map<number, Subject<FormulaVersionDto[]>>();

    calculoConfigMock.listarFormulaVersiones.mockImplementation((formulaId: number, errorScope: string) => {
      expect(errorScope).toBe('local');
      activeRequests += 1;
      maxActiveRequests = Math.max(maxActiveRequests, activeRequests);
      const response = new Subject<FormulaVersionDto[]>();
      pending.set(formulaId, response);
      return response.pipe(finalize(() => { activeRequests -= 1; }));
    });

    component.abrirDefinicion(version);

    expect(calculoConfigMock.listarFormulas).toHaveBeenCalledWith(false, 'local');
    expect(calculoConfigMock.listarFormulaVersiones).toHaveBeenCalledTimes(4);
    expect(maxActiveRequests).toBe(4);

    pending.get(3)!.next(versionFor(3));
    pending.get(3)!.complete();
    expect(calculoConfigMock.listarFormulaVersiones).toHaveBeenCalledTimes(5);
    expect(maxActiveRequests).toBe(4);

    pending.get(5)!.next(versionFor(5));
    pending.get(5)!.complete();
    pending.get(2)!.next(versionFor(2));
    pending.get(2)!.complete();
    pending.get(4)!.next(versionFor(4));
    pending.get(4)!.complete();
    pending.get(1)!.next(versionFor(1));
    pending.get(1)!.complete();
    pending.get(6)!.next(versionFor(6));
    pending.get(6)!.complete();

    expect(component.formulasCentralDisponibles().map(formula => formula.formulaId)).toEqual([1, 2, 3, 4, 5, 6]);
    expect(activeRequests).toBe(0);
  });
});
