import { TestBed } from '@angular/core/testing';
import { SessionCloseState, SessionScopeService } from './session-scope.service';

describe('SessionScopeService', () => {
  let service: SessionScopeService;

  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date('2026-08-24T16:00:00.000Z'));
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [SessionScopeService] });
    service = TestBed.inject(SessionScopeService);
  });

  afterEach(() => {
    service.ngOnDestroy();
    localStorage.clear();
    vi.clearAllTimers();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('no reemplaza un cierre activo cuando otra pestaña intenta cerrar simultáneamente', () => {
    const otherTab = new SessionScopeService();
    const ownerTicket = service.beginClose();
    const competingTicket = otherTab.beginClose();

    expect(competingTicket.acquired).toBe(false);
    expect(competingTicket.id).toBe(ownerTicket.id);

    let completed: string | undefined;
    otherTab.waitForClose().subscribe(state => completed = state?.outcome);
    service.finishClose(ownerTicket.id, 'revocada');
    window.dispatchEvent(new StorageEvent('storage', {
      key: 'rl_session_close_state',
      newValue: localStorage.getItem('rl_session_close_state')
    }));

    expect(completed).toBe('revocada');
    otherTab.ngOnDestroy();
  });

  it('recupera un cierre huérfano como local-only sin fingir revocación', () => {
    const staleAt = Date.now() - SessionScopeService.CLOSE_LEASE_MS - 1;
    localStorage.setItem('rl_session_close_state', JSON.stringify({
      id: 'cierre-de-pestana-cerrada',
      owner: 'pestana-cerrada',
      status: 'closing',
      startedAt: staleAt,
      heartbeatAt: staleAt
    }));

    let recovered: SessionCloseState | null = null;
    service.waitForClose().subscribe(state => recovered = state);
    vi.advanceTimersByTime(SessionScopeService.CLOSE_LEASE_MS + 1);
    const finalState = recovered as SessionCloseState | null;

    expect(finalState?.outcome).toBe('local-only');
    expect(finalState?.reconciliationRequired).toBe(true);
    expect(JSON.parse(localStorage.getItem('rl_session_close_state') ?? '{}').status).toBe('closed');
  });

  it('libera el cierre al recargar o cerrar la pestaña propietaria', () => {
    const ticket = service.beginClose();
    window.dispatchEvent(new Event('pagehide'));
    service.finishClose(ticket.id, 'local-only');
    const state = JSON.parse(localStorage.getItem('rl_session_close_state') ?? '{}') as { id?: string; status?: string; outcome?: string; reconciliationRequired?: boolean };

    expect(state.id).toBe(ticket.id);
    expect(state.status).toBe('closed');
    expect(state.outcome).toBe('local-only');
    expect(state.reconciliationRequired).toBe(true);
  });

  it('no resuelve el cierre viejo mientras otra pestaña ya tiene un lease nuevo', () => {
    const staleAt = Date.now() - SessionScopeService.CLOSE_LEASE_MS - 1;
    const oldState = {
      id: 'cierre-huerfano-anterior',
      owner: 'pestana-anterior',
      status: 'closing' as const,
      startedAt: staleAt,
      heartbeatAt: staleAt
    };
    localStorage.setItem('rl_session_close_state', JSON.stringify(oldState));

    const resultados: SessionCloseState[] = [];
    service.waitForClose().subscribe(state => {
      if (state) resultados.push(state);
    });

    const replacement = new SessionScopeService();
    const newTicket = replacement.beginClose();
    const newState = JSON.parse(localStorage.getItem('rl_session_close_state') ?? '{}') as SessionCloseState;

    window.dispatchEvent(new StorageEvent('storage', {
      key: 'rl_session_close_state',
      newValue: JSON.stringify({ ...oldState, status: 'closed', outcome: 'local-only', reconciliationRequired: true })
    }));
    window.dispatchEvent(new StorageEvent('storage', {
      key: 'rl_session_close_state',
      newValue: JSON.stringify(newState)
    }));

    expect(resultados).toHaveLength(0);

    replacement.finishClose(newTicket.id, 'revocada');
    window.dispatchEvent(new StorageEvent('storage', {
      key: 'rl_session_close_state',
      newValue: localStorage.getItem('rl_session_close_state')
    }));

    expect(resultados).toHaveLength(1);
    expect(resultados[0].id).toBe(newTicket.id);
    expect(resultados[0].outcome).toBe('revocada');
    replacement.ngOnDestroy();
  });
});
