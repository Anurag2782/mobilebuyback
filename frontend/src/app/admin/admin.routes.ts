import { Routes } from '@angular/router';
import { adminGuard, agentGuard, ownerGuard } from './admin-guard';

export const ADMIN_ROUTES: Routes = [
  { path: 'login', title: 'Admin login', loadComponent: () => import('./admin-login').then(m => m.AdminLogin) },
  {
    path: '', canActivate: [adminGuard], loadComponent: () => import('./admin-shell').then(m => m.AdminShell),
    children: [
      // Pickup agents: only their own page and their account.
      { path: 'my-pickups', title: 'My pickups', canActivate: [agentGuard], loadComponent: () => import('./agent-pickups').then(m => m.AgentPickups) },
      { path: 'account', title: 'My account', loadComponent: () => import('./admin-account').then(m => m.AdminAccount) },
      // Everything else is for the owner only.
      {
        path: '', canActivate: [ownerGuard],
        children: [
          { path: '', pathMatch: 'full', title: 'Dashboard', loadComponent: () => import('./admin-dashboard').then(m => m.AdminDashboard) },
          { path: 'requests', title: 'Requests', loadComponent: () => import('./admin-requests').then(m => m.AdminRequests) },
          { path: 'requests/:id', title: 'Request details', loadComponent: () => import('./admin-request-detail').then(m => m.AdminRequestDetail) },
          {
            path: 'catalogue', loadComponent: () => import('./admin-section').then(m => m.AdminSection),
            data: { heading: 'Phones and prices', links: [{ path: 'brands', label: 'Brands' }, { path: 'models', label: 'Models' }, { path: 'variants', label: 'Versions and base prices' }, { path: 'import', label: 'Import / export (Excel)' }, { path: 'pictures', label: 'Pictures' }] },
            children: [
              { path: '', pathMatch: 'full', redirectTo: 'brands' },
              { path: 'brands', title: 'Brands', loadComponent: () => import('./admin-brands').then(m => m.AdminBrands) },
              { path: 'models', title: 'Models', loadComponent: () => import('./admin-models').then(m => m.AdminModels) },
              { path: 'variants', title: 'Versions and base prices', loadComponent: () => import('./admin-variants').then(m => m.AdminVariants) },
              { path: 'pictures', title: 'Pictures', loadComponent: () => import('./admin-pictures').then(m => m.AdminPictures) },
              { path: 'import', title: 'Import / export prices', loadComponent: () => import('./admin-import').then(m => m.AdminImport) },
            ],
          },
          {
            path: 'logistics', loadComponent: () => import('./admin-section').then(m => m.AdminSection),
            data: { heading: 'Pickups and service area', links: [{ path: 'pickups', label: 'Pickup requests and times' }, { path: 'agents', label: 'Pickup agents' }, { path: 'inspection', label: 'Inspection requirements' }, { path: 'email', label: 'Email check' }, { path: 'pincodes', label: 'Service area (pincodes)' }, { path: 'enquiries', label: 'Partner and internship forms' }] },
            children: [
              { path: '', pathMatch: 'full', redirectTo: 'pickups' },
              { path: 'pickups', title: 'Pickups', loadComponent: () => import('./admin-pickups').then(m => m.AdminPickups) },
              { path: 'enquiries', title: 'Forms', loadComponent: () => import('./admin-enquiries').then(m => m.AdminEnquiries) },
              { path: 'agents', title: 'Pickup agents', loadComponent: () => import('./admin-agents').then(m => m.AdminAgents) },
              { path: 'inspection', title: 'Inspection requirements', loadComponent: () => import('./admin-inspection-settings').then(m => m.AdminInspectionSettings) },
              { path: 'email', title: 'Email check', loadComponent: () => import('./admin-email-test').then(m => m.AdminEmailTest) },
            { path: 'pincodes', title: 'Service area', loadComponent: () => import('./admin-pincodes').then(m => m.AdminPincodes) },
            ],
          },
          {
            path: 'pricing', loadComponent: () => import('./admin-section').then(m => m.AdminSection),
            data: { heading: 'Pricing rules', links: [{ path: 'rules', label: 'Rules' }, { path: 'limits', label: 'Limits' }, { path: 'questions', label: 'Questions and answers' }, { path: 'history', label: 'Change history' }] },
            children: [
              { path: '', pathMatch: 'full', redirectTo: 'rules' },
              { path: 'rules', title: 'Pricing rules', loadComponent: () => import('./admin-pricing-rules').then(m => m.AdminPricingRules) },
              { path: 'limits', title: 'Pricing limits', loadComponent: () => import('./admin-pricing-settings').then(m => m.AdminPricingSettings) },
              { path: 'questions', title: 'Questions and answers', loadComponent: () => import('./admin-questions').then(m => m.AdminQuestions) },
              { path: 'history', title: 'Pricing change history', loadComponent: () => import('./admin-pricing-history').then(m => m.AdminPricingHistory) },
            ],
          },
        ],
      },
    ],
  },
];
