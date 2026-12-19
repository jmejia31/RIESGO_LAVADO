import { Injectable, OnDestroy } from '@angular/core';
import { Observable, Subject, filter, merge, of, switchMap, take, timer } from 'rxjs';

export type SessionCloseOutcome = 'revocada' | 'sin-sesion-servidor' | 'local-only';

export interface SessionCloseState {
  id: string;
  owner: string;
  status: 'closing' | 'closed';
  startedAt: number;
  heartbeatAt: number;
  outcome?: SessionCloseOutcome;
  reconciliationRequired?: boolean;
}

export interface SessionCloseTicket {
  id: string;
  owner: string;
  acquired: boolean;
}

/** Browser-wide scope for isolating authenticated reads across identities/tabs. */
@Injectable({ providedIn: 'root' })
export class SessionScopeService implements OnDestroy {
  static readonly CLOSE_LEASE_MS = 10_000;
  static readonly EPOCH_STORAGE_KEY = 'rl_session_scope_epoch';

  private readonly closeKey = 'rl_session_close_state';
  private readonly instanceId = `${Date.now()}-${Math.random().toString(36).slice(2)}`;
  private epoch = this.readEpoch();
  private readonly closeChanges$ = new Subject<SessionCloseState>();
  private heartbeatTimer: ReturnType<typeof setInterval> | null = null;

  constructor() {
    if (typeof window !== 'undefined') {
      window.addEventListener('storage', this.onStorage);
      window.addEventListener('pagehide', this.onPageHide);
    }
  }

  ngOnDestroy(): void {
    if (typeof window !== 'undefined') {
      window.removeEventListener('storage', this.onStorage);
      window.removeEventListener('pagehide', this.onPageHide);
    }
    this.stopHeartbeat();
    this.closeChanges$.complete();
  }

  current(): number {
    this.epoch = Math.max(this.epoch, this.readEpoch());
    return this.epoch;
  }
  isCurrent(scope: number): boolean { return scope === this.current(); }

  advance(): number {
    this.epoch = this.current() + 1;
    localStorage.setItem(SessionScopeService.EPOCH_STORAGE_KEY, String(this.epoch));
    return this.epoch;
  }

  /**
   * Acquires the browser-wide close lease or returns the active lease owned by
   * another tab. An orphaned lease is closed as local-only; it is never
   * presented as a successful server revocation.
   */
  beginClose(): SessionCloseTicket {
    this.advance();
    const current = this.readCloseState();
    if (current?.status === 'closing' && this.isLeaseActive(current)) {
      return { id: current.id, owner: current.owner, acquired: false };
    }

    if (current?.status === 'closing') this.closeAsLocalOnly(current);

    const now = Date.now();
    const state: SessionCloseState = {
      id: `${now}-${Math.random().toString(36).slice(2)}`,
      owner: this.instanceId,
      status: 'closing',
      startedAt: now,
      heartbeatAt: now
    };
    this.persistCloseState(state);
    this.startHeartbeat(state.id);
    this.closeChanges$.next(state);
    return { id: state.id, owner: state.owner, acquired: true };
  }

  finishClose(id: string, outcome: SessionCloseOutcome): void {
    const current = this.readCloseState();
    if (current?.id !== id || current.owner !== this.instanceId || current.status !== 'closing') return;
    this.stopHeartbeat();
    const state: SessionCloseState = {
      ...current,
      status: 'closed',
      outcome,
      reconciliationRequired: outcome === 'local-only',
      heartbeatAt: Date.now()
    };
    this.persistCloseState(state);
    this.closeChanges$.next(state);
  }

  needsReconciliation(id: string): boolean {
    const state = this.readCloseState();
    return state?.id === id && state.status === 'closed' && state.reconciliationRequired === true;
  }

  finishReconciliation(id: string, outcome: SessionCloseOutcome): void {
    const state = this.readCloseState();
    if (state?.id !== id || state.status !== 'closed' || !state.reconciliationRequired) return;
    this.persistCloseState({ ...state, outcome, reconciliationRequired: false });
  }

  /** Prevents a refresh from starting while another tab owns a live close. */
  hasActiveClose(): boolean {
    const state = this.readCloseState();
    return state?.status === 'closing' && this.isLeaseActive(state);
  }

  ownsClose(id: string): boolean {
    const state = this.readCloseState();
    return state?.id === id && state.owner === this.instanceId && state.status === 'closing';
  }

