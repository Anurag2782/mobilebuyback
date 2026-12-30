import { CatalogueImage, SiteSettings } from '../core/api.models';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PaymentInput, PickupInfo, Paged, RequestStatus } from './admin.models';
import { PickupStatus } from '../core/api.models';
import {
  BrandAdmin, DeviceAdmin, OptionAdmin, PricingAudit, PricingRuleAdmin, PricingSettings, QuestionAdmin, SaveBrand, SaveDevice,
  AgentComplete, AgentPickup, ApiCatalogueRequest, ApiCataloguePreview, AgentSale, BrandVisibility, EmailTestResult, StarterPreview, EvidenceKind, Inspection, InspectionRequirements, InvoiceAdmin, SaveIdentity, SaveInspection, SaveInspectionSettings, AssignPickup, CreateAgent, PickupAssignment, Staff, UpdateAgent,
  ImportApply, ImportPreview, PickupListItem, PickupSettings, PincodeAdmin, PincodeImportResult, SavePickupSettings, SavePincode, UpdatePickup,
  SaveOption, SavePricingRule, SavePricingSettings, SaveQuestion, SaveVariant, VariantAdmin,
} from './management.models';

/** Catalogue (brands, models, versions) and pricing management calls. All need the admin token (added by the interceptor). */
@Injectable({ providedIn: 'root' })
export class AdminManagementApi {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/admin';

  private save<T, B>(path: string, id: number | null, body: B): Observable<T> {
    return id === null ? this.http.post<T>(`${this.base}/${path}`, body) : this.http.put<T>(`${this.base}/${path}/${id}`, body);
  }

  brands(): Observable<BrandAdmin[]> { return this.http.get<BrandAdmin[]>(`${this.base}/brands`); }
  saveBrand(id: number | null, b: SaveBrand): Observable<BrandAdmin> { return this.save('brands', id, b); }
  deleteBrand(id: number): Observable<void> { return this.http.delete<void>(`${this.base}/brands/${id}`); }

  devices(brandId?: number): Observable<DeviceAdmin[]> {
    return this.http.get<DeviceAdmin[]>(`${this.base}/devices`, { params: brandId ? new HttpParams().set('brandId', brandId) : undefined });
  }
  devicesPage(q: { brandId?: number; search: string; page: number; pageSize: number }): Observable<Paged<DeviceAdmin>> {
    let p = new HttpParams().set('page', q.page).set('pageSize', q.pageSize);
    if (q.brandId) p = p.set('brandId', q.brandId);
    if (q.search.trim()) p = p.set('q', q.search.trim());
    return this.http.get<Paged<DeviceAdmin>>(`/api/admin/catalogue/devices/page`, { params: p });
  }
  variantsPage(q: { deviceId?: number; search: string; page: number; pageSize: number }): Observable<Paged<VariantAdmin>> {
    let p = new HttpParams().set('page', q.page).set('pageSize', q.pageSize);
    if (q.deviceId) p = p.set('deviceId', q.deviceId);
    if (q.search.trim()) p = p.set('q', q.search.trim());
    return this.http.get<Paged<VariantAdmin>>(`/api/admin/catalogue/variants/page`, { params: p });
  }
  saveDevice(id: number | null, d: SaveDevice): Observable<DeviceAdmin> { return this.save('devices', id, d); }
  deleteDevice(id: number): Observable<void> { return this.http.delete<void>(`${this.base}/devices/${id}`); }

  variants(deviceId?: number): Observable<VariantAdmin[]> {
    return this.http.get<VariantAdmin[]>(`${this.base}/variants`, { params: deviceId ? new HttpParams().set('deviceId', deviceId) : undefined });
  }
  saveVariant(id: number | null, v: SaveVariant): Observable<VariantAdmin> { return this.save('variants', id, v); }
  deleteVariant(id: number): Observable<void> { return this.http.delete<void>(`${this.base}/variants/${id}`); }

