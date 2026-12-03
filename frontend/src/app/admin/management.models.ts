// Mirrors backend/src/MobileBuyback.Api/Dtos/ManagementDtos.cs
import { RuleKind } from './admin.models';
import { QuestionCategory, SelectionType } from '../core/api.models';
export type { QuestionCategory };

export type ValueKind = 'Fixed' | 'Percentage';

export interface BrandAdmin { id: number; name: string; slug: string; isActive: boolean; sortOrder: number; modelCount: number; }
export interface SaveBrand { name: string; isActive: boolean; sortOrder: number; }

export interface DeviceAdmin { id: number; brandId: number; brandName: string; name: string; slug: string; releaseYear: number | null; description: string | null; isActive: boolean; variantCount: number; }
export interface SaveDevice { brandId: number; name: string; releaseYear: number | null; description: string | null; isActive: boolean; }

export interface VariantAdmin { id: number; deviceModelId: number; modelName: string; brandName: string; ramGb: number; storageGb: number; baseBuybackValue: number; baseValueUpdatedAt: string; isActive: boolean; }
export interface SaveVariant { deviceModelId: number; ramGb: number; storageGb: number; baseBuybackValue: number; isActive: boolean; }

export interface OptionAdmin { id: number; questionId: number; code: string; label: string; description: string | null; isActive: boolean; sortOrder: number; ruleCount: number; }
export interface QuestionAdmin { id: number; code: string; text: string; helpText: string | null; category: QuestionCategory; selectionType: SelectionType; isRequired: boolean; isActive: boolean; sortOrder: number; options: OptionAdmin[]; }
export interface SaveQuestion { text: string; helpText: string | null; category: QuestionCategory; selectionType: SelectionType; isRequired: boolean; isActive: boolean; sortOrder: number; }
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
import { PickupInfo, RequestStatus } from './admin.models';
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