  /**
   * Resolves the current close state. A live owner is awaited; a missing owner
   * is recovered after its lease expires and marked local-only so the next
   * login can perform an explicit server-side reconciliation.
   */
  waitForClose(): Observable<SessionCloseState | null> {
    const state = this.readCloseState();
    if (!state || state.status === 'closed') return of(state);

    const close$ = this.closeChanges$.pipe(
      filter(change => change.id === state.id && change.status === 'closed'),
      switchMap(change => {
        const current = this.readCloseState();
        return current?.id === change.id ? of(change) : this.waitForClose();
      }),
      take(1)
    );
    const remainingMs = Math.max(1, state.heartbeatAt + SessionScopeService.CLOSE_LEASE_MS - Date.now() + 1);
    const recovery$ = timer(remainingMs).pipe(
      switchMap(() => {
        const current = this.readCloseState();
        if (!current || current.status === 'closed') return of(current);
        const recovered = this.recoverIfOrphaned(current);
        return recovered ? of(recovered) : this.waitForClose();
      })
    );
    return merge(close$, recovery$).pipe(take(1));
  }

  markLoginStarted(): void {
    const state = this.readCloseState();
    if (state?.status === 'closed') localStorage.removeItem(this.closeKey);
    this.advance();
  }

  private readonly onPageHide = (): void => {
    const state = this.readCloseState();
    if (state?.status === 'closing' && state.owner === this.instanceId) {
      this.closeAsLocalOnly(state);
    }
  };

  private readonly onStorage = (event: StorageEvent): void => {
    if (event.key === SessionScopeService.EPOCH_STORAGE_KEY && event.newValue) {
      const incoming = Number(event.newValue);
      if (Number.isFinite(incoming) && incoming > this.epoch) this.epoch = incoming;
    }
    if (event.key === this.closeKey && event.newValue) {
      const state = this.parseCloseState(event.newValue);
      if (state) this.closeChanges$.next(state);
    }
  };

  private startHeartbeat(id: string): void {
    this.stopHeartbeat();
    const beat = () => {
      const current = this.readCloseState();
      if (current?.id !== id || current.owner !== this.instanceId || current.status !== 'closing') {
        this.stopHeartbeat();
        return;
      }
      this.persistCloseState({ ...current, heartbeatAt: Date.now() });
    };
    this.heartbeatTimer = setInterval(beat, Math.floor(SessionScopeService.CLOSE_LEASE_MS / 3));
  }

  private stopHeartbeat(): void {
    if (!this.heartbeatTimer) return;
    clearInterval(this.heartbeatTimer);
    this.heartbeatTimer = null;
  }

  private recoverIfOrphaned(state: SessionCloseState): SessionCloseState | null {
    if (state.status !== 'closing' || this.isLeaseActive(state)) return null;
    return this.closeAsLocalOnly(state);
  }

  private closeAsLocalOnly(state: SessionCloseState): SessionCloseState {
    if (state.owner === this.instanceId) this.stopHeartbeat();
    const recovered: SessionCloseState = {
      ...state,
      status: 'closed',
      outcome: 'local-only',
      reconciliationRequired: true,
      heartbeatAt: Date.now()
    };
    this.persistCloseState(recovered);
    this.closeChanges$.next(recovered);
    return recovered;
  }

  private isLeaseActive(state: SessionCloseState): boolean {
    return state.owner.length > 0
      && state.heartbeatAt > 0
      && Date.now() - state.heartbeatAt < SessionScopeService.CLOSE_LEASE_MS;
  }

  private readEpoch(): number {
    const value = Number(localStorage.getItem(SessionScopeService.EPOCH_STORAGE_KEY));
    return Number.isFinite(value) && value >= 0 ? value : 0;
  }

  private readCloseState(): SessionCloseState | null {
    const raw = localStorage.getItem(this.closeKey);
    return raw ? this.parseCloseState(raw) : null;
  }

  private parseCloseState(raw: string): SessionCloseState | null {
    try {
      const parsed = JSON.parse(raw) as Partial<SessionCloseState>;
      if (!parsed.id || (parsed.status !== 'closing' && parsed.status !== 'closed')) return null;
      return {
        id: parsed.id,
        owner: typeof parsed.owner === 'string' ? parsed.owner : '',
        status: parsed.status,
        startedAt: Number.isFinite(parsed.startedAt) ? Number(parsed.startedAt) : 0,
        heartbeatAt: Number.isFinite(parsed.heartbeatAt) ? Number(parsed.heartbeatAt) : 0,
        outcome: parsed.outcome,
        reconciliationRequired: parsed.reconciliationRequired === true
      };
    } catch { return null; }
  }

  private persistCloseState(state: SessionCloseState): void {
    localStorage.setItem(this.closeKey, JSON.stringify(state));
  }
}
