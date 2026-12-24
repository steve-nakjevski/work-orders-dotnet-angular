using System.Globalization;
using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.Validation;

public sealed class RulesTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Required_text_that_is_missing_or_only_spaces_is_an_error(string? value)
    {
        var errors = new Rules().Required("title", value, 3, 120).Errors;

        Assert.True(errors.ContainsKey("title"));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(120, true)]
    [InlineData(121, false)]
    public void Required_text_must_be_between_the_shortest_and_the_longest_length(int length, bool valid)
    {
        var errors = new Rules().Required("title", new string('a', length), 3, 120).Errors;

        Assert.Equal(valid, errors.Count == 0);
    }

    [Fact]
    public void Spaces_around_the_text_do_not_count()
    {
        var errors = new Rules().Required("title", "  ab  ", 3, 120).Errors;

        Assert.True(errors.ContainsKey("title"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Second floor")]
    public void Optional_text_can_be_missing(string? value)
    {
        var errors = new Rules().Optional("address", value, 300).Errors;

        Assert.Empty(errors);
    }

    [Fact]
    public void Optional_text_can_not_be_longer_than_the_limit()
    {
        var errors = new Rules().Optional("address", new string('a', 301), 300).Errors;

        Assert.True(errors.ContainsKey("address"));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("office@lindenhof.example.com", true)]
    [InlineData("office", false)]
    [InlineData("office@", false)]
    [InlineData("@example.com", false)]
    [InlineData("office @example.com", false)]
    [InlineData("Office <office@example.com>", false)]
    public void Optional_email_must_look_like_an_email_when_it_is_there(string? value, bool valid)
    {
        var errors = new Rules().OptionalEmail("email", value, 254).Errors;

        Assert.Equal(valid, errors.Count == 0);
    }

    [Fact]
    public void Optional_email_can_not_be_longer_than_the_limit()
    {
        var email = new string('a', 255 - "@example.com".Length) + "@example.com";

        var errors = new Rules().OptionalEmail("email", email, 254).Errors;

        Assert.True(errors.ContainsKey("email"));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void A_number_must_be_inside_its_range(int value, bool valid)
    {
        var errors = new Rules().Range("pageSize", value, 1, 100).Errors;

        Assert.Equal(valid, errors.Count == 0);
    }

    [Theory]
    [InlineData("1999-12-31", false)]
    [InlineData("2000-01-01", true)]
    [InlineData("2100-12-31", true)]
    [InlineData("2101-01-01", false)]
    [InlineData(null, true)]
    public void A_date_must_be_in_the_years_the_filters_accept(string? value, bool valid)
    {
        DateOnly? day = value is null ? null : DateOnly.ParseExact(value, "yyyy-MM-dd");

        var errors = new Rules().Day("createdFrom", day).Errors;

        Assert.Equal(valid, errors.Count == 0);
    }

    [Theory]
    [InlineData("waitingForParts", WorkOrderStatus.WaitingForParts)]
    [InlineData("WAITINGFORPARTS", WorkOrderStatus.WaitingForParts)]
    [InlineData(" new ", WorkOrderStatus.New)]
    [InlineData("waiting", null)]
    [InlineData("new,closed", null)]
    [InlineData("3", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void A_choice_is_read_by_its_name_in_any_case(string? text, WorkOrderStatus? expected)
    {
        Assert.Equal(expected, Rules.ParseChoice<WorkOrderStatus>(text));
    }

    [Fact]
    public void Text_that_is_not_a_name_of_the_list_is_an_error_and_no_text_is_fine()
    {
        var errors = new Rules()
            .Choice<Priority>("priority", "soon")
            .Choice<WorkOrderStatus>("status", "closed")
            .Choice<LineKind>("kind", null)
            .Choice<LineKind>("other", "")
            .Errors;

        Assert.Equal(["priority"], errors.Keys);
    }

    [Fact]
    public void A_value_that_is_not_one_of_the_names_of_its_list_is_an_error()
    {
        var errors = new Rules()
            .Defined("priority", (Priority?)99)
            .Defined("status", (WorkOrderStatus?)WorkOrderStatus.Closed)
            .Defined("kind", (LineKind?)null)
            .Errors;

        Assert.Equal(["priority"], errors.Keys);
    }

    [Fact]
    public void A_field_keeps_its_first_error_and_every_field_gets_its_own()
    {
        var errors = new Rules()
            .Add("name", "First.")
            .Add("name", "Second.")
            .Add("phone", "Other.")
            .Errors;

        Assert.Equal(["First."], errors["name"]);
        Assert.Equal(["Other."], errors["phone"]);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("  ", null)]
    [InlineData("  Lindenweg 4 ", "Lindenweg 4")]
    public void Trimmed_text_is_null_when_nothing_is_left(string? value, string? expected)
    {
        Assert.Equal(expected, Rules.TrimToNull(value));
    }

    [Fact]
    public void A_required_value_that_is_missing_is_an_error()
    {
        var errors = new Rules()
            .Required("version", (int?)null)
            .Required("customerId", (Guid?)Guid.Empty)
            .Required("priority", (Priority?)Priority.Low)
            .Errors;

        Assert.Equal(["version"], errors.Keys);
    }

    [Theory]
    [InlineData("0", true)]
    [InlineData("100000", true)]
    [InlineData("12.5", true)]
    [InlineData("-0.01", false)]
    [InlineData("100000.01", false)]
    public void A_number_must_be_between_the_lowest_and_the_highest_value(string value, bool valid)
    {
        var errors = new Rules().Number("unitPrice", decimal.Parse(value, CultureInfo.InvariantCulture), 0m, 100_000m).Errors;

        Assert.Equal(valid, errors.Count == 0);
    }

    [Theory]
    [InlineData("0", false)]
    [InlineData("0.01", true)]
    [InlineData("1000", true)]
    [InlineData("1000.01", false)]
    public void A_number_above_the_lowest_value_does_not_accept_that_value_itself(string value, bool valid)
    {
        var errors = new Rules()
            .Number("quantity", decimal.Parse(value, CultureInfo.InvariantCulture), 0m, 1_000m, aboveMin: true)
            .Errors;

        Assert.Equal(valid, errors.Count == 0);
    }

    /// <summary>Zeros at the end are not a third decimal: 1.250 is 1.25.</summary>
    [Theory]
    [InlineData("1.25", true)]
    [InlineData("1.250", true)]
    [InlineData("1.255", false)]
    [InlineData("0.001", false)]
    public void A_number_has_at_most_two_decimals(string value, bool valid)
    {
        var errors = new Rules().Number("quantity", decimal.Parse(value, CultureInfo.InvariantCulture), 0m, 1_000m).Errors;

        Assert.Equal(valid, errors.Count == 0);
    }

    [Fact]
    public void A_missing_number_is_an_error()
    {
        var errors = new Rules().Number("quantity", null, 0m, 1_000m).Errors;

        Assert.True(errors.ContainsKey("quantity"));
    }
}
