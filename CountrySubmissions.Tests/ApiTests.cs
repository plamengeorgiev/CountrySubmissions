using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CountrySubmissions.Api.Contracts;
using CountrySubmissions.Api.Data;
using CountrySubmissions.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CountrySubmissions.Tests;

public class ApiTests : IDisposable
{
    private const int Ana = 1, Alex = 2, Ben = 3, Cara = 4, Dina = 5, Eli = 7;
    private static readonly byte[] V1 = Encoding.ASCII.GetBytes("%PDF-1.4 one");
    private static readonly byte[] V2 = Encoding.ASCII.GetBytes("%PDF-1.4 two");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public ApiTests() => _client = _factory.CreateClient();
    public void Dispose() => _factory.Dispose();

    // ---- Workflow and history ----

    [Fact]
    public async Task Full_workflow_completes_with_ordered_audit()
    {
        var id = await CreateInReview();
        await Ok(Post(Ben, $"{id}/decision/approve", new { snapshotNumber = 1, comment = "Good" }));
        await Ok(Post(Ana, $"{id}/distribution/complete", new { recipientId = 1 }));

        var s = await Read<SubmissionResponse>(Ana, $"{id}");
        Assert.Equal(DecisionStatus.Approved, s.DecisionStatus);
        Assert.Equal(1, s.ApprovedSnapshotNumber);
        Assert.Equal(DistributionStatus.Completed, s.DistributionStatus);
        Assert.Equal(1, s.RecipientId);

        var audit = await Read<List<AuditResponse>>(Ana, $"{id}/audit");
        Assert.Equal(
            new[]
            {
                AuditAction.Created, AuditAction.DocumentUploaded, AuditAction.DecisionSubmitted,
                AuditAction.DecisionApproved, AuditAction.DistributionCompleted
            },
            audit.Select(a => a.Action));
        Assert.Equal(new[] { Ana, Ana, Ana, Ben, Ana }, audit.Select(a => a.ActorId));
        Assert.Equal("Good", audit[3].Comment);
        Assert.Equal(1, audit[3].SnapshotNumber);
    }

    [Fact]
    public async Task Return_and_resubmit_preserves_the_first_document()
    {
        var id = await CreateInReview();
        await Ok(Post(Ben, $"{id}/decision/return", new { snapshotNumber = 1, comment = "Budget missing" }));
        await Ok(Upload(Ana, id, "v2.pdf", V2));

        // Replacing the draft must not alter the existing snapshot.
        Assert.Equal(V1, await Download(Ana, $"{id}/snapshots/1/content"));

        await Ok(Post(Ana, $"{id}/decision/submit", new { reviewerId = Ben }));
        await Ok(Post(Ben, $"{id}/decision/approve", new { snapshotNumber = 2 }));

        Assert.Equal(V1, await Download(Ana, $"{id}/snapshots/1/content"));
        Assert.Equal(V2, await Download(Ana, $"{id}/snapshots/2/content"));
        Assert.Equal(2, (await Read<SubmissionResponse>(Ana, $"{id}")).ApprovedSnapshotNumber);
    }

    [Fact]
    public async Task History_cannot_be_modified_or_deleted()
    {
        var id = await CreateInReview();
        foreach (var state in new[] { EntityState.Modified, EntityState.Deleted })
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Entry(await db.Snapshots.SingleAsync(x => x.SubmissionId == id)).State = state;
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());

