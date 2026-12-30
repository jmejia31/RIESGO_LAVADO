import { Injectable, OnDestroy, inject } from '@angular/core';
import { Subject } from 'rxjs';
import { SessionScopeService } from '../../../../core/auth/session-scope.service';

export type MatricesRiesgosSyncSource =
  | 'evaluacion'
  | 'controles'
  | 'mitigacion'
  | 'monitoreo'
  | 'riesgos'
  | 'configuracion';

export interface MatricesRiesgosSyncEvent {
  evaluationId?: number | null;
  source: MatricesRiesgosSyncSource;
  timestamp: number;
  originTabId?: string;
  sessionEpoch?: number;
}

/**
 * Shared reactive event bus for Matrices de Riesgos views (Evaluations,
 * Controls, Mitigation, Monitoring, Consolidated) so persisted mutations
 * synchronize open panels and same-session browser tabs automatically
 * without requiring F5, while preventing loops and cross-session leaks.
 */
@Injectable({ providedIn: 'root' })
export class MatricesRiesgosSyncService implements OnDestroy {
  private static readonly CHANNEL_NAME = 'rl-matrices-riesgos-sync';
  private readonly sessionScope = inject(SessionScopeService, { optional: true });
  private readonly tabId = `${Date.now()}-${Math.random().toString(36).slice(2)}`;
  private readonly changesSubject = new Subject<MatricesRiesgosSyncEvent>();
  private readonly channel: BroadcastChannel | null = typeof BroadcastChannel !== 'undefined'
    ? new BroadcastChannel(MatricesRiesgosSyncService.CHANNEL_NAME)
    : null;

  readonly changes$ = this.changesSubject.asObservable();

  constructor() {
    if (this.channel) {
      this.channel.onmessage = (message: MessageEvent<MatricesRiesgosSyncEvent>) => {
        const data = message?.data;
        if (!data || data.originTabId === this.tabId) return;
        const currentEpoch = this.sessionScope?.current() ?? 0;
        if (typeof data.sessionEpoch === 'number' && data.sessionEpoch !== currentEpoch) return;
        this.changesSubject.next(data);
      };
    }
  }

  notifyChange(source: MatricesRiesgosSyncSource, evaluationId?: number | null): void {
    const event: MatricesRiesgosSyncEvent = {
      source,
      evaluationId: evaluationId ?? null,
      timestamp: Date.now(),
      originTabId: this.tabId,
      sessionEpoch: this.sessionScope?.current() ?? 0
    };
    this.changesSubject.next(event);
    try {
      this.channel?.postMessage(event);
    } catch {
      // BroadcastChannel may be closed during teardown; local subscribers already received event.
    }
  }

  ngOnDestroy(): void {
    this.channel?.close();
    this.changesSubject.complete();
  }
}
