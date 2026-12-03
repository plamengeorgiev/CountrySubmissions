using CountrySubmissions.Api.Domain;

namespace CountrySubmissions.Tests;

public class SubmissionTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private readonly User _editor = NewUser(1, UserRole.Editor);
    private readonly User _reviewer = NewUser(2, UserRole.Reviewer);
    private readonly User _otherReviewer = NewUser(3, UserRole.Reviewer);

    private static User NewUser(int id, UserRole role, string country = "AA") =>
        new() { Id = id, Name = $"User {id}", Role = role, CountryCode = country };

    private Submission InReview()
    {
        var s = Submission.Create("Plan", _editor, Now);
        s.UploadDocument(_editor, "v1.pdf", "application/pdf", [1, 2, 3], Now);
        s.SubmitDecision(_editor, _reviewer, Now);
        return s;
    }

    [Fact]
    public void Resubmission_preserves_history_and_approves_the_new_snapshot()
    {
        var s = InReview();
        s.Return(_reviewer, 1, "Please revise", Now);
        s.UploadDocument(_editor, "v2.pdf", "application/pdf", [4, 5, 6], Now);
        s.SubmitDecision(_editor, _reviewer, Now);
        s.Approve(_reviewer, 2, null, Now);

        Assert.Equal(2, s.Snapshots.Count);
        Assert.Equal(new byte[] { 1, 2, 3 }, s.Snapshots.First().Content);
        Assert.Equal(2, s.Decision.ApprovedSnapshot!.Number);
    }

    [Fact]
    public void Unassigned_reviewer_cannot_approve() =>
        Assert.Throws<ForbiddenException>(() =>
            InReview().Approve(_otherReviewer, 1, null, Now));

    [Fact]
    public void Editor_cannot_approve() =>
        Assert.Throws<ForbiddenException>(() =>
            InReview().Approve(_editor, 1, null, Now));

    [Fact]
    public void Document_cannot_change_during_review_and_no_audit_is_added()
    {
        var s = InReview();
        var before = s.AuditEvents.Count;

        Assert.Throws<WorkflowConflictException>(() =>
            s.UploadDocument(_editor, "x.pdf", "application/pdf", [9], Now));

        Assert.Equal(before, s.AuditEvents.Count);
    }

    [Fact]
    public void Distribution_fails_before_approval()
    {
        // Arrange: submitted, then returned
        var s = InReview();
        s.Return(_reviewer, 1, "Please revise", Now);
        var recipient = new Recipient { Id = 1, Name = "Clinic Network", CountryCode = "AA" };
        var auditCount = s.AuditEvents.Count;

        // Act + assert: the action is refused
        Assert.Throws<WorkflowConflictException>(() =>
            s.CompleteDistribution(_editor, recipient, Now));

        // Assert: nothing changed
        Assert.Equal(DistributionStatus.Pending, s.Distribution.Status);
        Assert.Equal(auditCount, s.AuditEvents.Count);
    }

    [Fact]
    public void Approving_an_old_snapshot_fails()
    {
        var s = InReview();
        s.Return(_reviewer, 1, "Please revise", Now);
        s.UploadDocument(_editor, "v2.pdf", "application/pdf", [4, 5, 6], Now);
        s.SubmitDecision(_editor, _reviewer, Now);

        Assert.Throws<WorkflowConflictException>(() =>
            s.Approve(_reviewer, 1, null, Now));
        Assert.Equal(DecisionStatus.InReview, s.Decision.Status);
        Assert.Null(s.Decision.ApprovedSnapshot);
    }

    [Fact]
    public void Reviewer_cannot_submit()
    {
        var s = Submission.Create("Plan", _editor, Now);
        s.UploadDocument(_editor, "v1.pdf", "application/pdf", [1, 2, 3], Now);

        Assert.Throws<ForbiddenException>(() =>
            s.SubmitDecision(_reviewer, _reviewer, Now));
    }

    [Fact]
    public void Reviewer_from_another_country_cannot_be_assigned()
    {
        var s = Submission.Create("Plan", _editor, Now);
        s.UploadDocument(_editor, "v1.pdf", "application/pdf", [1, 2, 3], Now);
        var foreignReviewer = NewUser(4, UserRole.Reviewer, "BB");

        Assert.Throws<InvalidInputException>(() =>
            s.SubmitDecision(_editor, foreignReviewer, Now));
    }
}