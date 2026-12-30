// Mirrors backend/src/MobileBuyback.Api/Dtos/AdminDtos.cs
import { PickupStatus, QuoteOutcome } from '../core/api.models';

export type RequestStatus = 'New' | 'UnderReview' | 'OfferMade' | 'Accepted' | 'Rejected' | 'Completed' | 'Cancelled';
export type RuleKind = 'Deduction' | 'Bonus' | 'ManualReview' | 'Ineligible';

export type StaffRole = 'Admin' | 'PickupAgent';
export interface LoginResponse { token: string; expiresAtUtc: string; email: string; displayName: string; role: StaffRole; }

export interface DashboardCounts {
  total: number; new: number; underReview: number; offerMade: number; accepted: number; completed: number; rejected: number; cancelled: number; pendingPickups: number;
}

export interface RequestListItem {
  id: number; reference: string; customerName: string; customerMobile: string; city: string; device: string;
  estimatedAmount: number; finalOfferAmount: number | null; status: RequestStatus; outcome: QuoteOutcome;
  photoCount: number; createdAt: string; hasPickup: boolean;
}

export interface DashboardResponse { counts: DashboardCounts; recent: RequestListItem[]; }

export interface Paged<T> { items: T[]; page: number; pageSize: number; totalCount: number; totalPages: number; }

export interface SnapshotAnswer { questionCode: string; questionText: string; optionCode: string; optionLabel: string; }
export interface AppliedRule {
  ruleId: number; ruleName: string; kind: RuleKind; valueKind: 'Fixed' | 'Percentage'; ruleValue: number;
  amount: number; applied: boolean; note: string | null;
}
export interface SnapshotView {
  brandName: string; modelName: string; ramGb: number; storageGb: number;
  baseValue: number; totalDeductions: number; totalBonuses: number; finalEstimate: number;
  outcome: QuoteOutcome; pricingVersion: number; calculatedAt: string;
  answers: SnapshotAnswer[]; rules: AppliedRule[]; warnings: string[];
}

export interface PhotoInfo { id: number; originalFileName: string; contentType: string; sizeBytes: number; }
export interface HistoryEntry { fromStatus: RequestStatus | null; toStatus: RequestStatus; note: string | null; changedByAdminId: number | null; at: string; }
export interface PaymentInfo { id: number; amount: number; method: PaymentMethod; paymentReference: string | null; paidAt: string; notes: string | null; }

export interface RequestDetail {
  id: number; reference: string; status: RequestStatus; customerName: string; customerMobile: string; customerEmail: string | null; inspectedAmount: number | null; canReopen: boolean; city: string;
  createdAt: string; consentAcceptedAt: string; consentVersion: string;
  estimatedAmount: number; finalOfferAmount: number | null; finalOfferReason: string | null; finalOfferAt: string | null;
  internalNotes: string | null; quote: SnapshotView;
  photos: PhotoInfo[]; history: HistoryEntry[]; payments: PaymentInfo[];
  totalPaid: number; allowedStatuses: RequestStatus[]; pickup: PickupInfo | null;
}

export interface PickupInfo {
  id: number; addressLine: string; landmark: string | null; pincode: string; preferredDate: string; preferredSlotId: string; preferredSlotLabel: string;
  status: PickupStatus; confirmedDate: string | null; confirmedSlotId: string | null; confirmedSlotLabel: string | null; adminNote: string | null; confirmedAt: string | null;
  assignedAgentId: number | null; assignedAgentName: string | null; collectedByName: string | null; collectedAt: string | null;
}

export type PaymentMethod = 'Cash' | 'Upi' | 'BankTransfer' | 'Other';
export interface PaymentInput { amount: number; method: PaymentMethod; paymentReference: string | null; paidAt: string | null; notes: string | null; }

export interface RequestFilters { search?: string; status?: RequestStatus | ''; from?: string; to?: string; page?: number; pageSize?: number; }
