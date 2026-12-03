namespace CountrySubmissions.Api.Domain;

public class DocumentSnapshot   // init = set once, at creation
{
    public int Id { get; init; }
    public Guid SubmissionId { get; init; }
    public int Number { get; init; }
    public required string FileName { get; init; }
    public required string ContentType { get; init; }
    public required byte[] Content { get; init; }
    public required string Sha256 { get; init; }
    public int ReviewerId { get; init; }
    public int SubmittedById { get; init; }
    public DateTime SubmittedAt { get; init; }
}