  questions(): Observable<QuestionAdmin[]> { return this.http.get<QuestionAdmin[]>(`${this.base}/condition-questions`); }
  saveQuestion(id: number | null, q: SaveQuestion): Observable<QuestionAdmin> { return this.save('condition-questions', id, q); }
  saveOption(questionId: number, optionId: number | null, o: SaveOption): Observable<OptionAdmin> {
    return optionId === null
      ? this.http.post<OptionAdmin>(`${this.base}/condition-questions/${questionId}/options`, o)
      : this.http.put<OptionAdmin>(`${this.base}/condition-options/${optionId}`, o);
  }

  rules(questionId?: number): Observable<PricingRuleAdmin[]> {
    return this.http.get<PricingRuleAdmin[]>(`${this.base}/pricing-rules`, { params: questionId ? new HttpParams().set('questionId', questionId) : undefined });
  }
  saveRule(id: number | null, r: SavePricingRule): Observable<PricingRuleAdmin> { return this.save('pricing-rules', id, r); }
  deleteRule(id: number): Observable<void> { return this.http.delete<void>(`${this.base}/pricing-rules/${id}`); }

  settings(): Observable<PricingSettings> { return this.http.get<PricingSettings>(`${this.base}/pricing-settings`); }
  saveSettings(s: SavePricingSettings): Observable<PricingSettings> { return this.http.put<PricingSettings>(`${this.base}/pricing-settings`, s); }

  audit(page: number): Observable<Paged<PricingAudit>> {
    return this.http.get<Paged<PricingAudit>>(`${this.base}/pricing-audit`, { params: new HttpParams().set('page', page).set('pageSize', 20) });
  }

  // ----- pincodes -----
  pincodes(search: string, page: number): Observable<Paged<PincodeAdmin>> {
    let p = new HttpParams().set('page', page).set('pageSize', 50);
    if (search.trim()) p = p.set('search', search.trim());
    return this.http.get<Paged<PincodeAdmin>>(`${this.base}/pincodes`, { params: p });
  }
  savePincode(id: number | null, b: SavePincode): Observable<PincodeAdmin> { return this.save('pincodes', id, b); }
  deletePincode(id: number): Observable<void> { return this.http.delete<void>(`${this.base}/pincodes/${id}`); }
  bulkPincodes(text: string): Observable<PincodeImportResult> { return this.http.post<PincodeImportResult>(`${this.base}/pincodes/bulk`, { text }); }
  importPincodes(file: File): Observable<PincodeImportResult> { return this.http.post<PincodeImportResult>(`${this.base}/pincodes/import`, this.form(file)); }

  // ----- pickups -----
  pickups(status: PickupStatus | '', date: string, page: number): Observable<Paged<PickupListItem>> {
    let p = new HttpParams().set('page', page).set('pageSize', 20);
    if (status) p = p.set('status', status);
    if (date) p = p.set('date', date);
    return this.http.get<Paged<PickupListItem>>(`${this.base}/pickups`, { params: p });
  }
  updatePickup(id: number, b: UpdatePickup): Observable<PickupInfo> { return this.http.put<PickupInfo>(`${this.base}/pickups/${id}`, b); }
  assignPickup(id: number, b: AssignPickup): Observable<PickupInfo> { return this.http.put<PickupInfo>(`${this.base}/pickups/${id}/assign`, b); }
  pickupAssignments(id: number): Observable<PickupAssignment[]> { return this.http.get<PickupAssignment[]>(`${this.base}/pickups/${id}/assignments`); }

  // ----- pickup agents (staff logins) -----
  agents(): Observable<Staff[]> { return this.http.get<Staff[]>(`${this.base}/agents`); }
  createAgent(b: CreateAgent): Observable<Staff> { return this.http.post<Staff>(`${this.base}/agents`, b); }
  updateAgent(id: number, b: UpdateAgent): Observable<Staff> { return this.http.put<Staff>(`${this.base}/agents/${id}`, b); }
  resetAgentPassword(id: number, password: string): Observable<void> { return this.http.put<void>(`${this.base}/agents/${id}/password`, { password }); }

