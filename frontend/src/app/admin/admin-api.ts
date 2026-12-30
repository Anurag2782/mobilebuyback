import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DashboardResponse, LoginResponse, Paged, PaymentInput, RequestDetail, RequestFilters, RequestListItem, RequestStatus } from './admin.models';

@Injectable({ providedIn: 'root' })
export class AdminApi {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/admin';

  dashboard(): Observable<DashboardResponse> { return this.http.get<DashboardResponse>(`${this.base}/dashboard`); }

  requests(f: RequestFilters): Observable<Paged<RequestListItem>> {
    let params = new HttpParams();
    if (f.search?.trim()) params = params.set('search', f.search.trim());
    if (f.status) params = params.set('status', f.status);
    if (f.from) params = params.set('from', f.from);
    if (f.to) params = params.set('to', f.to);
    params = params.set('page', f.page ?? 1).set('pageSize', f.pageSize ?? 20);
    return this.http.get<Paged<RequestListItem>>(`${this.base}/buyback-requests`, { params });
  }

  request(id: number): Observable<RequestDetail> { return this.http.get<RequestDetail>(`${this.base}/buyback-requests/${id}`); }

  saveNotes(id: number, notes: string): Observable<void> {
    return this.http.put<void>(`${this.base}/buyback-requests/${id}/notes`, { notes });
  }

  /** Saves the store's final offer (moves the request to "Offer made"). */
  setOffer(id: number, amount: number, reason: string | null): Observable<RequestDetail> {
    return this.http.put<RequestDetail>(`${this.base}/buyback-requests/${id}/offer`, { amount, reason });
  }

  changeStatus(id: number, status: RequestStatus, note: string | null): Observable<RequestDetail> {
    return this.http.put<RequestDetail>(`${this.base}/buyback-requests/${id}/status`, { status, note });
  }

  /** The owner may reopen a rejected request at any time (it goes back to Under review). */
  reopen(id: number, reason: string): Observable<RequestDetail> { return this.http.post<RequestDetail>(`${this.base}/buyback-requests/${id}/reopen`, { reason }); }

  addPayment(id: number, payment: PaymentInput): Observable<RequestDetail> {
    return this.http.post<RequestDetail>(`${this.base}/buyback-requests/${id}/payments`, payment);
  }

  /** Photos need the login token, so they are downloaded as blobs and shown through temporary object URLs. */
  photo(requestId: number, photoId: number): Observable<Blob> {
    return this.http.get(`${this.base}/buyback-requests/${requestId}/photos/${photoId}`, { responseType: 'blob' });
  }

  /** Returns a fresh login: changing the password signs out every other session. */
  changePassword(currentPassword: string, newPassword: string): Observable<LoginResponse> {
    return this.http.post<LoginResponse>(`${this.base}/auth/change-password`, { currentPassword, newPassword });
  }
}
