// These types mirror the backend DTOs (backend/src/MobileBuyback.Api/Dtos/PublicDtos.cs).
export interface Brand { id: number; name: string; slug: string; }

export interface Device {
  id: number; brandId: number; brandName: string; name: string; slug: string;
  releaseYear: number | null; description: string | null;
}

export interface Variant { id: number; ramGb: number; storageGb: number; label: string; }

export interface QuestionOption { id: number; code: string; label: string; description: string | null; }

export type SelectionType = 'Single' | 'Multiple';
export type QuestionCategory = 'Screen' | 'Body' | 'Battery' | 'Functionality' | 'Repair' | 'WaterDamage' | 'Warranty' | 'Accessories' | 'Eligibility' | 'Other';

export interface Question {
  id: number; code: string; text: string; helpText: string | null; category: QuestionCategory;
  selectionType: SelectionType; isRequired: boolean; options: QuestionOption[];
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
  pickup: PickupTracking | null; shopName: string; shopPhone: string; shopAddress: string;
}
export type PickupStatus = 'Requested' | 'Confirmed' | 'Completed' | 'Cancelled';
export interface PincodeCheck { pincode: string; serviceable: boolean; area: string | null; message: string; }
export interface PickupSlot { id: string; label: string; }
export interface PickupDay { date: string; label: string; slots: PickupSlot[]; }
export interface PickupOptions { enabled: boolean; days: PickupDay[]; }
export interface PickupRequest { addressLine: string; landmark: string | null; pincode: string; date: string; slot: string; }
export interface PickupSummary { date: string; slotLabel: string; addressLine: string; pincode: string; status: PickupStatus; }

export interface SubmitPayload {
  customerName: string; mobile: string; email: string; city: string; variantId: number;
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

