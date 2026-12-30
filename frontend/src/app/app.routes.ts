import { Routes } from '@angular/router';
import { requireAnswers, requireQuote, requireSubmission, requireVariant } from './core/guards';

// Customer site lives at "/". The admin dashboard (Phase 5) will be lazy-loaded at "/admin".
export const routes: Routes = [
  { path: '', title: 'Sell Your Old Phone | Recell Hub', loadComponent: () => import('./pages/home').then(m => m.Home) },
  { path: 'sell', title: 'Choose brand', loadComponent: () => import('./pages/brand-select').then(m => m.BrandSelect) },
  { path: 'sell/brand/:id', title: 'Choose model', loadComponent: () => import('./pages/model-select').then(m => m.ModelSelect) },
  { path: 'sell/model/:id', title: 'Choose version', loadComponent: () => import('./pages/variant-select').then(m => m.VariantSelect) },
  { path: 'sell/condition', title: 'Phone condition', canActivate: [requireVariant], loadComponent: () => import('./pages/condition-form-page').then(m => m.ConditionFormPage) },
  { path: 'sell/estimate', title: 'Your estimate', canActivate: [requireAnswers], loadComponent: () => import('./pages/estimate').then(m => m.Estimate) },
  { path: 'sell/details', title: 'Your details', canActivate: [requireQuote], loadComponent: () => import('./pages/details').then(m => m.Details) },
  { path: 'sell/done', title: 'Request received', canActivate: [requireSubmission], loadComponent: () => import('./pages/confirmation').then(m => m.Confirmation) },
  { path: 'track', title: 'Track your request', loadComponent: () => import('./pages/track').then(m => m.Track) },
  { path: 'terms', title: 'Terms and privacy', loadComponent: () => import('./pages/legal').then(m => m.Legal) },
  { path: 'admin', loadChildren: () => import('./admin/admin.routes').then(m => m.ADMIN_ROUTES) },
  { path: 'track/recover', title: 'Find my reference number', loadComponent: () => import('./pages/recover').then(m => m.Recover) },
  { path: 'bill/:token', title: 'Your bill', loadComponent: () => import('./pages/bill').then(m => m.Bill) },
  { path: 'bill', title: 'Your bill', loadComponent: () => import('./pages/bill').then(m => m.Bill) },
  { path: 'enquiry/:type', title: 'Enquiry form', loadComponent: () => import('./pages/enquiry').then(m => m.EnquiryPage) },
  // Keep this last: it matches every address.
  { path: '**', title: 'Not found', loadComponent: () => import('./pages/not-found').then(m => m.NotFound) },
];
