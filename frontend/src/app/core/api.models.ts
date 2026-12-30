// These types mirror the backend DTOs (backend/src/MobileBuyback.Api/Dtos/PublicDtos.cs).
export interface Brand { id: number; name: string; slug: string; imageUrl: string | null; }

/** Pictures next to brands and models: none, built-in artwork, or the owner's uploads. */
export type CatalogueImageMode = 'None' | 'Static' | 'Uploaded';
export interface SiteConfig { imageMode: CatalogueImageMode; }
export interface SiteSettings { imageMode: CatalogueImageMode; }
export interface CatalogueImage { imageUrl: string | null; }

export interface Device {
  id: number; brandId: number; brandName: string; name: string; slug: string;
  releaseYear: number | null; description: string | null; imageUrl: string | null;
}

export interface Variant { id: number; ramGb: number; storageGb: number; label: string; }

export interface QuestionOption { id: number; code: string; label: string; description: string | null; }

export type SelectionType = 'Single' | 'Multiple';
export type QuestionCategory = 'Screen' | 'Body' | 'Battery' | 'Functionality' | 'Repair' | 'WaterDamage' | 'Warranty' | 'Accessories' | 'Eligibility' | 'Other';

export interface Question {
  id: number; code: string; text: string; helpText: string | null; category: QuestionCategory;
  selectionType: SelectionType; isRequired: boolean; options: QuestionOption[]; showWhenOptionId: number | null; modelKeywords: string | null;
}

export type QuoteOutcome = 'Estimated' | 'ManualReviewRequired' | 'Ineligible';

export interface QuoteLine { question: string; label: string; amount: number; }

export interface Quote {
  variantId: number; brand: string; model: string; ramGb: number; storageGb: number;
  outcome: QuoteOutcome; baseValue: number;
  deductions: QuoteLine[]; bonuses: QuoteLine[];
  totalDeductions: number; totalBonuses: number; estimatedValue: number | null;
  warnings: string[]; ineligibleReasons: string[];
  deductionCapApplied: boolean; bonusCapApplied: boolean; disclaimer: string;
}

export type RequestStatus = 'New' | 'UnderReview' | 'OfferMade' | 'Accepted' | 'Rejected' | 'Completed' | 'Cancelled';
export interface TrackingStep { key: string; title: string; description: string; state: string; }
export interface PickupTracking { status: PickupStatus; when: string; addressLine: string; pincode: string; }
export interface Tracking {
  reference: string; device: string; status: RequestStatus; statusTitle: string; statusMessage: string; estimatedAmount: number;
  finalOfferAmount: number | null; finalOfferReason: string | null; totalPaid: number; createdAt: string; steps: TrackingStep[];
  pickup: PickupTracking | null; shopName: string; shopPhone: string; shopAddress: string; people: StaffProfile[];
}
export type PickupStatus = 'Requested' | 'Confirmed' | 'Completed' | 'Cancelled';
export interface PincodeCheck { pincode: string; serviceable: boolean; area: string | null; message: string; }
export interface PickupSlot { id: string; label: string; }
export interface PickupDay { date: string; label: string; slots: PickupSlot[]; }
export interface PickupOptions { enabled: boolean; days: PickupDay[]; }
export interface PickupRequest { addressLine: string; landmark: string | null; pincode: string; date: string; slot: string; }
export interface PickupSummary { date: string; slotLabel: string; addressLine: string; pincode: string; status: PickupStatus; }

export interface SubmitPayload {
  payee?: SavePayee | null;
  customerName: string; mobile: string; email: string | null; city: string; variantId: number;
  optionIds: number[]; expectedEstimate: number | null; consentAccepted: boolean; pickup: PickupRequest | null;
}

export interface Submission {
  reference: string; statusToken: string; device: string; estimatedValue: number; outcome: QuoteOutcome;
  warnings: string[]; disclaimer: string; nextSteps: string; shopName: string; shopPhone: string; shopAddress: string;
  pickup: PickupSummary | null;
}

/** RFC 7807 problem details as returned by the API (plus our extra fields). */
export interface ProblemDetails {
  title?: string; detail?: string; status?: number;
  errors?: Record<string, string[]>; currentEstimate?: number; reasons?: string[];
}

// ----- bill and forgotten reference number -----
export interface InvoiceLine { label: string; value: string; }
export interface InvoicePayment { paidAt: string; method: string; reference: string | null; amount: number; }
export interface InvoiceView {
  documentTitle: string; shopName: string; shopAddress: string; shopPhone: string; shopGstin: string | null;
  number: string; issuedAt: string; reference: string; customerName: string; customerMobile: string; customerEmail: string | null; city: string;
  device: string; condition: InvoiceLine[]; amount: number; payments: InvoicePayment[]; collectedBy: string | null; collectedAt: string | null; declaration: string;idProof: string | null;
}
export interface InvoiceLookup { reference: string; mobile: string; }
export interface RecoverStart { mobile: string; }
export interface RecoverVerify { mobile: string; code: string; }
export interface RecoverStartResult { message: string; }
export interface RecoveredRequest { reference: string; device: string; status: RequestStatus; createdAt: string; hasBill: boolean; }
export interface RecoverVerifyResult { mobile: string; requests: RecoveredRequest[]; }


export interface StaffProfile { id: number; name: string; role: string; staffCode: string | null; photo: string | null; }
export interface SaveStaffProfile { name: string | null; staffCode: string | null; }
export interface OtpSetting { required: boolean; channel: string; }
export interface SaveOtpSetting { required: boolean; }
export interface OtpSent { channel: string; sentTo: string; }
export interface VerifyOtp { code: string | null; }
export interface SaleChecks { otpRequired: boolean; arrivalVerified: boolean; paymentVerified: boolean; idComplete: boolean; missingId: string[]; }
export interface Payee { method: 'Cash' | 'Upi' | 'BankTransfer' | 'Other' | null; name: string | null; upiId: string | null; accountNumber: string | null; ifsc: string | null; remaining: number; upiLink: string | null; }
export interface SavePayee { method: 'Cash' | 'Upi' | 'BankTransfer' | 'Other'; name: string | null; upiId: string | null; accountNumber: string | null; ifsc: string | null; }

export interface ReportAnswer { question: string; answer: string; }
export interface CustomerReport {
  reference: string; createdAt: string; device: string; customerName: string; mobile: string | null; email: string | null; city: string; imei: string | null;
  answers: ReportAnswer[]; estimate: number; photoCount: number; pickupAddress: string | null; payment: string | null;
}
export interface ReportLookup { reference: string | null; mobile: string | null; }
export interface SaveImei { imei: string | null; }
export interface Imei { imei: string | null; }
export interface CloseLead { status: 'Completed' | 'Cancelled'; reason: string | null; }
export interface EnquiryRequest { type: string | null; name: string | null; mobile: string | null; email: string | null; city: string | null; message: string | null; }
export interface Enquiry { id: number; type: string; name: string; mobile: string; email: string | null; city: string; message: string; createdAt: string; handled: boolean; }
