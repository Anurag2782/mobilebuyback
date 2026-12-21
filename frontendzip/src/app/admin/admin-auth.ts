import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { LoginResponse, StaffRole } from './admin.models';

const KEY = 'mbb_admin_session';

const CHANNEL = 'mbb-admin-session';

/**
 * Keeps the admin's login token. It is stored in sessionStorage (cleared when the tab/browser closes) and also
 * expires with the token (60 minutes by default). Logging out simply forgets the token.
 *
 * sessionStorage belongs to ONE tab, so a link opened in a new tab (middle-click, "open in new tab") starts with no login.
 * To avoid sending people back to the login page, a new tab asks the other open tabs of this browser for the session over a
 * same-origin BroadcastChannel. Nothing is written to disk and nothing leaves the browser; when the last tab closes the login is gone.
 * Logging out in one tab logs out all of them.
 */
@Injectable({ providedIn: 'root' })
export class AdminAuth {
  private readonly http = inject(HttpClient);
  readonly session = signal<LoginResponse | null>(this.load());
  private readonly channel: BroadcastChannel | null = typeof BroadcastChannel === 'undefined' ? null : new BroadcastChannel(CHANNEL);
  private waiter: ((ok: boolean) => void) | null = null;

  constructor() { this.channel?.addEventListener('message', e => this.onMessage(e.data)); }
  readonly isLoggedIn = computed(() => {
    const s = this.session();
    return !!s && Date.parse(s.expiresAtUtc) > Date.now();
  });

  /** Old sessions saved before roles existed have no role: they were all the owner. */
  readonly role = computed<StaffRole>(() => this.session()?.role ?? 'Admin');

  login(email: string, password: string): Observable<LoginResponse> {
    return this.http.post<LoginResponse>('/api/admin/auth/login', { email, password }).pipe(
      tap(s => { this.session.set(s); this.save(s); }));
  }

  /**
   * Logs out here AND on the server (the server then refuses this token even if someone copied it).
   * The server call is best-effort: the browser forgets the token first, whatever happens.
   */
  logout(): void {
    const token = this.token();
    this.clear();
    this.channel?.postMessage({ type: 'logout' });            // the other tabs share this login, so they log out too
    if (token) {
      this.http.post('/api/admin/auth/logout', {}, { headers: { Authorization: `Bearer ${token}` } }).subscribe({ error: () => undefined });
    }
  }

  /** Forget the login in THIS tab only (an expired token must not log out tabs that still have a valid one). */
  clear(): void { this.session.set(null); this.save(null); }

  /** Replace the current login (used after a password change, which returns a fresh token). The other tabs get the new token too. */
  adopt(s: LoginResponse): void { this.session.set(s); this.save(s); this.channel?.postMessage({ type: 'session', session: s }); }

  /** A tab without a login asks the other open tabs for theirs. Resolves true if one answered with a valid session. */
  restoreFromOtherTabs(timeoutMs = 400): Promise<boolean> {
    if (this.isLoggedIn()) return Promise.resolve(true);
    const channel = this.channel;
    if (!channel) return Promise.resolve(false);
    return new Promise<boolean>(resolve => {
      const timer = setTimeout(() => { this.waiter = null; resolve(this.isLoggedIn()); }, timeoutMs);
      this.waiter = ok => { clearTimeout(timer); this.waiter = null; resolve(ok); };
      channel.postMessage({ type: 'request' });
    });
  }

  private onMessage(msg: { type?: string; session?: LoginResponse }): void {
    if (msg?.type === 'request') {
      if (this.isLoggedIn()) this.channel?.postMessage({ type: 'session', session: this.session() });
    } else if (msg?.type === 'session' && msg.session) {
      const s = msg.session;
      if (Date.parse(s.expiresAtUtc) <= Date.now()) return;
      const mine = this.session();
      if (!this.isLoggedIn() || (mine && Date.parse(s.expiresAtUtc) > Date.parse(mine.expiresAtUtc))) { this.session.set(s); this.save(s); this.waiter?.(true); }
    } else if (msg?.type === 'logout') {
      this.clear();
    }
  }

  /** The token, or null if missing/expired. */
  token(): string | null { return this.isLoggedIn() ? this.session()!.token : null; }

  private load(): LoginResponse | null {
    try { const raw = sessionStorage.getItem(KEY); return raw ? JSON.parse(raw) as LoginResponse : null; } catch { return null; }
  }
  private save(s: LoginResponse | null): void {
    try { if (s) sessionStorage.setItem(KEY, JSON.stringify(s)); else sessionStorage.removeItem(KEY); } catch { /* storage unavailable */ }
  }
}
