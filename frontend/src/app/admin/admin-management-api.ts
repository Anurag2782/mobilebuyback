import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PickupInfo, Paged } from './admin.models';
import { PickupStatus } from '../core/api.models';
import {
  BrandAdmin, DeviceAdmin, OptionAdmin, PricingAudit, PricingRuleAdmin, PricingSettings, QuestionAdmin, SaveBrand, SaveDevice,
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
  pickupSettings(): Observable<PickupSettings> { return this.http.get<PickupSettings>(`${this.base}/pickup-settings`); }
  savePickupSettings(b: SavePickupSettings): Observable<PickupSettings> { return this.http.put<PickupSettings>(`${this.base}/pickup-settings`, b); }

  // ----- Excel/CSV price import -----
  importTemplate(): Observable<Blob> { return this.http.get(`${this.base}/import/template`, { responseType: 'blob' }); }
  importExport(): Observable<Blob> { return this.http.get(`${this.base}/import/export`, { responseType: 'blob' }); }
  importPreview(file: File): Observable<ImportPreview> { return this.http.post<ImportPreview>(`${this.base}/import/preview`, this.form(file)); }
  importApply(file: File): Observable<ImportApply> { return this.http.post<ImportApply>(`${this.base}/import/apply`, this.form(file)); }
  private form(file: File): FormData { const f = new FormData(); f.append('file', file, file.name); return f; }
}
