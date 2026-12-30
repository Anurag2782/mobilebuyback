import { TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { App } from '../app';
import { appliesToModel } from '../core/model-match';
import { copyText } from '../core/copy';
import { EnquiryPage } from './enquiry';

describe('client requirements v2', () => {
  it('asks model-specific questions only for matching phones', () => {
    expect(appliesToModel('Fold, Flip', 'Galaxy Z Fold 5')).toBe(true);
    expect(appliesToModel('Ultra, Note', 'Galaxy S23')).toBe(false);
    expect(appliesToModel(null, 'iPhone 13')).toBe(true);
  });

  it('copies on browsers without the modern clipboard', async () => {
    const original = navigator.clipboard;
    Object.defineProperty(navigator, 'clipboard', { value: undefined, configurable: true });
    const exec = vi.fn(() => true);
    document.execCommand = exec as unknown as typeof document.execCommand;
    expect(await copyText('MB-1234')).toBe(true);
    expect(exec).toHaveBeenCalledWith('copy');
    Object.defineProperty(navigator, 'clipboard', { value: original, configurable: true });
  });

  it('shows Coming Soon for the services that are not open yet', async () => {
    await TestBed.configureTestingModule({ imports: [App], providers: [provideRouter([])] }).compileComponents();
    const f = TestBed.createComponent(App);
    await f.whenStable();
    const el: HTMLElement = f.nativeElement;
    expect(el.textContent).not.toContain('Coming Soon');
    [...el.querySelectorAll('button')].find(b => b.textContent?.trim() === 'Laptops')!.click();
    await f.whenStable();
    expect(el.textContent).toContain('Coming Soon');
    expect(el.querySelectorAll('.social a').length).toBe(3);
  });

  it('sends the internship form with its type', async () => {
    await TestBed.configureTestingModule({ imports: [EnquiryPage], providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const f = TestBed.createComponent(EnquiryPage);
    f.componentRef.setInput('type', 'internship');
    await f.whenStable();
    const page = f.componentInstance as unknown as { form: { setValue(v: object): void }; send(): void };
    page.form.setValue({ name: 'Asha', mobile: '9876543210', email: '', city: 'Delhi', message: 'I would like to learn repairs.' });
    page.send();
    const req = TestBed.inject(HttpTestingController).expectOne('/api/enquiries');
    expect(req.request.body.type).toBe('Internship');
    req.flush(null);
  });
});
