using System.Reflection;
using System.Text.Json;
using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Dtos;
using MobileBuyback.Api.Valuation;

namespace MobileBuyback.Tests.Contracts;

/// <summary>
/// Describes the exact JSON shape (property names, kinds, nullability) of every API type the website uses.
/// The result is stored in contracts/api-shapes.json and compared with the TypeScript interfaces by
/// frontend/tools/check-contracts.mjs, so a backend/frontend mismatch fails a check instead of failing in production.
/// </summary>
public static class ContractShapes
{
    /// <summary>C# type -> name of the matching TypeScript interface.</summary>
    public static readonly Dictionary<Type, string> Map = new()
    {
        // public responses
        [typeof(BrandDto)] = "Brand", [typeof(DeviceDto)] = "Device", [typeof(VariantDto)] = "Variant", [typeof(OptionDto)] = "QuestionOption",
        [typeof(QuestionDto)] = "Question", [typeof(QuoteLineDto)] = "QuoteLine", [typeof(QuoteResponse)] = "Quote", [typeof(SubmissionResponse)] = "Submission",
        // admin responses
        [typeof(LoginResponse)] = "LoginResponse", [typeof(DashboardCounts)] = "DashboardCounts", [typeof(RequestListItemDto)] = "RequestListItem",
        [typeof(DashboardResponse)] = "DashboardResponse", [typeof(SnapshotAnswer)] = "SnapshotAnswer", [typeof(AppliedRuleLine)] = "AppliedRule",
        [typeof(SnapshotView)] = "SnapshotView", [typeof(PhotoDto)] = "PhotoInfo", [typeof(StatusHistoryDto)] = "HistoryEntry",
        [typeof(PaymentDto)] = "PaymentInfo", [typeof(RequestDetailDto)] = "RequestDetail",
        // management responses
        [typeof(BrandAdminDto)] = "BrandAdmin", [typeof(DeviceAdminDto)] = "DeviceAdmin", [typeof(VariantAdminDto)] = "VariantAdmin",
        [typeof(OptionAdminDto)] = "OptionAdmin", [typeof(QuestionAdminDto)] = "QuestionAdmin", [typeof(PricingRuleAdminDto)] = "PricingRuleAdmin",
        [typeof(PricingSettingsDto)] = "PricingSettings", [typeof(PricingAuditDto)] = "PricingAudit",
        // request bodies the website sends
        [typeof(SubmitRequestPayload)] = "SubmitPayload", [typeof(AddPaymentRequest)] = "PaymentInput",
        [typeof(SaveBrandRequest)] = "SaveBrand", [typeof(SaveDeviceRequest)] = "SaveDevice", [typeof(SaveVariantRequest)] = "SaveVariant",
        [typeof(SaveQuestionRequest)] = "SaveQuestion", [typeof(SaveOptionRequest)] = "SaveOption", [typeof(SavePricingRuleRequest)] = "SavePricingRule",
        [typeof(SavePricingSettingsRequest)] = "SavePricingSettings",
        [typeof(TrackingResponse)] = "Tracking", [typeof(MobileBuyback.Api.Requests.TrackingStep)] = "TrackingStep", [typeof(PickupTrackingDto)] = "PickupTracking",
        // pincodes, pickup, Excel import
        [typeof(PincodeCheckResponse)] = "PincodeCheck", [typeof(PickupSlotDto)] = "PickupSlot", [typeof(PickupDayDto)] = "PickupDay",
        [typeof(PickupOptionsResponse)] = "PickupOptions", [typeof(PickupRequestDto)] = "PickupRequest", [typeof(PickupSummaryDto)] = "PickupSummary",
        [typeof(PickupInfoDto)] = "PickupInfo", [typeof(PickupListItemDto)] = "PickupListItem", [typeof(UpdatePickupRequest)] = "UpdatePickup",
        [typeof(PickupSettingsDto)] = "PickupSettings", [typeof(SavePickupSettingsRequest)] = "SavePickupSettings",
        [typeof(PincodeAdminDto)] = "PincodeAdmin", [typeof(SavePincodeRequest)] = "SavePincode", [typeof(PincodeImportResult)] = "PincodeImportResult",
        [typeof(ImportRowDto)] = "ImportRow", [typeof(ImportPreviewResponse)] = "ImportPreview", [typeof(ImportApplyResponse)] = "ImportApply",
        [typeof(MobileBuyback.Api.Import.ImportSummary)] = "ImportSummary",
        // starter catalogue and publishing
        [typeof(StarterRequest)] = "StarterRequest", [typeof(StarterPreviewResponse)] = "StarterPreview",
        [typeof(BrandVisibilityDto)] = "BrandVisibility", [typeof(SetVisibilityRequest)] = "SetVisibility",
        // bill and forgotten reference number
        [typeof(InvoiceViewDto)] = "InvoiceView", [typeof(InvoiceLineDto)] = "InvoiceLine", [typeof(InvoicePaymentDto)] = "InvoicePayment",
        [typeof(InvoiceAdminDto)] = "InvoiceAdmin", [typeof(SendInvoiceRequest)] = "SendInvoice", [typeof(InvoiceLookupRequest)] = "InvoiceLookup",
        [typeof(RecoverStartRequest)] = "RecoverStart", [typeof(RecoverVerifyRequest)] = "RecoverVerify",
        [typeof(RecoverStartResponse)] = "RecoverStartResult", [typeof(RecoverVerifyResponse)] = "RecoverVerifyResult", [typeof(RecoveredRequestDto)] = "RecoveredRequest",
        // inspection
        [typeof(InspectionDto)] = "Inspection", [typeof(InspectionQuestionDto)] = "InspectionQuestion", [typeof(InspectionOptionDto)] = "InspectionOption",
        [typeof(InspectionPreviewDto)] = "InspectionPreview", [typeof(AnswerChangeDto)] = "AnswerChange",
        [typeof(AnswerInput)] = "AnswerInput", [typeof(SaveInspectionRequest)] = "SaveInspection",
        // pickup agents
        [typeof(StaffDto)] = "Staff", [typeof(CreateAgentRequest)] = "CreateAgent", [typeof(UpdateAgentRequest)] = "UpdateAgent",
        [typeof(ResetAgentPasswordRequest)] = "ResetAgentPassword", [typeof(AssignPickupRequest)] = "AssignPickup",
        [typeof(PickupAssignmentDto)] = "PickupAssignment", [typeof(AgentPickupDto)] = "AgentPickup", [typeof(AgentCompleteRequest)] = "AgentComplete",

        // inspection evidence
        [typeof(InspectionRequirementsDto)] = "InspectionRequirements", [typeof(EvidencePhotoDto)] = "EvidencePhoto", [typeof(InspectionEvidenceDto)] = "InspectionEvidence",
        [typeof(SaveIdentityRequest)] = "SaveIdentity", [typeof(SaveInspectionSettingsRequest)] = "SaveInspectionSettings",

        [typeof(AgentSaleDto)] = "AgentSale", [typeof(SendTestEmailRequest)] = "SendTestEmail", [typeof(EmailTestResultDto)] = "EmailTestResult",
        [typeof(ReopenRequest)] = "ReopenRequest",

        [typeof(MobileBuyback.Api.Controllers.ApiCatalogueRequest)] = "ApiCatalogueRequest", [typeof(MobileBuyback.Api.Controllers.ApiCataloguePreviewResponse)] = "ApiCataloguePreview",

        [typeof(StaffProfileDto)] = "StaffProfile", [typeof(SaveStaffProfileRequest)] = "SaveStaffProfile", [typeof(OtpSettingDto)] = "OtpSetting",
        [typeof(SaveOtpSettingRequest)] = "SaveOtpSetting", [typeof(OtpSentDto)] = "OtpSent", [typeof(VerifyOtpRequest)] = "VerifyOtp",
        [typeof(SaleChecksDto)] = "SaleChecks", [typeof(PayeeDto)] = "Payee", [typeof(SavePayeeRequest)] = "SavePayee",

        [typeof(ReportAnswerDto)] = "ReportAnswer", [typeof(CustomerReportDto)] = "CustomerReport", [typeof(ReportLookupRequest)] = "ReportLookup",
        [typeof(SaveImeiRequest)] = "SaveImei", [typeof(ImeiDto)] = "Imei", [typeof(CloseLeadRequest)] = "CloseLead",
        [typeof(EnquiryRequest)] = "EnquiryRequest", [typeof(EnquiryDto)] = "Enquiry",

        // pictures for brands and models
        [typeof(SiteConfigDto)] = "SiteConfig", [typeof(SiteSettingsDto)] = "SiteSettings", [typeof(CatalogueImageDto)] = "CatalogueImage",

    };

