namespace WorkOrders.Infrastructure.Seeding;

internal sealed record SampleLogin(string DisplayName, string Email);

internal sealed record SamplePart(string Description, decimal Price);

internal sealed record SampleAppliance(string[] Models, string[] Problems, string[] Work, SamplePart[] Parts);

/// <summary>The invented names and texts the sample data is put together from.</summary>
internal static class SampleCatalog
{
    public const decimal HourlyRate = 68.00m;

    /// <summary>Exactly as long as a title may be, to show how the pages deal with it.</summary>
    public const string LongTitle =
        "Washing machine stops in the middle of the programme, shows error E21, "
        + "and leaves water in the drum after every hot wash";

    public static readonly SampleLogin[] Managers =
    [
        new("Maria Keller", "manager@example.com"),
        new("Daniel Brandt", "daniel.brandt@example.com"),
    ];

    public static readonly SampleLogin[] Technicians =
    [
        new("Jonas Weber", "technician@example.com"),
        new("Lena Hoffmann", "lena.hoffmann@example.com"),
        new("Marko Ilic", "marko.ilic@example.com"),
        new("Sofia Lindqvist", "sofia.lindqvist@example.com"),
        new("Tomas Novak", "tomas.novak@example.com"),
    ];

    public static readonly string[] Businesses =
    [
        "Cafe Lindenhof", "Bakery Sonnenkorn", "Hotel Am Stadtpark", "Laundry Blue Wave", "Bistro Kleine Pause",
        "Copy Shop Nordring", "Dental Office Dr. Albrecht", "Law Office Winter and Partner", "Guesthouse Seeblick",
        "Kindergarten Sternchen", "Fitness Studio Pulse", "Hair Salon Kamm und Schere", "Flower Shop Rosengarten",
        "Restaurant Alte Post", "Office Sharing Werkraum", "Ice Cream Parlour Venezia", "Bookshop Leselust",
        "Car Rental Stadtmobil", "Tax Office Berger", "Butcher Shop Hartmann", "Yoga Studio Atemraum",
        "Print Studio Farbwerk", "Pharmacy Am Markt", "Travel Agency Fernweh",
    ];

    public static readonly string[] People =
    [
        "Anna Schubert", "Peter Lang", "Julia Krause", "Stefan Vogt", "Katrin Busch", "Michael Arnold",
        "Sabine Frank", "Thomas Engel", "Nicole Pohl", "Andreas Haas", "Claudia Seidel", "Martin Graf",
        "Monika Dietrich", "Oliver Kuhn", "Petra Ludwig", "Frank Ott",
    ];

    public static readonly string[] Streets =
    [
        "Lindenweg", "Bahnhofstrasse", "Gartenallee", "Am Stadtpark", "Mühlenweg", "Schillerplatz",
        "Nordring", "Hafenstrasse", "Kirchgasse", "Wiesengrund",
    ];

    public static readonly string[] Cities = ["Berlin", "Potsdam", "Leipzig", "Dresden"];

    public static readonly string?[] Descriptions =
    [
        null,
        null,
        "The customer says it started last week.",
        "It happens every time, not only now and then.",
        "Reported by phone. Please call before the visit.",
        "The appliance is in the basement. Access is through the back entrance.",
        "Still under the extended warranty, the customer has the receipt.",
        "The customer already tried to switch it off and on again.",
    ];

    public static readonly string[] Notes =
    [
        "Called the customer to confirm the visit.",
        "The customer is in after 14:00.",
        "Parking is in the yard behind the building.",
        "The customer asked for a call 30 minutes before arrival.",
        "Photos of the type plate are in the shared folder.",
    ];

    public static readonly string[] CancelReasons =
    [
        "The customer bought a new appliance.",
        "Entered twice, the other order stays.",
        "The customer does not answer any more.",
        "The repair would cost more than the appliance is worth.",
    ];

    public static readonly SampleAppliance[] Appliances =
    [
        new(
            ["Washing machine Nordwell W 714", "Washing machine Kessa Aqua 8", "Washing machine Alvora Eco 7"],
            [
                "Washing machine does not drain",
                "Washing machine is loud when spinning",
                "Washing machine door does not open",
                "Water under the washing machine",
                "Washing machine stops with error E18",
            ],
            ["Replaced the drain pump", "Replaced the drum bearings", "Replaced the door lock", "Cleaned the filter and the drain hose"],
            [new("Drain pump", 42.90m), new("Drum bearing set", 36.50m), new("Door lock", 28.00m), new("Inlet hose", 12.40m)]),
        new(
            ["Coffee machine Brento Barista 2", "Coffee machine Tivano Duo", "Coffee machine Lumera Pro 3"],
            [
                "Coffee machine shows error 8",
                "Coffee machine leaks water",
                "Coffee is only lukewarm",
                "Milk frother makes no foam",
                "Grinder of the coffee machine is blocked",
            ],
            ["Descaled and replaced the seals", "Replaced the brewing unit", "Replaced the heating element", "Cleaned and adjusted the grinder"],
            [new("Seal set", 9.80m), new("Brewing unit", 64.00m), new("Heating element", 38.75m), new("Milk hose", 6.50m)]),
        new(
            ["Printer Lumera Office 420", "Printer Kessa Jet 55", "Printer Nordwell Laser 2"],
            [
                "Printer pulls in several sheets at once",
                "Printer shows a paper jam without paper",
                "Stripes on every printed page",
                "Printer is not found in the network",
                "Printer prints only blank pages",
            ],
            ["Replaced the pickup rollers", "Cleaned the paper path and the sensors", "Replaced the fuser unit", "Set up the network connection again"],
            [new("Pickup roller set", 18.90m), new("Fuser unit", 89.00m), new("Transfer belt", 74.50m), new("Network card", 45.00m)]),
        new(
            ["Fridge Alvora Cool 300", "Fridge Kessa Frost 2", "Fridge Nordwell K 55"],
            [
                "Fridge does not cool enough",
                "Fridge is very loud",
                "Ice builds up on the back wall of the fridge",
                "Fridge door does not close tight",
                "Water collects under the vegetable drawer",
            ],
            ["Replaced the thermostat", "Replaced the door seal", "Cleaned the drain channel", "Replaced the fan motor"],
            [new("Thermostat", 24.30m), new("Door seal", 31.00m), new("Fan motor", 47.20m), new("Refrigerant refill", 95.99m)]),
        new(
            ["Air conditioner Tivano Breeze 35", "Air conditioner Brento Split 2", "Air conditioner Lumera Air 5"],
            [
                "Air conditioner drips inside",
                "Air conditioner does not cool",
                "Air conditioner smells musty",
                "Remote control of the air conditioner has no effect",
                "Outdoor unit of the air conditioner rattles",
            ],
            ["Cleaned the condensate drain", "Refilled the refrigerant and checked for leaks", "Cleaned the filters and the heat exchanger", "Replaced the control board"],
            [new("Filter set", 14.90m), new("Condensate pump", 58.00m), new("Control board", 112.00m), new("Refrigerant refill", 95.99m)]),
    ];
}
