using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MobileBuyback.Api.Admin;
using MobileBuyback.Api.Dtos;

namespace MobileBuyback.Api.Controllers;

/// <summary>Brands, models and versions (RAM/storage) with their base buyback values.</summary>
[ApiController]
[Authorize(Policy = "AdminOnly")]
public class AdminCatalogueController(AdminCatalogueService catalogue) : ControllerBase
{
    [HttpGet("api/admin/brands")] public async Task<ActionResult<List<BrandAdminDto>>> Brands(CancellationToken ct) => Ok(await catalogue.ListBrandsAsync(ct));
    [HttpPost("api/admin/brands")] public async Task<ActionResult<BrandAdminDto>> CreateBrand([FromBody] SaveBrandRequest b, CancellationToken ct) => StatusCode(201, await catalogue.SaveBrandAsync(null, b, ct));
    [HttpPut("api/admin/brands/{id:int}")] public async Task<ActionResult<BrandAdminDto>> UpdateBrand(int id, [FromBody] SaveBrandRequest b, CancellationToken ct) => Ok(await catalogue.SaveBrandAsync(id, b, ct));
    [HttpDelete("api/admin/brands/{id:int}")] public async Task<IActionResult> DeleteBrand(int id, CancellationToken ct) { await catalogue.DeleteBrandAsync(id, ct); return NoContent(); }

    [HttpGet("api/admin/devices")] public async Task<ActionResult<List<DeviceAdminDto>>> Devices([FromQuery] int? brandId, CancellationToken ct) => Ok(await catalogue.ListDevicesAsync(brandId, ct));
    [HttpPost("api/admin/devices")] public async Task<ActionResult<DeviceAdminDto>> CreateDevice([FromBody] SaveDeviceRequest d, CancellationToken ct) => StatusCode(201, await catalogue.SaveDeviceAsync(null, d, ct));
    [HttpPut("api/admin/devices/{id:int}")] public async Task<ActionResult<DeviceAdminDto>> UpdateDevice(int id, [FromBody] SaveDeviceRequest d, CancellationToken ct) => Ok(await catalogue.SaveDeviceAsync(id, d, ct));
    [HttpDelete("api/admin/devices/{id:int}")] public async Task<IActionResult> DeleteDevice(int id, CancellationToken ct) { await catalogue.DeleteDeviceAsync(id, ct); return NoContent(); }

    [HttpGet("api/admin/variants")] public async Task<ActionResult<List<VariantAdminDto>>> Variants([FromQuery] int? deviceId, CancellationToken ct) => Ok(await catalogue.ListVariantsAsync(deviceId, ct));
    [HttpPost("api/admin/variants")] public async Task<ActionResult<VariantAdminDto>> CreateVariant([FromBody] SaveVariantRequest v, CancellationToken ct) => StatusCode(201, await catalogue.SaveVariantAsync(null, User.AdminId(), v, ct));
    [HttpPut("api/admin/variants/{id:int}")] public async Task<ActionResult<VariantAdminDto>> UpdateVariant(int id, [FromBody] SaveVariantRequest v, CancellationToken ct) => Ok(await catalogue.SaveVariantAsync(id, User.AdminId(), v, ct));
    [HttpDelete("api/admin/variants/{id:int}")] public async Task<IActionResult> DeleteVariant(int id, CancellationToken ct) { await catalogue.DeleteVariantAsync(id, ct); return NoContent(); }
}

/// <summary>Questionnaire, pricing rules, limits and the change history.</summary>
[ApiController]
[Authorize(Policy = "AdminOnly")]
public class AdminPricingController(AdminPricingService pricing) : ControllerBase
{
    [HttpGet("api/admin/condition-questions")] public async Task<ActionResult<List<QuestionAdminDto>>> Questions(CancellationToken ct) => Ok(await pricing.ListQuestionsAsync(ct));
    [HttpPost("api/admin/condition-questions")] public async Task<ActionResult<QuestionAdminDto>> CreateQuestion([FromBody] SaveQuestionRequest q, CancellationToken ct) => StatusCode(201, await pricing.SaveQuestionAsync(null, q, ct));
    [HttpPut("api/admin/condition-questions/{id:int}")] public async Task<ActionResult<QuestionAdminDto>> UpdateQuestion(int id, [FromBody] SaveQuestionRequest q, CancellationToken ct) => Ok(await pricing.SaveQuestionAsync(id, q, ct));
    [HttpPost("api/admin/condition-questions/{id:int}/options")] public async Task<ActionResult<OptionAdminDto>> CreateOption(int id, [FromBody] SaveOptionRequest o, CancellationToken ct) => StatusCode(201, await pricing.SaveOptionAsync(id, null, o, ct));
    [HttpPut("api/admin/condition-options/{id:int}")] public async Task<ActionResult<OptionAdminDto>> UpdateOption(int id, [FromBody] SaveOptionRequest o, CancellationToken ct) => Ok(await pricing.SaveOptionAsync(null, id, o, ct));

    [HttpGet("api/admin/pricing-rules")] public async Task<ActionResult<List<PricingRuleAdminDto>>> Rules([FromQuery] int? optionId, [FromQuery] int? questionId, CancellationToken ct) => Ok(await pricing.ListRulesAsync(optionId, questionId, ct));
    [HttpPost("api/admin/pricing-rules")] public async Task<ActionResult<PricingRuleAdminDto>> CreateRule([FromBody] SavePricingRuleRequest r, CancellationToken ct) => StatusCode(201, await pricing.SaveRuleAsync(null, User.AdminId(), r, ct));
    [HttpPut("api/admin/pricing-rules/{id:int}")] public async Task<ActionResult<PricingRuleAdminDto>> UpdateRule(int id, [FromBody] SavePricingRuleRequest r, CancellationToken ct) => Ok(await pricing.SaveRuleAsync(id, User.AdminId(), r, ct));
    [HttpDelete("api/admin/pricing-rules/{id:int}")] public async Task<IActionResult> DeleteRule(int id, CancellationToken ct) { await pricing.DeleteRuleAsync(id, User.AdminId(), ct); return NoContent(); }

    [HttpGet("api/admin/pricing-settings")] public async Task<ActionResult<PricingSettingsDto>> Settings(CancellationToken ct) => Ok(await pricing.GetSettingsAsync(ct));
    [HttpPut("api/admin/pricing-settings")] public async Task<ActionResult<PricingSettingsDto>> SaveSettings([FromBody] SavePricingSettingsRequest s, CancellationToken ct) => Ok(await pricing.SaveSettingsAsync(User.AdminId(), s, ct));

    [HttpGet("api/admin/pricing-audit")] public async Task<ActionResult<PagedResult<PricingAuditDto>>> Audit([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) => Ok(await pricing.AuditAsync(page, pageSize, ct));
}
