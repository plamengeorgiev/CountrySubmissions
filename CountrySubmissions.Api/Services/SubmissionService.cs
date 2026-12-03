using System.Linq.Expressions;
using CountrySubmissions.Api.Contracts;
using CountrySubmissions.Api.Data;
using CountrySubmissions.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace CountrySubmissions.Api.Services;

public class SubmissionService(AppDbContext db)
{
    // ---- Actions: load, call the domain, save ----

    public async Task<SubmissionResponse> CreateAsync(int userId, string title)
    {
        var user = await GetUserAsync(userId);
        var submission = Submission.Create(title, user, DateTime.UtcNow);
        db.Submissions.Add(submission);
        await db.SaveChangesAsync();
        return await GetAsync(userId, submission.Id);
    }

    public async Task<SubmissionResponse> UploadAsync(int userId, Guid id, string fileName, byte[] content)
    {
        var contentType = DocumentValidator.Validate(fileName, content);
        var user = await GetUserAsync(userId);
        var submission = await LoadAsync(id, user);
        submission.UploadDocument(user, fileName, contentType, content, DateTime.UtcNow);
        await db.SaveChangesAsync();
        return await GetAsync(userId, id);
    }

    public async Task<SubmissionResponse> SubmitAsync(int userId, Guid id, int reviewerId)
    {
        var user = await GetUserAsync(userId);
        var submission = await LoadAsync(id, user);
        var reviewer = await db.Users.FindAsync(reviewerId)
            ?? throw new InvalidInputException("The reviewer is not eligible.");
        submission.SubmitDecision(user, reviewer, DateTime.UtcNow);
        await db.SaveChangesAsync();
        return await GetAsync(userId, id);
    }

    public async Task<SubmissionResponse> ApproveAsync(int userId, Guid id, int snapshotNumber, string? comment)
    {
        var user = await GetUserAsync(userId);
        var submission = await LoadAsync(id, user);
        submission.Approve(user, snapshotNumber, comment, DateTime.UtcNow);
        await db.SaveChangesAsync();
        return await GetAsync(userId, id);
    }

    public async Task<SubmissionResponse> ReturnAsync(int userId, Guid id, int snapshotNumber, string comment)
    {
        var user = await GetUserAsync(userId);
        var submission = await LoadAsync(id, user);
        submission.Return(user, snapshotNumber, comment, DateTime.UtcNow);
        await db.SaveChangesAsync();
        return await GetAsync(userId, id);
    }

    public async Task<SubmissionResponse> CompleteAsync(int userId, Guid id, int recipientId)
    {
        var user = await GetUserAsync(userId);
        var submission = await LoadAsync(id, user);
        var recipient = await db.Recipients.FindAsync(recipientId)
            ?? throw new InvalidInputException("The recipient is not eligible.");
        submission.CompleteDistribution(user, recipient, DateTime.UtcNow);
        await db.SaveChangesAsync();
        return await GetAsync(userId, id);
    }

    // ---- Reads: select only the needed columns ----

    public async Task<List<SubmissionResponse>> ListAsync(int userId)
    {
        var user = await GetUserAsync(userId);
        return await db.Submissions
            .Where(s => s.CountryCode == user.CountryCode)
            .OrderBy(s => s.Title)
            .Select(ToResponse)
            .ToListAsync();
    }

    public async Task<SubmissionResponse> GetAsync(int userId, Guid id)
    {
        var user = await GetUserAsync(userId);
        return await Visible(id, user).Select(ToResponse).SingleOrDefaultAsync()
            ?? throw NotFound();
    }

    public async Task<FileDownload> GetDraftAsync(int userId, Guid id)
    {
        var user = await GetUserAsync(userId);
        var draft = await Visible(id, user).Select(s => s.Draft).SingleOrDefaultAsync()
            ?? throw NotFound();
        return new FileDownload(draft.FileName, draft.ContentType, draft.Content);
    }

