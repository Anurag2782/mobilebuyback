import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AdminAuth } from './admin-auth';
import { AdminShell } from './admin-shell';

@Component({ template: 'page' }) class Page {}

async function setup(role: 'Admin' | 'PickupAgent') {
  sessionStorage.clear();
  await TestBed.configureTestingModule({ imports: [AdminShell], providers: [provideRouter([{ path: '**', component: Page }])] }).compileComponents();
  TestBed.inject(AdminAuth).session.set({ token: 't', expiresAtUtc: new Date(Date.now() + 60_000).toISOString(), email: 'a@b.co', displayName: 'Anurag', role });
  const f = TestBed.createComponent(AdminShell); await f.whenStable();
  const el = f.nativeElement as HTMLElement;
  return {
    f, el,
    side: () => el.querySelector('aside.sidebar') as HTMLElement,
    menuBtn: () => el.querySelector('button.menu-btn') as HTMLButtonElement | null,
    backdrop: () => el.querySelector('.backdrop') as HTMLElement,
  };
}
const texts = (root: Element, sel: string) => Array.from(root.querySelectorAll(sel)).map(a => a.textContent!.trim());

describe('AdminShell: left sidebar and phone drawer', () => {
  it('owner: the sidebar lists every section, the signed-in name and Log out', async () => {
    const { side } = await setup('Admin');
    expect(texts(side(), '.side-nav a')).toEqual(['Dashboard', 'Requests', 'Phones and prices', 'Pickups and pincodes', 'Pricing rules', 'Account']);
    expect(side().textContent).toContain('Signed in as Anurag');
    expect(texts(side(), 'button')).toContain('Log out');
  });

  it('owner on a phone: Menu opens and closes the drawer and the dark backdrop', async () => {
    const { f, side, menuBtn, backdrop } = await setup('Admin');
    expect(side().classList.contains('open')).toBe(false); expect(menuBtn()!.getAttribute('aria-expanded')).toBe('false');
    menuBtn()!.click(); await f.whenStable();
    expect(side().classList.contains('open')).toBe(true); expect(menuBtn()!.getAttribute('aria-expanded')).toBe('true'); expect(backdrop().classList.contains('show')).toBe(true);
    backdrop().click(); await f.whenStable();
    expect(side().classList.contains('open')).toBe(false); expect(backdrop().classList.contains('show')).toBe(false);
  });

  it('owner: the drawer closes after choosing a page and with the Escape key', async () => {
    const { f, side, menuBtn } = await setup('Admin');
    menuBtn()!.click(); await f.whenStable();
    await TestBed.inject(Router).navigateByUrl('/admin/requests'); await f.whenStable();
    expect(side().classList.contains('open')).toBe(false);
    menuBtn()!.click(); await f.whenStable();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' })); await f.whenStable();
    expect(side().classList.contains('open')).toBe(false);
  });

  it('agent: only My pickups and Account, shown in the top bar on a phone, and no Menu button', async () => {
    const { el, side, menuBtn } = await setup('PickupAgent');
    expect(texts(side(), '.side-nav a')).toEqual(['My pickups', 'Account']);
    expect(texts(el, '.top-links a')).toEqual(['My pickups', 'Account']);
    expect(menuBtn()).toBeNull();
    expect(el.querySelector('.brand')!.textContent).toContain('Pickup agent');
    expect(el.querySelector('.brand')!.textContent).toContain('Recell Hub');
    expect(el.querySelector('.brand__logo')?.getAttribute('src')).toBe('/logo.png');
    expect(el.querySelector('.topbar__logo')?.getAttribute('src')).toBe('/logo.png');
  });
});
