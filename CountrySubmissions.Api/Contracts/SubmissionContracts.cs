using CountrySubmissions.Api.Domain;

namespace CountrySubmissions.Api.Contracts;

public record CreateSubmissionRequest(string Title);
public record SubmitDecisionRequest(int ReviewerId);
public record ApproveRequest(int SnapshotNumber, string? Comment);
public record ReturnRequest(int SnapshotNumber, string Comment);
public record CompleteDistributionRequest(int RecipientId);

public record SubmissionResponse(
    Guid Id, string Title, string CountryCode, int CreatedById,
    DecisionStatus DecisionStatus, int? AssignedReviewerId,
    int? CurrentSnapshotNumber, int? ApprovedSnapshotNumber,
    DistributionStatus DistributionStatus, int? RecipientId,
    int? CompletedById, DateTime? CompletedAt);

public record SnapshotResponse(
    int Number, string FileName, string ContentType, string Sha256,
    int ReviewerId, int SubmittedById, DateTime SubmittedAt);

public record AuditResponse(
    int Id, AuditAction Action, int ActorId, int? SnapshotNumber,
    string? Comment, DateTime OccurredAt);

public record NamedItem(int Id, string Name);
public record FileDownload(string FileName, string ContentType, byte[] Content);