            using var scope2 = _factory.Services.CreateScope();
            var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
            db2.Entry(await db2.AuditEvents.FirstAsync(x => x.SubmissionId == id)).State = state;
            await Assert.ThrowsAsync<InvalidOperationException>(() => db2.SaveChangesAsync());
        }
    }

    // ---- Authorization ----

    [Fact]
    public async Task Request_without_a_user_is_unauthorized()
    {
        var response = await _client.GetAsync("/api/submissions");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_roles_are_forbidden()
    {
        var id = await CreateInReview();
        await Expect(HttpStatusCode.Forbidden, Post(Ben, "", new { title = "Nope" }));
        await Expect(HttpStatusCode.Forbidden, Upload(Ben, id, "v2.pdf", V2));
        await Expect(HttpStatusCode.Forbidden, Post(Ben, $"{id}/decision/submit", new { reviewerId = Ben }));
        await Expect(HttpStatusCode.Forbidden, Post(Ana, $"{id}/decision/approve", new { snapshotNumber = 1 }));
        await Expect(HttpStatusCode.Forbidden,
            Post(Ana, $"{id}/decision/return", new { snapshotNumber = 1, comment = "No" }));
        await Expect(HttpStatusCode.Forbidden, Post(Ben, $"{id}/distribution/complete", new { recipientId = 1 }));
    }

    [Fact]
    public async Task Unassigned_reviewer_cannot_approve_or_return()
    {
        var id = await CreateInReview();
        await Expect(HttpStatusCode.Forbidden, Post(Cara, $"{id}/decision/approve", new { snapshotNumber = 1 }));
        await Expect(HttpStatusCode.Forbidden,
            Post(Cara, $"{id}/decision/return", new { snapshotNumber = 1, comment = "No" }));
    }

    [Fact]
    public async Task Another_country_cannot_see_or_change_a_submission()
    {
        var id = await CreateInReview();

        foreach (var path in new[] { "", "/document", "/snapshots", "/snapshots/1/content", "/audit" })
            await Expect(HttpStatusCode.NotFound, Send(Dina, HttpMethod.Get, $"{id}{path}"));

        await Expect(HttpStatusCode.NotFound, Upload(Dina, id, "v2.pdf", V2));
        await Expect(HttpStatusCode.NotFound, Post(Dina, $"{id}/decision/submit", new { reviewerId = Eli }));
        await Expect(HttpStatusCode.NotFound, Post(Eli, $"{id}/decision/approve", new { snapshotNumber = 1 }));
        await Expect(HttpStatusCode.NotFound,
            Post(Eli, $"{id}/decision/return", new { snapshotNumber = 1, comment = "No" }));
        await Expect(HttpStatusCode.NotFound, Post(Dina, $"{id}/distribution/complete", new { recipientId = 3 }));

        Assert.Empty(await Read<List<SubmissionResponse>>(Dina, ""));
    }

    [Fact]
    public async Task Reviewer_moved_to_another_country_can_no_longer_decide()
    {
        var id = await CreateInReview();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Users.SingleAsync(u => u.Id == Ben)).CountryCode = "BB";
            await db.SaveChangesAsync();
        }
        await Expect(HttpStatusCode.NotFound, Post(Ben, $"{id}/decision/approve", new { snapshotNumber = 1 }));
    }

    [Theory]
    [InlineData(Eli)]    // reviewer from another country
    [InlineData(Alex)]   // editor from the same country
    public async Task Ineligible_reviewer_is_rejected(int reviewerId)
    {
        var id = await CreateWithDocument();
        await Expect(HttpStatusCode.BadRequest, Post(Ana, $"{id}/decision/submit", new { reviewerId }));
    }

    [Fact]
    public async Task Recipient_from_another_country_is_rejected()
    {
        var id = await CreateInReview();
        await Ok(Post(Ben, $"{id}/decision/approve", new { snapshotNumber = 1 }));
        await Expect(HttpStatusCode.BadRequest, Post(Ana, $"{id}/distribution/complete", new { recipientId = 3 }));
    }

    // ---- State and concurrency ----

    [Fact]
    public async Task Wrong_state_is_a_conflict_and_is_not_audited()
    {
        var id = await CreateInReview();
        var before = (await Read<List<AuditResponse>>(Ana, $"{id}/audit")).Count;

        await Expect(HttpStatusCode.Conflict, Upload(Ana, id, "v2.pdf", V2));
        await Expect(HttpStatusCode.Conflict, Post(Ana, $"{id}/decision/submit", new { reviewerId = Ben }));
        await Expect(HttpStatusCode.Conflict, Post(Ana, $"{id}/distribution/complete", new { recipientId = 1 }));

        Assert.Equal(before, (await Read<List<AuditResponse>>(Ana, $"{id}/audit")).Count);
    }

    [Fact]
    public async Task Approving_an_old_snapshot_is_a_conflict()
    {
        var id = await CreateInReview();
        await Ok(Post(Ben, $"{id}/decision/return", new { snapshotNumber = 1, comment = "Revise" }));
        await Ok(Post(Ana, $"{id}/decision/submit", new { reviewerId = Ben }));
        await Expect(HttpStatusCode.Conflict, Post(Ben, $"{id}/decision/approve", new { snapshotNumber = 1 }));
    }

    [Fact]
    public async Task Only_one_of_two_simultaneous_decisions_is_saved()
    {
        var id = await CreateInReview();
        using var scope1 = _factory.Services.CreateScope();
        using var scope2 = _factory.Services.CreateScope();
        var db1 = scope1.ServiceProvider.GetRequiredService<AppDbContext>();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();

        // Both load the same version before either one saves.
        var first = await LoadForDecision(db1, id);
        var second = await LoadForDecision(db2, id);
        first.Approve(await db1.Users.SingleAsync(u => u.Id == Ben), 1, null, DateTime.UtcNow);
        second.Return(await db2.Users.SingleAsync(u => u.Id == Ben), 1, "No", DateTime.UtcNow);

        await db1.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db2.SaveChangesAsync());

        Assert.Equal(DecisionStatus.Approved, (await Read<SubmissionResponse>(Ana, $"{id}")).DecisionStatus);
        Assert.DoesNotContain(await Read<List<AuditResponse>>(Ana, $"{id}/audit"),
            a => a.Action == AuditAction.DecisionReturned);
    }

    // ---- Uploads ----

    [Theory]
    [InlineData("notes.txt", "hello")]
    [InlineData("empty.pdf", "")]
    [InlineData("fake.pdf", "not really a pdf")]
    public async Task Invalid_upload_is_rejected(string fileName, string content)
    {
        var id = await Create();
        await Expect(HttpStatusCode.BadRequest, Upload(Ana, id, fileName, Encoding.ASCII.GetBytes(content)));
    }

    [Fact]
    public async Task Oversized_upload_is_rejected()
    {
        var id = await Create();
        var content = new byte[10 * 1024 * 1024 + 1];
        V1.CopyTo(content, 0);
        await Expect(HttpStatusCode.BadRequest, Upload(Ana, id, "big.pdf", content));
    }

    [Fact]
    public async Task Submission_with_history_cannot_be_deleted()
    {
        var id = await CreateInReview();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // Only the submission is loaded, so the database must protect its history.
            db.Remove(await db.Submissions.SingleAsync(s => s.Id == id));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        Assert.Single(await Read<List<SnapshotResponse>>(Ana, $"{id}/snapshots"));
        Assert.Equal(3, (await Read<List<AuditResponse>>(Ana, $"{id}/audit")).Count);
    }

    // ---- Helpers ----

    private async Task<Guid> Create()
    {
        var response = await Post(Ana, "", new { title = "Vaccination plan" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SubmissionResponse>(Json))!.Id;
    }

    private async Task<Guid> CreateWithDocument()
    {
        var id = await Create();
        await Ok(Upload(Ana, id, "v1.pdf", V1));
        return id;
    }

    private async Task<Guid> CreateInReview()
    {
        var id = await CreateWithDocument();
        await Ok(Post(Ana, $"{id}/decision/submit", new { reviewerId = Ben }));
        return id;
    }

    private static Task<Submission> LoadForDecision(AppDbContext db, Guid id) =>
        db.Submissions
            .Include(s => s.Decision).ThenInclude(d => d.CurrentSnapshot)
            .SingleAsync(s => s.Id == id);

    private Task<HttpResponseMessage> Send(int userId, HttpMethod method, string path, HttpContent? content = null)
    {
        var url = path == "" ? "/api/submissions" : $"/api/submissions/{path}";
        var request = new HttpRequestMessage(method, url) { Content = content };
        request.Headers.Add("X-User-Id", userId.ToString());
        return _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> Post(int userId, string path, object body) =>
        Send(userId, HttpMethod.Post, path, JsonContent.Create(body));

    private Task<HttpResponseMessage> Upload(int userId, Guid id, string fileName, byte[] content)
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", fileName } };
        return Send(userId, HttpMethod.Put, $"{id}/document", form);
    }

    private async Task<T> Read<T>(int userId, string path)
    {
        var response = await Send(userId, HttpMethod.Get, path);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private async Task<byte[]> Download(int userId, string path)
    {
        var response = await Send(userId, HttpMethod.Get, path);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync();
    }

    private static Task Ok(Task<HttpResponseMessage> request) => Expect(HttpStatusCode.OK, request);

    private static async Task Expect(HttpStatusCode expected, Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.Equal(expected, response.StatusCode);
    }
}