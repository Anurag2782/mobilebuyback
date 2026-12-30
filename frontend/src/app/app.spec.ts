import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { SITE } from './core/site-config';

describe('App shell', () => {
  it('renders the shop name, a sell button and the estimate disclaimer footer', async () => {
    await TestBed.configureTestingModule({ imports: [App], providers: [provideRouter([])] }).compileComponents();
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const headerLogo = el.querySelector('.site-header .logo__image') as HTMLImageElement | null;
    const footerLogo = el.querySelector('footer .logo__image') as HTMLImageElement | null;
    expect(headerLogo?.getAttribute('src')).toBe('/logo-mark.png');
    expect(el.querySelector('.site-header .logo__name')?.textContent).toContain(SITE.shopName);
    expect(footerLogo?.getAttribute('src')).toBe('/logo-mark.png');
    expect(footerLogo?.parentElement?.textContent).toContain(SITE.shopName);
    expect(el.querySelector('a[href="/admin/login"]')?.textContent).toContain('Staff login');
    expect(el.textContent).toContain('Sell a phone');
    expect(el.querySelector('footer')?.textContent).toContain('indicative estimates');
  });
});