  // ----- the agent's own pickups (/api/agent: only the agent's login can call these) -----
  agentPickups(scope: 'open' | 'done'): Observable<AgentPickup[]> { return this.http.get<AgentPickup[]>('/api/agent/pickups', { params: new HttpParams().set('scope', scope) }); }
  agentComplete(id: number, b: AgentComplete): Observable<PickupInfo> { return this.http.put<PickupInfo>(`/api/agent/pickups/${id}/complete`, b); }

  // ----- inspection: 'admin' uses the request id, 'agent' uses the agent's own pickup id -----
  private inspectionUrl(mode: 'admin' | 'agent', id: number): string { return mode === 'admin' ? `/api/admin/buyback-requests/${id}/inspection` : `/api/agent/pickups/${id}/inspection`; }
  inspection(mode: 'admin' | 'agent', id: number): Observable<Inspection> { return this.http.get<Inspection>(this.inspectionUrl(mode, id)); }
  saveInspection(mode: 'admin' | 'agent', id: number, b: SaveInspection): Observable<Inspection> { return this.http.put<Inspection>(this.inspectionUrl(mode, id), b); }
  completeInspection(mode: 'admin' | 'agent', id: number): Observable<Inspection> { return this.http.post<Inspection>(this.inspectionUrl(mode, id) + '/complete', {}); }

  // ----- inspection evidence (same urls for owner and agent; the agent's are limited to their own pickup) -----
  uploadInspectionPhoto(mode: 'admin' | 'agent', id: number, kind: EvidenceKind, file: File): Observable<Inspection> {
    const f = new FormData(); f.append('kind', kind); f.append('file', file, file.name);
    return this.http.post<Inspection>(this.inspectionUrl(mode, id) + '/photos', f);
  }
  deleteInspectionPhoto(mode: 'admin' | 'agent', id: number, photoId: number): Observable<Inspection> { return this.http.delete<Inspection>(`${this.inspectionUrl(mode, id)}/photos/${photoId}`); }
  inspectionPhoto(mode: 'admin' | 'agent', id: number, photoId: number): Observable<Blob> { return this.http.get(`${this.inspectionUrl(mode, id)}/photos/${photoId}`, { responseType: 'blob' }); }
  saveIdentity(mode: 'admin' | 'agent', id: number, b: SaveIdentity): Observable<Inspection> { return this.http.put<Inspection>(this.inspectionUrl(mode, id) + '/identity', b); }
  inspectionSettings(): Observable<InspectionRequirements> { return this.http.get<InspectionRequirements>(`${this.base}/inspection-settings`); }
  saveInspectionSettings(b: SaveInspectionSettings): Observable<InspectionRequirements> { return this.http.put<InspectionRequirements>(`${this.base}/inspection-settings`, b); }

  // ----- the agent buys the phone at the door (only the agent's own pickup) -----
  agentSale(id: number): Observable<AgentSale> { return this.http.get<AgentSale>(`/api/agent/pickups/${id}/sale`); }
  agentSaleOffer(id: number, amount: number, reason: string | null): Observable<AgentSale> { return this.http.put<AgentSale>(`/api/agent/pickups/${id}/sale/offer`, { amount, reason }); }
  agentSaleStatus(id: number, status: RequestStatus, note: string | null): Observable<AgentSale> { return this.http.put<AgentSale>(`/api/agent/pickups/${id}/sale/status`, { status, note }); }
  agentSalePayment(id: number, b: PaymentInput): Observable<AgentSale> { return this.http.post<AgentSale>(`/api/agent/pickups/${id}/sale/payments`, b); }
  agentSaleReopen(id: number, reason: string): Observable<AgentSale> { return this.http.post<AgentSale>(`/api/agent/pickups/${id}/sale/reopen`, { reason }); }
  agentClosePickup(id: number, note: string | null): Observable<PickupInfo> { return this.http.post<PickupInfo>(`/api/agent/pickups/${id}/close`, { note }); }
  agentSaleBill(id: number, email: string | null): Observable<AgentSale> { return this.http.post<AgentSale>(`/api/agent/pickups/${id}/sale/bill`, { email }); }

