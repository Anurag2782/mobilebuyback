import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Brand, Device, InvoiceView, PickupOptions, PincodeCheck, ProblemDetails, Question, Quote, RecoverStartResult, RecoverVerifyResult, SubmitPayload, Submission, Tracking, Variant } from './api.models';

/** Turn any HTTP failure into a safe, human-readable message. */
export function friendlyError(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    if (err.status === 0) return 'Cannot reach the server. Please check your internet connection and try again.';
    if (err.status === 429) return 'Too many attempts. Please wait a few minutes and try again.';
    // Never show server-supplied text for server faults (5xx): it could contain technical details.
    if (err.status >= 500) return 'Something went wrong on our side. Please try again shortly.';
    const p = problemOf(err);
    if (p?.errors) {
      const all = Object.values(p.errors).flat();
      if (all.length) return all.join(' ');
    }
    if (p?.detail) return p.detail;
  }
  return 'Something went wrong. Please try again.';
}

export function problemOf(err: unknown): ProblemDetails | null {
  return err instanceof HttpErrorResponse && err.error && typeof err.error === 'object'
    ? (err.error as ProblemDetails) : null;
}

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly base = '/api';

  brands(): Observable<Brand[]> { return this.http.get<Brand[]>(`${this.base}/brands`); }

  devices(brandId?: number): Observable<Device[]> {
    const q = brandId ? `?brandId=${brandId}` : '';
    return this.http.get<Device[]>(`${this.base}/devices${q}`);
  }

  variants(deviceId: number): Observable<Variant[]> {
    return this.http.get<Variant[]>(`${this.base}/devices/${deviceId}/variants`);
  }

  questions(): Observable<Question[]> { return this.http.get<Question[]>(`${this.base}/condition-questions`); }

  calculate(variantId: number, optionIds: number[]): Observable<Quote> {
    return this.http.post<Quote>(`${this.base}/quotes/calculate`, { variantId, optionIds });
  }

  checkPincode(pincode: string): Observable<PincodeCheck> {
    return this.http.get<PincodeCheck>(`${this.base}/pincodes/${encodeURIComponent(pincode)}/check`);
  }

  pickupOptions(): Observable<PickupOptions> { return this.http.get<PickupOptions>(`${this.base}/pickup/options`); }

  /** "Where is my request?": the customer proves it is theirs with the reference AND their mobile number. */
  track(reference: string, mobile: string): Observable<Tracking> {
    return this.http.post<Tracking>(`${this.base}/buyback-requests/track`, { reference, mobile });
  }

  /** Multipart upload: JSON in "payload" + files in "photos". */
  submit(payload: SubmitPayload, photos: File[]): Observable<Submission> {
    const form = new FormData();
    form.append('payload', JSON.stringify(payload));
    for (const f of photos) form.append('photos', f, f.name);
    return this.http.post<Submission>(`${this.base}/buyback-requests`, form);
  }

  // ----- forgotten reference number (mobile number + a code emailed to the address given with the request) -----
  recoverStart(mobile: string): Observable<RecoverStartResult> { return this.http.post<RecoverStartResult>(`${this.base}/buyback-requests/recover/start`, { mobile }); }
  recoverVerify(mobile: string, code: string): Observable<RecoverVerifyResult> { return this.http.post<RecoverVerifyResult>(`${this.base}/buyback-requests/recover/verify`, { mobile, code }); }

  // ----- the customer's bill: private link from the email, or reference + mobile -----
  invoiceByToken(token: string): Observable<InvoiceView> { return this.http.get<InvoiceView>(`${this.base}/invoices/${encodeURIComponent(token)}`); }
  invoiceByReference(reference: string, mobile: string): Observable<InvoiceView> { return this.http.post<InvoiceView>(`${this.base}/buyback-requests/invoice`, { reference, mobile }); }
}
