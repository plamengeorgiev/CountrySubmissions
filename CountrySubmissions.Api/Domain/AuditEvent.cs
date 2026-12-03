namespace CountrySubmissions.Api.Domain;

public class AuditEvent
{
    public int Id { get; init; }
    public Guid SubmissionId { get; init; }
    public AuditAction Action { get; init; }
    public int ActorId { get; init; }
    public DocumentSnapshot? Snapshot { get; init; }
    public string? Comment { get; init; }
    public DateTime OccurredAt { get; init; }
}