  // ----- email check -----
  siteSettings(): Observable<SiteSettings> { return this.http.get<SiteSettings>(`${this.base}/site-settings`); }
  saveSiteSettings(s: SiteSettings): Observable<SiteSettings> { return this.http.put<SiteSettings>(`${this.base}/site-settings`, s); }
  setPicture(kind: 'brands' | 'devices', id: number, file: File): Observable<CatalogueImage> { return this.http.put<CatalogueImage>(`${this.base}/${kind}/${id}/image`, this.form(file)); }
  removePicture(kind: 'brands' | 'devices', id: number): Observable<CatalogueImage> { return this.http.delete<CatalogueImage>(`${this.base}/${kind}/${id}/image`); }
  sendTestEmail(to: string): Observable<EmailTestResult> { return this.http.post<EmailTestResult>(`${this.base}/email/test`, { to }); }

  // ----- bill -----
  invoice(requestId: number): Observable<InvoiceAdmin> { return this.http.get<InvoiceAdmin>(`${this.base}/buyback-requests/${requestId}/invoice`); }
  issueInvoice(requestId: number): Observable<InvoiceAdmin> { return this.http.post<InvoiceAdmin>(`${this.base}/buyback-requests/${requestId}/invoice/issue`, {}); }
  sendInvoice(requestId: number, email: string | null): Observable<InvoiceAdmin> { return this.http.post<InvoiceAdmin>(`${this.base}/buyback-requests/${requestId}/invoice/send`, { email }); }

  // ----- starter catalogue (one-time head start) and publishing by brand -----
  starterPreview(priceFactor: number): Observable<StarterPreview> { return this.http.post<StarterPreview>(`${this.base}/import/starter/preview`, { priceFactor }); }
  starterApply(priceFactor: number): Observable<ImportApply> { return this.http.post<ImportApply>(`${this.base}/import/starter/apply`, { priceFactor }); }
  apiCataloguePreview(body: ApiCatalogueRequest): Observable<ApiCataloguePreview> { return this.http.post<ApiCataloguePreview>(`${this.base}/import/api-catalogue/preview`, body); }
  apiCatalogueApply(body: ApiCatalogueRequest): Observable<ImportApply> { return this.http.post<ImportApply>(`${this.base}/import/api-catalogue/apply`, body); }
  visibility(): Observable<BrandVisibility[]> { return this.http.get<BrandVisibility[]>(`${this.base}/import/visibility`); }
  setVisibility(brandId: number, visible: boolean): Observable<BrandVisibility[]> { return this.http.put<BrandVisibility[]>(`${this.base}/import/visibility/${brandId}`, { visible }); }

  pickupSettings(): Observable<PickupSettings> { return this.http.get<PickupSettings>(`${this.base}/pickup-settings`); }
  savePickupSettings(b: SavePickupSettings): Observable<PickupSettings> { return this.http.put<PickupSettings>(`${this.base}/pickup-settings`, b); }

  // ----- Excel/CSV price import -----
  importTemplate(): Observable<Blob> { return this.http.get(`${this.base}/import/template`, { responseType: 'blob' }); }
  importExport(): Observable<Blob> { return this.http.get(`${this.base}/import/export`, { responseType: 'blob' }); }
  importPreview(file: File): Observable<ImportPreview> { return this.http.post<ImportPreview>(`${this.base}/import/preview`, this.form(file)); }
  importApply(file: File): Observable<ImportApply> { return this.http.post<ImportApply>(`${this.base}/import/apply`, this.form(file)); }
  private form(file: File): FormData { const f = new FormData(); f.append('file', file, file.name); return f; }
}
