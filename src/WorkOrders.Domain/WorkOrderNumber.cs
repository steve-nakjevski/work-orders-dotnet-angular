namespace WorkOrders.Domain;

public static class WorkOrderNumber
{
    public const string Prefix = "WO-";

    public const int Digits = 6;

    /// <summary>123 becomes WO-000123. A number with more than six digits keeps all of them.</summary>
    public static string Format(int number) =>
        Prefix + number.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(Digits, '0');
}
