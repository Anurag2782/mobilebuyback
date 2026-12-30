import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { OtpSent, OtpSetting, Payee, SaleChecks, SavePayee, StaffProfile } from '../core/api.models';

/** `base` is the owner's request ("/api/admin/buyback-requests/5") or the agent's own pickup ("/api/agent/pickups/7"). */
@Injectable({ providedIn: 'root' })
export class OpsApi {
  private readonly http = inject(HttpClient);
  static requestBase(id: number): string { return `/api/admin/buyback-requests/${id}`; }
  static pickupBase(id: number): string { return `/api/agent/pickups/${id}`; }

  checks(base: string): Observable<SaleChecks> { return this.http.get<SaleChecks>(`${base}/checks`); }
  sendCode(base: string, purpose: 'Arrival' | 'Payment'): Observable<OtpSent> { return this.http.post<OtpSent>(`${base}/otp/${purpose}`, {}); }
  verifyCode(base: string, purpose: 'Arrival' | 'Payment', code: string): Observable<void> { return this.http.post<void>(`${base}/otp/${purpose}/verify`, { code }); }
  payee(base: string): Observable<Payee> { return this.http.get<Payee>(`${base}/payee`); }
  savePayee(base: string, body: SavePayee): Observable<Payee> { return this.http.put<Payee>(`${base}/payee`, body); }
  people(requestId: number): Observable<StaffProfile[]> { return this.http.get<StaffProfile[]>(`${OpsApi.requestBase(requestId)}/people`); }
  staff(): Observable<StaffProfile[]> { return this.http.get<StaffProfile[]>('/api/admin/staff-profiles'); }
  saveStaff(id: number, name: string, staffCode: string): Observable<StaffProfile> { return this.http.put<StaffProfile>(`/api/admin/staff-profiles/${id}`, { name, staffCode }); }
  staffPhoto(id: number, file: File | null): Observable<StaffProfile> {
    const url = `/api/admin/staff-profiles/${id}/photo`;
    if (!file) return this.http.delete<StaffProfile>(url);
    const body = new FormData(); body.append('file', file);
    return this.http.put<StaffProfile>(url, body);
  }
  otpSetting(): Observable<OtpSetting> { return this.http.get<OtpSetting>('/api/admin/otp-setting'); }
  saveOtpSetting(required: boolean): Observable<OtpSetting> { return this.http.put<OtpSetting>('/api/admin/otp-setting', { required }); }
}
