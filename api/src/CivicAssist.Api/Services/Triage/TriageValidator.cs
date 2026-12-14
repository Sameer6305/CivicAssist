using System.Text.RegularExpressions;
using CivicAssist.Api.Domain;

namespace CivicAssist.Api.Services.Triage;

/// <summary>What the agent proposed (values may be invalid: the LLM is not trusted).</summary>
public record TriageSuggestion(int CategoryId, string Priority, int DepartmentId, double Confidence);

/// <summary>What will be saved, plus every correction that was needed to get there.</summary>
public record ValidatedTriage(int CategoryId, Priority Priority, int DepartmentId, double Confidence, IReadOnlyList<string> Overrides)
{
    public bool WasOverridden => Overrides.Count > 0;
}

/// <summary>
/// The API's final say over the agent's output. Pure function: easy to unit test.
/// Rules: ids must exist (fallbacks: 'Other' category, the category's default department);
/// an unknown priority becomes Medium; obvious life-safety keywords force Critical.
/// </summary>
public static partial class TriageValidator
{
    public const string FallbackCategoryName = "Other";

    [GeneratedRegex(
        @"\b(gas leak|smell(s|ing)? (of )?gas|live wire|exposed wire|sparking|electrocut\w*|on fire|caught fire|smoke|cave-?in|caved in|sinkhole|collapsed?)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex SafetyKeywords();

    public static ValidatedTriage Validate(
        TriageSuggestion suggestion,
        string requestText,
        IReadOnlyCollection<Category> categories,
        IReadOnlyCollection<int> departmentIds)
    {
        var overrides = new List<string>();

        var category = categories.FirstOrDefault(c => c.Id == suggestion.CategoryId);
        if (category is null)
        {
            category = categories.FirstOrDefault(c => c.Name == FallbackCategoryName)
                       ?? throw new InvalidOperationException($"Fallback category '{FallbackCategoryName}' is missing.");
            overrides.Add($"Unknown category id {suggestion.CategoryId}; used '{category.Name}'.");
        }

        var departmentId = suggestion.DepartmentId;
        if (!departmentIds.Contains(departmentId))
        {
            departmentId = category.DefaultDepartmentId;
            overrides.Add($"Unknown department id {suggestion.DepartmentId}; used the category's default department.");
        }

        if (!Enum.TryParse<Priority>(suggestion.Priority, ignoreCase: true, out var priority) || !Enum.IsDefined(priority))
        {
            priority = Priority.Medium;
            overrides.Add($"Invalid priority '{suggestion.Priority}'; used Medium.");
        }

        var match = SafetyKeywords().Match(requestText);
        if (match.Success && priority != Priority.Critical)
        {
            overrides.Add($"Safety rule: text mentions '{match.Value}', raised priority from {priority} to Critical.");
            priority = Priority.Critical;
        }

        var confidence = double.IsFinite(suggestion.Confidence) ? Math.Clamp(suggestion.Confidence, 0, 1) : 0;
        return new ValidatedTriage(category.Id, priority, departmentId, confidence, overrides);
    }
}