    public async Task<List<SnapshotResponse>> ListSnapshotsAsync(int userId, Guid id)
    {
        await RequireVisibleAsync(userId, id);
        return await db.Snapshots
            .Where(x => x.SubmissionId == id)
            .OrderBy(x => x.Number)
            .Select(x => new SnapshotResponse(x.Number, x.FileName, x.ContentType, x.Sha256,
                x.ReviewerId, x.SubmittedById, x.SubmittedAt))
            .ToListAsync();
    }

    public async Task<FileDownload> GetSnapshotAsync(int userId, Guid id, int number)
    {
        await RequireVisibleAsync(userId, id);
        return await db.Snapshots
            .Where(x => x.SubmissionId == id && x.Number == number)
            .Select(x => new FileDownload(x.FileName, x.ContentType, x.Content))
            .SingleOrDefaultAsync() ?? throw NotFound();
    }

    public async Task<List<AuditResponse>> ListAuditAsync(int userId, Guid id)
    {
        await RequireVisibleAsync(userId, id);
        return await db.AuditEvents
            .Where(a => a.SubmissionId == id)
            .OrderBy(a => a.Id)
            .Select(a => new AuditResponse(a.Id, a.Action, a.ActorId,
                a.Snapshot == null ? null : a.Snapshot.Number, a.Comment, a.OccurredAt))
            .ToListAsync();
    }

    public async Task<List<NamedItem>> ListReviewersAsync(int userId)
    {
        var user = await GetUserAsync(userId);
        return await db.Users
            .Where(u => u.Role == UserRole.Reviewer && u.CountryCode == user.CountryCode)
            .OrderBy(u => u.Name)
            .Select(u => new NamedItem(u.Id, u.Name))
            .ToListAsync();
    }

    public async Task<List<NamedItem>> ListRecipientsAsync(int userId)
    {
        var user = await GetUserAsync(userId);
        return await db.Recipients
            .Where(r => r.CountryCode == user.CountryCode)
            .OrderBy(r => r.Name)
            .Select(r => new NamedItem(r.Id, r.Name))
            .ToListAsync();
    }

    // ---- Helpers ----

    // Country scoping: another country's submission looks like it doesn't exist.
    private IQueryable<Submission> Visible(Guid id, User user) =>
        db.Submissions.Where(s => s.Id == id && s.CountryCode == user.CountryCode);

    private async Task RequireVisibleAsync(int userId, Guid id)
    {
        var user = await GetUserAsync(userId);
        if (!await Visible(id, user).AnyAsync())
            throw NotFound();
    }

    // The domain rules need these related objects, so load them together.
    private async Task<Submission> LoadAsync(Guid id, User user) =>
        await Visible(id, user)
            .Include(s => s.Decision).ThenInclude(d => d.CurrentSnapshot)
            .Include(s => s.Decision).ThenInclude(d => d.ApprovedSnapshot)
            .Include(s => s.Distribution)
            .Include(s => s.Draft)
            .SingleOrDefaultAsync() ?? throw NotFound();

    private async Task<User> GetUserAsync(int id) =>
        await db.Users.FindAsync(id) ?? throw new ForbiddenException("Unknown user.");

    private static NotFoundException NotFound() => new("The requested item was not found.");

    private static readonly Expression<Func<Submission, SubmissionResponse>> ToResponse = s =>
        new SubmissionResponse(s.Id, s.Title, s.CountryCode, s.CreatedById,
            s.Decision.Status, s.Decision.AssignedReviewerId,
            s.Decision.CurrentSnapshot == null ? null : s.Decision.CurrentSnapshot.Number,
            s.Decision.ApprovedSnapshot == null ? null : s.Decision.ApprovedSnapshot.Number,
            s.Distribution.Status, s.Distribution.RecipientId,
            s.Distribution.CompletedById, s.Distribution.CompletedAt);
}