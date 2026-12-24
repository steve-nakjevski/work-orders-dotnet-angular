namespace WorkOrders.Domain;

public static class Limits
{
    public const int TitleMin = 3;
    public const int TitleMax = 120;

    /// <summary>Description, notes and comments.</summary>
    public const int TextMax = 2000;

    public const int ApplianceMin = 2;
    public const int ApplianceMax = 120;

    public const int LineDescriptionMin = 2;
    public const int LineDescriptionMax = 200;

    public const int CustomerNameMin = 2;
    public const int CustomerNameMax = 120;
    public const int CustomerPhoneMin = 5;
    public const int CustomerPhoneMax = 30;
    public const int CustomerEmailMax = 254;
    public const int CustomerAddressMax = 300;

    public const int UserDisplayNameMax = 120;

    public const decimal QuantityMax = 1_000m;
    public const decimal UnitPriceMax = 100_000m;
    public const int DecimalPlaces = 2;

    public const int SearchMax = 100;

    /// <summary>The years a date filter accepts.</summary>
    public const int YearMin = 2000;
    public const int YearMax = 2100;

    public const int PageMax = 10_000;
    public const int PageSizeDefault = 25;
    public const int PageSizeMax = 100;

    /// <summary>The most orders one Excel export holds.</summary>
    public const int ExportMaxRows = 10_000;
}
