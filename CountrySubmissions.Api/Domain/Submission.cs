using System.Security.Cryptography;

namespace CountrySubmissions.Api.Domain;

public class Submission
{
    private readonly List<DocumentSnapshot> _snapshots = [];
    private readonly List<AuditEvent> _auditEvents = [];

    private Submission() { }   // forces callers to use Create; EF can still use it

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Title { get; private set; } = "";
    public string CountryCode { get; private set; } = "";
    public int CreatedById { get; private set; }
    public Guid Version { get; private set; }
    public DecisionStep Decision { get; private set; } = null!;
    public DistributionStep Distribution { get; private set; } = null!;
    public DraftDocument? Draft { get; private set; }
    public IReadOnlyCollection<DocumentSnapshot> Snapshots => _snapshots;
    public IReadOnlyCollection<AuditEvent> AuditEvents => _auditEvents;

    public static Submission Create(string title, User editor, DateTime now)
    {
        if (editor.Role != UserRole.Editor)
            throw new ForbiddenException("Only an Editor can create a submission.");
        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidInputException("Title is required.");

        var submission = new Submission
        {
            Title = title.Trim(),
            CountryCode = editor.CountryCode,
            CreatedById = editor.Id,
            Decision = new DecisionStep(),
            Distribution = new DistributionStep()
        };
        submission.Record(AuditAction.Created, editor, now);
        return submission;
    }

    public void UploadDocument(User editor, string fileName, string contentType,
        byte[] content, DateTime now)
    {
        RequireEditor(editor);
        RequireEditable();

        if (Draft is null)
        {
            Draft = new DraftDocument
            {
                FileName = fileName,
                ContentType = contentType,
                Content = content.ToArray()
            };
        }
        else
        {
            Draft.FileName = fileName;
            Draft.ContentType = contentType;
            Draft.Content = content.ToArray();
        }
        Record(AuditAction.DocumentUploaded, editor, now);
    }

    public void SubmitDecision(User editor, User reviewer, DateTime now)
    {
        RequireEditor(editor);
        RequireEditable();
        if (Draft is null)
            throw new WorkflowConflictException("Upload a document first.");
        if (reviewer.Role != UserRole.Reviewer || reviewer.CountryCode != CountryCode)
            throw new InvalidInputException("The reviewer is not eligible.");

        var snapshot = new DocumentSnapshot
        {
            Number = (Decision.CurrentSnapshot?.Number ?? 0) + 1,
            FileName = Draft.FileName,
            ContentType = Draft.ContentType,
            Content = Draft.Content.ToArray(),   // copy, not a shared reference
            Sha256 = Convert.ToHexString(SHA256.HashData(Draft.Content)),
            ReviewerId = reviewer.Id,
            SubmittedById = editor.Id,
            SubmittedAt = now
        };
        _snapshots.Add(snapshot);
        Decision.CurrentSnapshot = snapshot;
        Decision.AssignedReviewerId = reviewer.Id;
        Decision.Status = DecisionStatus.InReview;
        Record(AuditAction.DecisionSubmitted, editor, now, snapshot);
    }

    public void Approve(User reviewer, int snapshotNumber, string? comment, DateTime now)
    {
        var snapshot = RequireReviewable(reviewer, snapshotNumber);
        Decision.ApprovedSnapshot = snapshot;
        Decision.Status = DecisionStatus.Approved;
        Record(AuditAction.DecisionApproved, reviewer, now, snapshot, comment);
    }

    public void Return(User reviewer, int snapshotNumber, string comment, DateTime now)
    {
        var snapshot = RequireReviewable(reviewer, snapshotNumber);
        if (string.IsNullOrWhiteSpace(comment))
            throw new InvalidInputException("A comment is required.");
        Decision.Status = DecisionStatus.Returned;
        Record(AuditAction.DecisionReturned, reviewer, now, snapshot, comment);
    }

    public void CompleteDistribution(User editor, Recipient recipient, DateTime now)
    {
        RequireEditor(editor);
        if (Decision.Status != DecisionStatus.Approved)
            throw new WorkflowConflictException("The decision is not approved.");
        if (Distribution.Status == DistributionStatus.Completed)
            throw new WorkflowConflictException("Distribution is already complete.");
        if (recipient.CountryCode != CountryCode)
            throw new InvalidInputException("The recipient is not eligible.");

        Distribution.Status = DistributionStatus.Completed;
        Distribution.RecipientId = recipient.Id;
        Distribution.CompletedById = editor.Id;
        Distribution.CompletedAt = now;
        Record(AuditAction.DistributionCompleted, editor, now, Decision.ApprovedSnapshot);
    }

    private void RequireEditor(User user)
    {
        if (user.Role != UserRole.Editor || user.CountryCode != CountryCode)
            throw new ForbiddenException("Only an Editor from this country can do this.");
    }

    private void RequireEditable()
    {
        if (Decision.Status is not (DecisionStatus.Draft or DecisionStatus.Returned))
            throw new WorkflowConflictException("The decision step cannot be edited now.");
    }

    private DocumentSnapshot RequireReviewable(User user, int snapshotNumber)
    {
        if (user.Role != UserRole.Reviewer || user.CountryCode != CountryCode
            || user.Id != Decision.AssignedReviewerId)
            throw new ForbiddenException("Only the assigned Reviewer can do this.");
        if (Decision.Status != DecisionStatus.InReview)
            throw new WorkflowConflictException("The submission is not in review.");
        if (Decision.CurrentSnapshot is not { } snapshot || snapshot.Number != snapshotNumber)
            throw new WorkflowConflictException("This is not the current snapshot.");
        return snapshot;
    }

    private void Record(AuditAction action, User actor, DateTime now,
        DocumentSnapshot? snapshot = null, string? comment = null)
    {
        Version = Guid.NewGuid();
        _auditEvents.Add(new AuditEvent
        {
            Action = action,
            ActorId = actor.Id,
            Snapshot = snapshot,
            Comment = comment,
            OccurredAt = now
        });
    }
}