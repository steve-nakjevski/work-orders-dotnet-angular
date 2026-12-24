namespace WorkOrders.Domain;

public sealed class Customer(string name, string phone, string? email, string? address)
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public string Name { get; private set; } = name;

    public string Phone { get; private set; } = phone;

    public string? Email { get; private set; } = email;

    public string? Address { get; private set; } = address;

    public bool IsArchived { get; private set; }

    public void Update(string name, string phone, string? email, string? address)
    {
        Name = name;
        Phone = phone;
        Email = email;
        Address = address;
    }

    public void Archive() => IsArchived = true;
}
