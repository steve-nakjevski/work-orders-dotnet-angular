using System.Net.Mail;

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

    /// <summary>JSON and the query string also accept a number for a list of names, and any number fits.</summary>
    public Rules Defined<TEnum>(string field, TEnum? value)
        where TEnum : struct, Enum =>
        value is { } given && !Enum.IsDefined(given)
            ? Add(field, "This value is not one of the choices.")
            : this;
}
