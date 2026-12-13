import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { LoginResponse, StaffRole } from './admin.models';

const KEY = 'mbb_admin_session';

/**
 * Keeps the admin's login token. It is stored in sessionStorage (cleared when the tab/browser closes) and also
 * expires with the token (60 minutes by default). Logging out simply forgets the token.
 */
@Injectable({ providedIn: 'root' })
export class AdminAuth {
  private readonly http = inject(HttpClient);
  readonly session = signal<LoginResponse | null>(this.load());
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
    this.session.set(null);
    this.save(null);
    if (token) {
      this.http.post('/api/admin/auth/logout', {}, { headers: { Authorization: `Bearer ${token}` } }).subscribe({ error: () => undefined });
    }
  }

  /** Replace the current login (used after a password change, which returns a fresh token). */
  adopt(s: LoginResponse): void { this.session.set(s); this.save(s); }

  /** The token, or null if missing/expired. */
  token(): string | null { return this.isLoggedIn() ? this.session()!.token : null; }

  private load(): LoginResponse | null {
    try { const raw = sessionStorage.getItem(KEY); return raw ? JSON.parse(raw) as LoginResponse : null; } catch { return null; }
  }
  private save(s: LoginResponse | null): void {
    try { if (s) sessionStorage.setItem(KEY, JSON.stringify(s)); else sessionStorage.removeItem(KEY); } catch { /* storage unavailable */ }
  }
}
