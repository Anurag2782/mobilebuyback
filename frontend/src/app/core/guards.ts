import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SellFlow } from './sell-flow';

// If someone opens a later page directly (or reloads), send them back to the start of the flow.
const need = (check: (f: SellFlow) => boolean): CanActivateFn => () => {
  const flow = inject(SellFlow);
  return check(flow) ? true : inject(Router).createUrlTree(['/sell']);
};

export const requireVariant = need(f => f.variant() !== null);
export const requireAnswers = need(f => f.variant() !== null && f.optionIds() !== null);
export const requireQuote = need(f => f.variant() !== null && f.optionIds() !== null && f.quote() !== null
  && f.quote()!.outcome !== 'Ineligible');
export const requireSubmission = need(f => f.submission() !== null);
