import { Injectable } from '@angular/core';
import { Subject } from 'rxjs';

export type MatricesRiesgosSyncSource =
  | 'evaluacion'
  | 'controles'
  | 'mitigacion'
  | 'monitoreo'
  | 'riesgos';

export interface MatricesRiesgosSyncEvent {
  evaluationId?: number | null;
  source: MatricesRiesgosSyncSource;
  timestamp: number;
}

/**
 * Shared reactive event bus for Matrices de Riesgos views (Evaluations,
 * Controls, Mitigation, Monitoring, Consolidated) so persisted mutations
 * synchronize open views automatically without requiring F5.
 */
@Injectable({ providedIn: 'root' })
export class MatricesRiesgosSyncService {
  private readonly changesSubject = new Subject<MatricesRiesgosSyncEvent>();
  readonly changes$ = this.changesSubject.asObservable();

  notifyChange(source: MatricesRiesgosSyncSource, evaluationId?: number | null): void {
    this.changesSubject.next({
      source,
      evaluationId: evaluationId ?? null,
      timestamp: Date.now()
    });
  }
}