    public static SortedDictionary<string, SortedDictionary<string, string>> Build()
    {
        var result = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal);
        var nullability = new NullabilityInfoContext();
        foreach (var (type, tsName) in Map)
        {
            var props = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var nullable = Nullable.GetUnderlyingType(p.PropertyType) is not null
                               || (!p.PropertyType.IsValueType && nullability.Create(p).ReadState == NullabilityState.Nullable);
                var kind = Classify(Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType, type.Name, p.Name);
                props[JsonNamingPolicy.CamelCase.ConvertName(p.Name)] = kind + (nullable ? "?" : "");
            }
            result[tsName] = props;
        }
        // Generic page wrapper: PagedResult<T> (items are checked through the type they contain).
        result["Paged"] = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["items"] = "array:*", ["page"] = "number", ["pageSize"] = "number", ["totalCount"] = "number", ["totalPages"] = "number"
        };
        return result;
    }

    private static string Classify(Type t, string owner, string prop)
    {
        if (t == typeof(bool)) return "boolean";
        if (t == typeof(string) || t == typeof(DateTime) || t == typeof(DateTimeOffset)) return "string";
        if (t.IsEnum) return "enum";
        if (t.IsArray) return "array:" + Classify(t.GetElementType()!, owner, prop);
        if (t == typeof(int) || t == typeof(long) || t == typeof(decimal) || t == typeof(double) || t == typeof(short)) return "number";
        if (Map.TryGetValue(t, out var ts)) return "object:" + ts;
        if (t.IsGenericType && typeof(System.Collections.IEnumerable).IsAssignableFrom(t))
            return "array:" + Classify(Nullable.GetUnderlyingType(t.GetGenericArguments()[0]) ?? t.GetGenericArguments()[0], owner, prop);
        throw new InvalidOperationException($"{owner}.{prop}: type {t} is not described in the contract. Add it to ContractShapes.Map.");
    }

    public static string ToJson(SortedDictionary<string, SortedDictionary<string, string>> shapes) =>
        JsonSerializer.Serialize(shapes, new JsonSerializerOptions { WriteIndented = true }).Replace("\r\n", "\n") + "\n";
}
