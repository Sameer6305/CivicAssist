using CivicAssist.Api.Domain;
using CivicAssist.Api.Services.Triage;

namespace CivicAssist.Api.Tests.Unit;

public class TriageValidatorTests
{
    private static readonly Category Streetlight = new() { Id = 2, Name = "Streetlight Outage", DefaultDepartmentId = 1 };
    private static readonly Category Pothole = new() { Id = 1, Name = "Pothole / Road Damage", DefaultDepartmentId = 2 };
    private static readonly Category Other = new() { Id = 7, Name = "Other", DefaultDepartmentId = 1 };
    private static readonly Category[] Categories = [Streetlight, Pothole, Other];
    private static readonly int[] Departments = [1, 2, 3];

    private static ValidatedTriage Validate(int category, string priority, int department, double confidence = 0.8,
        string text = "Streetlight is off on my street") =>
        TriageValidator.Validate(new TriageSuggestion(category, priority, department, confidence), text, Categories, Departments);

    [Fact]
    public void Valid_suggestion_is_kept_unchanged()
    {
        var result = Validate(2, "Medium", 1);

        Assert.Equal((2, Priority.Medium, 1), (result.CategoryId, result.Priority, result.DepartmentId));
        Assert.False(result.WasOverridden);
    }

    [Fact]
    public void Unknown_category_falls_back_to_other()
    {
        var result = Validate(99, "Low", 1);

        Assert.Equal(Other.Id, result.CategoryId);
        Assert.Contains(result.Overrides, o => o.Contains("Unknown category id 99"));
    }

    [Fact]
    public void Unknown_department_falls_back_to_the_categorys_default()
    {
        var result = Validate(1, "High", 42, text: "Pothole on main road");

        Assert.Equal(Pothole.DefaultDepartmentId, result.DepartmentId);
        Assert.True(result.WasOverridden);
    }

    [Theory]
    [InlineData("Urgent")]
    [InlineData("")]
    [InlineData("99")] // numeric strings parse as enums in .NET: must still be rejected
    public void Invalid_priority_becomes_medium(string priority)
    {
        var result = Validate(2, priority, 1);

        Assert.Equal(Priority.Medium, result.Priority);
        Assert.Contains(result.Overrides, o => o.Contains("Invalid priority"));
    }

    [Fact]
    public void Priority_is_parsed_case_insensitively()
    {
        Assert.Equal(Priority.High, Validate(2, "high", 1).Priority);
    }

    [Theory]
    [InlineData("A live wire is hanging from the pole")]
    [InlineData("Strong smell of gas near the school")]
    [InlineData("The wire is SPARKING in the rain")]
    [InlineData("Road cave-in after the rain")]
    public void Safety_keywords_force_critical(string text)
    {
        var result = Validate(2, "Low", 1, text: text);

        Assert.Equal(Priority.Critical, result.Priority);
        Assert.Contains(result.Overrides, o => o.StartsWith("Safety rule"));
    }

    [Fact]
    public void Already_critical_needs_no_override()
    {
        var result = Validate(2, "Critical", 1, text: "Exposed wire sparking");
        Assert.False(result.WasOverridden);
    }

    [Theory]
    [InlineData(1.7, 1.0)]
    [InlineData(-0.2, 0.0)]
    [InlineData(double.NaN, 0.0)]
    public void Confidence_is_clamped(double input, double expected) =>
        Assert.Equal(expected, Validate(2, "Low", 1, input).Confidence);
}
