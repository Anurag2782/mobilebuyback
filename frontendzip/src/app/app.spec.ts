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
    expect(el.querySelector('.logo')?.textContent).toContain(SITE.shopName);
    expect(el.textContent).toContain('Sell a phone');
    expect(el.querySelector('footer')?.textContent).toContain('indicative estimates');
  });
});
