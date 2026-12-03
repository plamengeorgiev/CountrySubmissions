namespace CountrySubmissions.Api.Domain;

public class DecisionStep
{
    public int Id { get; init; }
    public Guid SubmissionId { get; init; }
    public DecisionStatus Status { get; internal set; }
    public int? AssignedReviewerId { get; internal set; }
    public DocumentSnapshot? CurrentSnapshot { get; internal set; }
    public DocumentSnapshot? ApprovedSnapshot { get; internal set; }
}
