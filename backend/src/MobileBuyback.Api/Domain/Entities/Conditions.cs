using MobileBuyback.Api.Domain.Enums;

namespace MobileBuyback.Api.Domain.Entities;

public class ConditionQuestion : BaseEntity
{
    /// <summary>Stable machine code, e.g. "screen". Never shown to customers.</summary>
    public string Code { get; set; } = "";
    public string Text { get; set; } = "";
    public string? HelpText { get; set; }
    public QuestionCategory Category { get; set; }
    public SelectionType SelectionType { get; set; }
    public bool IsRequired { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public List<ConditionOption> Options { get; set; } = new();
}

public class ConditionOption : BaseEntity
{
    public int ConditionQuestionId { get; set; }
    public ConditionQuestion? Question { get; set; }
    public string Code { get; set; } = "";
    public string Label { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}
