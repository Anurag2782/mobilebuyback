import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { AdminAuth } from './admin-auth';
import { LoginResponse } from './admin.models';

/** A tiny in-memory stand-in for BroadcastChannel so two "tabs" (two AdminAuth objects) can talk in a test. */
class FakeChannel {
  static all: FakeChannel[] = [];
  private listeners: ((e: { data: unknown }) => void)[] = [];
  constructor(public name: string) { FakeChannel.all.push(this); }
  addEventListener(_t: string, fn: (e: { data: unknown }) => void) { this.listeners.push(fn); }
  postMessage(data: unknown) { for (const c of FakeChannel.all) if (c !== this && c.name === this.name) queueMicrotask(() => c.listeners.forEach(l => l({ data: JSON.parse(JSON.stringify(data)) }))); }
}

const session = (minutes = 60): LoginResponse => ({ token: 'tok', expiresAtUtc: new Date(Date.now() + minutes * 60_000).toISOString(), email: 'o@shop.test', displayName: 'Owner', role: 'Admin' });
const newTab = () => TestBed.runInInjectionContext(() => new AdminAuth());

describe('login shared between browser tabs', () => {
  beforeEach(() => { sessionStorage.clear(); FakeChannel.all = []; vi.stubGlobal('BroadcastChannel', FakeChannel); TestBed.configureTestingModule({ providers: [provideHttpClient()] }); });
  afterEach(() => { vi.unstubAllGlobals(); sessionStorage.clear(); });

  it('a tab opened later borrows the login from an open tab (no redirect to the login page)', async () => {
    const first = newTab(); first.adopt(session());
    sessionStorage.clear();                                   // a new tab starts with empty sessionStorage
    const second = newTab();
    expect(second.isLoggedIn()).toBe(false);
    expect(await second.restoreFromOtherTabs(200)).toBe(true);
    expect(second.token()).toBe('tok'); expect(second.role()).toBe('Admin');
  });

  it('says no when no other tab has a login', async () => {
    const lonely = newTab();
    expect(await lonely.restoreFromOtherTabs(30)).toBe(false);
  });

  it('never borrows an expired login', async () => {
    const first = newTab(); first.session.set(session(-5));
    sessionStorage.clear();
    const second = newTab();
    expect(await second.restoreFromOtherTabs(30)).toBe(false);
  });

  it('logging out in one tab logs out the others', async () => {
    const a = newTab(); a.adopt(session()); sessionStorage.clear();
    const b = newTab(); await b.restoreFromOtherTabs(200);
    expect(b.isLoggedIn()).toBe(true);
    a.logout(); await new Promise(r => setTimeout(r));
    expect(b.isLoggedIn()).toBe(false);
  });

  it('forgetting an expired token in one tab does not log out a tab that is still valid', async () => {
    const a = newTab(); a.adopt(session()); sessionStorage.clear();
    const b = newTab(); await b.restoreFromOtherTabs(200);
    b.clear(); await new Promise(r => setTimeout(r));
    expect(a.isLoggedIn()).toBe(true);
  });

  it('a new token after a password change reaches the other tabs', async () => {
    const a = newTab(); a.adopt(session(10)); sessionStorage.clear();
    const b = newTab(); await b.restoreFromOtherTabs(200);
    a.adopt({ ...session(60), token: 'fresh' }); await new Promise(r => setTimeout(r));
    expect(b.token()).toBe('fresh');
  });
});
