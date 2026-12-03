namespace CountrySubmissions.Api.Domain;

public class DistributionStep
{
    public int Id { get; init; }
    public Guid SubmissionId { get; init; }
    public DistributionStatus Status { get; internal set; }
    public int? RecipientId { get; internal set; }
    public int? CompletedById { get; internal set; }
    public DateTime? CompletedAt { get; internal set; }
}
