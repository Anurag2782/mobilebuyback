// Mirrors backend/src/MobileBuyback.Api/Dtos/ManagementDtos.cs
import { RuleKind } from './admin.models';
import { QuestionCategory, SelectionType } from '../core/api.models';
export type { QuestionCategory };

export type ValueKind = 'Fixed' | 'Percentage';

export interface BrandAdmin { id: number; name: string; slug: string; isActive: boolean; sortOrder: number; modelCount: number; imageUrl: string | null; }
export interface SaveBrand { name: string; isActive: boolean; sortOrder: number; }

export interface DeviceAdmin { id: number; brandId: number; brandName: string; name: string; slug: string; releaseYear: number | null; description: string | null; isActive: boolean; variantCount: number; imageUrl: string | null; }
export interface SaveDevice { brandId: number; name: string; releaseYear: number | null; description: string | null; isActive: boolean; }

export interface VariantAdmin { id: number; deviceModelId: number; modelName: string; brandName: string; ramGb: number; storageGb: number; baseBuybackValue: number; baseValueUpdatedAt: string; isActive: boolean; }
export interface SaveVariant { deviceModelId: number; ramGb: number; storageGb: number; baseBuybackValue: number; isActive: boolean; }

export interface OptionAdmin { id: number; questionId: number; code: string; label: string; description: string | null; isActive: boolean; sortOrder: number; ruleCount: number; }
export interface QuestionAdmin { id: number; code: string; text: string; helpText: string | null; category: QuestionCategory; selectionType: SelectionType; isRequired: boolean; isActive: boolean; sortOrder: number; options: OptionAdmin[]; showWhenOptionId: number | null; modelKeywords: string | null; }
export interface SaveQuestion { text: string; helpText: string | null; category: QuestionCategory; selectionType: SelectionType; isRequired: boolean; showWhenOptionId: number | null; modelKeywords: string | null; isActive: boolean; sortOrder: number; }
export interface SaveOption { label: string; description: string | null; isActive: boolean; sortOrder: number; }

export interface PricingRuleAdmin {
  id: number; conditionOptionId: number; optionLabel: string; questionText: string; deviceModelId: number | null; deviceModelName: string | null;
  name: string; kind: RuleKind; valueKind: ValueKind; value: number; overlapGroup: string | null; requiresConditionOptionId: number | null; requiresLabel: string | null;
  customerMessage: string | null; isActive: boolean; effectiveFrom: string; effectiveTo: string | null; updatedAt: string;
}
export interface SavePricingRule {
  conditionOptionId: number; deviceModelId: number | null; name: string; kind: RuleKind; valueKind: ValueKind; value: number; overlapGroup: string | null;
  requiresConditionOptionId: number | null; customerMessage: string | null; isActive: boolean; effectiveFrom: string | null; effectiveTo: string | null;
}

export interface PricingSettings {
  maxDeductionPercent: number; maxDeductionAmount: number | null; maxBonusPercent: number; maxBonusAmount: number | null;
  minimumEstimateAmount: number; percentageBonusesEnabled: boolean; pricingVersion: number; disclaimer: string;
}
export type SavePricingSettings = Omit<PricingSettings, 'pricingVersion'>;

export interface PricingAudit { id: number; pricingRuleId: number | null; action: string; changedByAdminId: number | null; at: string; beforeJson: string | null; afterJson: string | null; pricingVersionAfter: number; }

// ----- pincodes, pickups, Excel import (mirrors LogisticsDtos.cs) -----
import { PickupStatus } from '../core/api.models';
import { PaymentInfo, PickupInfo, RequestStatus } from './admin.models';
export interface PincodeAdmin { id: number; pincode: string; area: string | null; isActive: boolean; }
export interface SavePincode { pincode: string; area: string | null; isActive: boolean; }
export interface PincodeImportResult { added: number; reactivated: number; alreadyPresent: number; invalid: string[]; }
export interface PickupListItem { pickup: PickupInfo; requestId: number; reference: string; customerName: string; customerMobile: string; city: string; device: string; requestStatus: RequestStatus; createdAt: string; }
export interface UpdatePickup { status: PickupStatus; confirmedDate: string | null; confirmedSlot: string | null; note: string | null; }
export interface PickupSettings { pickupEnabled: boolean; sameDayEnabled: boolean; sameDayCutoffHour: number; nextDayEnabled: boolean; slots: string[]; minHoursBeforeSlot: number; }
export type SavePickupSettings = PickupSettings;
export type ImportAction = 'Create' | 'UpdatePrice' | 'UpdateOther' | 'Unchanged' | 'Error';
export interface ImportSummary { total: number; created: number; updated: number; unchanged: number; errors: number; newBrands: number; newModels: number; }
export interface ImportRow { rowNumber: number; brand: string; model: string; ramGb: number | null; storageGb: number | null; newValue: number | null; oldValue: number | null; action: ImportAction; messages: string[]; }
export interface ImportPreview { fileErrors: string[]; rows: ImportRow[]; summary: ImportSummary; }
export interface ImportApply { created: number; updated: number; unchanged: number; newBrands: number; newModels: number; }

