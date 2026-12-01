import { Injectable } from '@angular/core';
import { Observable, Subject, filter, map, of, take } from 'rxjs';

type SessionCloseState = {
  id: string;
  status: 'closing' | 'closed';
  outcome?: 'revocada' | 'sin-sesion-servidor' | 'local-only';
};

/** Browser-wide scope for isolating authenticated reads across identities/tabs. */
@Injectable({ providedIn: 'root' })
export class SessionScopeService {
  private readonly epochKey = 'rl_session_scope_epoch';
  private readonly closeKey = 'rl_session_close_state';
  private epoch = this.readEpoch();
  private readonly closeChanges$ = new Subject<SessionCloseState>();

  constructor() {
    if (typeof window !== 'undefined') window.addEventListener('storage', this.onStorage);
  }

  current(): number { return this.epoch; }
  isCurrent(scope: number): boolean { return scope === this.epoch; }

  advance(): number {
    this.epoch += 1;
    localStorage.setItem(this.epochKey, String(this.epoch));
    return this.epoch;
  }

  beginClose(): string {
    this.advance();
    const state: SessionCloseState = {
      id: `${Date.now()}-${Math.random().toString(36).slice(2)}`,
      status: 'closing'
    };
    this.persistCloseState(state);
    this.closeChanges$.next(state);
    return state.id;
  }

  finishClose(id: string, outcome: SessionCloseState['outcome']): void {
    const current = this.readCloseState();
    if (current?.id !== id) return;
    const state: SessionCloseState = { ...current, status: 'closed', outcome };
    this.persistCloseState(state);
    this.closeChanges$.next(state);
  }

  waitForClose(): Observable<void> {
    const state = this.readCloseState();
    if (!state || state.status === 'closed') return of(void 0);
    return this.closeChanges$.pipe(
      filter(change => change.id === state.id && change.status === 'closed'),
      take(1),
      map(() => void 0)
    );
  }

  markLoginStarted(): void {
    const state = this.readCloseState();
    if (state?.status === 'closed') localStorage.removeItem(this.closeKey);
    this.advance();
  }

  private readonly onStorage = (event: StorageEvent): void => {
    if (event.key === this.epochKey && event.newValue) {
      const incoming = Number(event.newValue);
      if (Number.isFinite(incoming) && incoming > this.epoch) this.epoch = incoming;
    }
    if (event.key === this.closeKey && event.newValue) {
      const state = this.parseCloseState(event.newValue);
      if (state) this.closeChanges$.next(state);
    }
  };

  private readEpoch(): number {
    const value = Number(localStorage.getItem(this.epochKey));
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
      return { id: parsed.id, status: parsed.status, outcome: parsed.outcome };
    } catch { return null; }
  }

  private persistCloseState(state: SessionCloseState): void {
    localStorage.setItem(this.closeKey, JSON.stringify(state));
  }
}
