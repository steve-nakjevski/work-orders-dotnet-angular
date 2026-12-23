namespace WorkOrders.Domain;

public sealed class WorkOrderNote
{
    internal WorkOrderNote(Guid authorId, string text, DateTimeOffset createdAt)
    {
        AuthorId = authorId;
        Text = text;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid AuthorId { get; private set; }

    public string Text { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