// ----- pickup agents -----
import { StaffRole } from './admin.models';
export interface Staff { id: number; email: string; displayName: string; phone: string | null; role: StaffRole; isActive: boolean; lastLoginAt: string | null; openPickups: number; }
export interface CreateAgent { displayName: string; email: string; phone: string | null; password: string; }
export interface UpdateAgent { displayName: string; phone: string | null; isActive: boolean; }
export interface ResetAgentPassword { password: string; }
export interface AssignPickup { agentId: number; note: string | null; }
export type AssignmentStatus = 'Active' | 'Reassigned' | 'Completed' | 'Cancelled';
export interface PickupAssignment { id: number; agentId: number; agentName: string; assignedByName: string; status: AssignmentStatus; assignedAt: string; endedAt: string | null; note: string | null; }
export interface AgentPickup {
  pickup: PickupInfo; requestId: number; reference: string; customerName: string; customerMobile: string; device: string;
  requestStatus: RequestStatus; inspectionDone: boolean; collectBlockedReason: string | null; arrived: boolean;
}
export interface AgentComplete { note: string | null; }

// ----- inspection (answers corrected on the spot, every change logged) -----
import { QuoteOutcome } from '../core/api.models';
export type ChangeSource = 'Customer' | 'PickupAgent' | 'Admin';
export interface InspectionOption { id: number; label: string; }
export interface InspectionQuestion {
  id: number; text: string; helpText: string | null; selectionType: SelectionType; isRequired: boolean; options: InspectionOption[];
  selectedOptionIds: number[]; setBy: ChangeSource | null; setByName: string | null; customerOptionIds: number[]; showWhenOptionId: number | null;
}
export interface AnswerChange {
  id: number; question: string; previousAnswer: string; previousSetBy: ChangeSource | null; previousSetByName: string | null;
  newAnswer: string; changedBy: ChangeSource; changedByName: string; reason: string | null; at: string;
}
export interface InspectionPreview { estimate: number | null; outcome: QuoteOutcome; baseValue: number; totalDeductions: number; totalBonuses: number; originalEstimate: number; warnings: string[]; }
export interface Inspection {
  requestId: number; reference: string; requestStatus: RequestStatus; canEdit: boolean; questions: InspectionQuestion[]; missingRequired: string[];
  completedAt: string | null; completedByName: string | null; changes: AnswerChange[]; preview: InspectionPreview | null;
  evidence: InspectionEvidence; canEditId: boolean;
}
export interface AnswerInput { questionId: number; optionIds: number[]; }
export interface SaveInspection { answers: AnswerInput[]; reason: string | null; }

// ----- bill (invoice) -----
import { InvoiceView } from '../core/api.models';
export interface InvoiceAdmin {
  issued: boolean; number: string | null; issuedAt: string | null; amount: number | null; customerEmail: string | null;
  emailedAt: string | null; emailedTo: string | null; emailError: string | null; invoice: InvoiceView | null;
}
export interface SendInvoice { email: string | null; }

// ----- starter catalogue and publishing -----
export interface StarterRequest { priceFactor: number; }
export interface StarterPreview { fileErrors: string[]; rows: ImportRow[]; summary: ImportSummary; alreadyInCatalogue: number; totalInStarterList: number; }
export interface BrandVisibility { brandId: number; brand: string; models: number; variants: number; visible: number; hidden: number; hiddenWithoutPrice: number; }
export interface ApiCatalogueRequest { brands: string[]; priceFactor: number; }
export interface ApiCataloguePreview { preview: StarterPreview; notImported: string[]; }
export interface SetVisibility { visible: boolean; }

// ----- inspection evidence: photos of the phone, the seller's ID photo, ID type and number -----
export type EvidenceKind = 'PhonePhoto' | 'IdProof';
export interface InspectionRequirements {
  phonePhotosRequired: boolean; minPhonePhotos: number; maxPhonePhotos: number;
  idTypeRequired: boolean; idNumberRequired: boolean; idPhotoRequired: boolean; maxIdPhotos: number; idTypes: string[];
  agentCanBuy: boolean; agentMaxOffer: number | null; agentReopenHours: number;
}
export interface EvidencePhoto { id: number; kind: EvidenceKind; fileName: string; sizeBytes: number; uploadedBy: ChangeSource; uploadedByName: string; at: string; }
export interface InspectionEvidence {
  requirements: InspectionRequirements; phonePhotos: EvidencePhoto[]; idPhotos: EvidencePhoto[];
  idType: string | null; idNumber: string | null; idRecordedByName: string | null; idRecordedAt: string | null;
}
export interface SaveIdentity { idType: string | null; idNumber: string | null; }
export interface SaveInspectionSettings {
  phonePhotosRequired: boolean; minPhonePhotos: number; maxPhonePhotos: number;
  idTypeRequired: boolean; idNumberRequired: boolean; idPhotoRequired: boolean; maxIdPhotos: number; idTypes: string[];
  agentCanBuy: boolean; agentMaxOffer: number | null; agentReopenHours: number;
}

// ----- the agent buys the phone at the door -----
export interface AgentSale {
  requestId: number; reference: string; status: RequestStatus; canBuy: boolean;
  estimatedAmount: number; inspectedAmount: number | null; inspectionCompleted: boolean;
  finalOfferAmount: number | null; finalOfferReason: string | null; maxOffer: number | null;
  totalPaid: number; payments: PaymentInfo[]; allowedStatuses: RequestStatus[];
  billNumber: string | null; billEmailed: boolean; billEmailError: string | null; customerEmail: string | null;
  canReopen: boolean; reopenUntil: string | null;
}

// ----- email check -----
export interface SendTestEmail { to: string; }
export interface EmailTestResult { configured: boolean; sent: boolean; error: string | null; host: string; port: number; useSsl: boolean; publicBaseUrl: string | null; }

// ----- reopening a rejected offer -----
export interface ReopenRequest { reason: string; }
