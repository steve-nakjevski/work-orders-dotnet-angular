using System.Net.Mail;
using WorkOrders.Domain;

namespace WorkOrders.Application.Validation;

/// <summary>
/// Collects the errors of one request by field. Each check returns the same object, so a request
/// lists its rules one below the other. A field keeps its first error.
/// </summary>
public sealed class Rules
{
    public Dictionary<string, string[]> Errors { get; } = [];

    /// <summary>Text is stored without the spaces around it, so the checks don't count them either.</summary>
    public static string? TrimToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Reads one name of a list, like "waitingForParts", in any case. The query string binder of ASP.NET
    /// wants the exact C# spelling and also takes numbers, so the list filters come in as text and are read here.
    /// </summary>
    public static TEnum? ParseChoice<TEnum>(string? value)
        where TEnum : struct, Enum
    {
        var text = TrimToNull(value);
        foreach (var choice in Enum.GetValues<TEnum>())
        {
            if (string.Equals(choice.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                return choice;
            }
        }

        return null;
    }

    public Rules Add(string field, string message)
    {
        Errors.TryAdd(field, [message]);
        return this;
    }

    public Rules Required(string field, string? value, int min, int max)
    {
        var text = TrimToNull(value);
        if (text is null)
        {
            return Add(field, "This field is required.");
        }

        return text.Length < min || text.Length > max
            ? Add(field, $"Use {min} to {max} characters.")
            : this;
    }

    /// <summary>An id, a version or a choice that the request must send.</summary>
    public Rules Required<T>(string field, T? value)
        where T : struct =>
        value is null ? Add(field, "This field is required.") : this;

    public Rules Optional(string field, string? value, int max) =>
        TrimToNull(value) is { } text && text.Length > max
            ? Add(field, $"Use up to {max} characters.")
            : this;

    public Rules OptionalEmail(string field, string? value, int max)
    {
        var text = TrimToNull(value);
        if (text is null)
        {
            return this;
        }

        if (text.Length > max)
        {
            return Add(field, $"Use up to {max} characters.");
        }

        // MailAddress also accepts "Name <address>". Comparing with the input leaves only the plain address.
        var isPlainAddress = MailAddress.TryCreate(text, out var address) && address.Address == text;
        return isPlainAddress ? this : Add(field, "Enter a valid email address.");
    }

    public Rules Range(string field, int value, int min, int max) =>
        value < min || value > max
            ? Add(field, $"Use a number from {min} to {max}.")
            : this;

    /// <summary>
    /// A required quantity or price. With aboveMin the lowest value itself is not accepted,
    /// as for a quantity, which must be more than 0.
    /// </summary>
    public Rules Number(string field, decimal? value, decimal min, decimal max, bool aboveMin = false)
    {
        if (value is not { } number)
        {
            return Add(field, "This field is required.");
        }

        if (number < min || number > max || (aboveMin && number == min))
        {
            return Add(field, aboveMin ? $"Use a number above {min}, up to {max}." : $"Use a number from {min} to {max}.");
        }

        return decimal.Round(number, Limits.DecimalPlaces) == number
            ? this
            : Add(field, $"Use at most {Limits.DecimalPlaces} decimals.");
    }

    /// <summary>
    /// A date far from today is a typing mistake. The first and the last day of the calendar
    /// also have no midnight in every time zone, so they can't be turned into a time.
    /// </summary>
    public Rules Day(string field, DateOnly? value) =>
        value is { } day && (day.Year < Limits.YearMin || day.Year > Limits.YearMax)
            ? Add(field, $"Use a date from {Limits.YearMin} to {Limits.YearMax}.")
            : this;

    public Rules Choice<TEnum>(string field, string? value)
        where TEnum : struct, Enum =>
        TrimToNull(value) is not null && ParseChoice<TEnum>(value) is null
            ? Add(field, "This value is not one of the choices.")
            : this;

    /// <summary>JSON also accepts a number for a list of names, and any number fits.</summary>
    public Rules Defined<TEnum>(string field, TEnum? value)
        where TEnum : struct, Enum =>
        value is { } given && !Enum.IsDefined(given)
            ? Add(field, "This value is not one of the choices.")
            : this;
}
