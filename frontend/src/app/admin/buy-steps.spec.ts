import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { visibleQuestions } from '../core/condition-form';
import { BuySteps } from './buy-steps';
import { OpsApi } from './ops-api';

describe('BuySteps', () => {
  it('asks for ID proof first, and for the payment code only once the ID is in', async () => {
    for (const idComplete of [false, true]) {
      TestBed.resetTestingModule();
      const api = {
        checks: () => of({ otpRequired: true, arrivalVerified: false, paymentVerified: false, idComplete, missingId: idComplete ? [] : ['ID proof: add a photo of the ID.'] }),
        payee: () => of({ method: null, remaining: 100 }),
      };
      await TestBed.configureTestingModule({ imports: [BuySteps], providers: [{ provide: OpsApi, useValue: api }] }).compileComponents();
      const f = TestBed.createComponent(BuySteps);
      f.componentRef.setInput('base', '/api/agent/pickups/1');
      await f.whenStable();
      const text = (f.nativeElement as HTMLElement).textContent!;
      expect(text).toContain('Pay the customer');
      expect(text.includes('add a photo of the ID')).toBe(!idComplete);
      expect(text.includes('Customer confirms the payment')).toBe(idComplete);
    }
  });
});

describe('follow-up questions', () => {
  const q = (id: number, showWhenOptionId: number | null, ...options: number[]) => ({ id, showWhenOptionId, options: options.map(o => ({ id: o })) });
  const all = [q(1, null, 10, 11), q(2, 10, 20), q(3, 20, 30)];
  const ids = (chosen: number[]) => visibleQuestions(all, chosen).map(x => x.id);

  it('appear only while the whole chain of parent answers is chosen', () => {
    expect(ids([])).toEqual([1]);
    expect(ids([10])).toEqual([1, 2]);
    expect(ids([10, 20])).toEqual([1, 2, 3]);
    expect(ids([11, 20])).toEqual([1]);
  });
});
