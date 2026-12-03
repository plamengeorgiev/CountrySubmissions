# Country Document Submission Service

ASP.NET Core API for a fixed two-step workflow: **Country decision**, then **Country distribution**.
All data is fictional.

Stack: .NET 10 LTS, ASP.NET Core controllers, EF Core, SQLite, xUnit.

## Run

Requires the .NET 10 SDK. No database installation is needed.

```powershell
dotnet dev-certs https --trust
dotnet run --project CountrySubmissions.Api --launch-profile https
```

The API runs at https://localhost:7089. The SQLite database is created and seeded at startup.
To reset it, stop the app and delete `CountrySubmissions.Api/submissions.db`.
Interactive API page: https://localhost:7089/scalar. Enter a user ID in its authentication section.
The raw OpenAPI document is at `/openapi/v1.json`. The root URL `/` has no page and returns 401.

## Test

```powershell
dotnet test
```

## Users

Send the header `X-User-Id` with every request.

| ID | Name | Role | Country |
|---|---|---|---|
| 1, 2 | Ana, Alex | Editor | AA |
| 3, 4 | Ben, Cara | Reviewer | AA |
| 5, 6 | Dina, Dan | Editor | BB |
| 7, 8 | Eli, Eva | Reviewer | BB |

Recipients: 1-2 belong to AA, 3-4 to BB.

## API

All routes start with `/api`.

| Endpoint | Who |
|---|---|
| `POST /submissions` | Editor |
| `GET /submissions`, `GET /submissions/{id}` | Same country |
| `PUT /submissions/{id}/document` (multipart field `file`) | Editor |
| `GET /submissions/{id}/document` | Editor |
| `POST /submissions/{id}/decision/submit` | Editor |
| `POST /submissions/{id}/decision/approve` | Assigned Reviewer |
| `POST /submissions/{id}/decision/return` | Assigned Reviewer |
| `POST /submissions/{id}/distribution/complete` | Editor |
| `GET /submissions/{id}/snapshots` | Same country |
| `GET /submissions/{id}/snapshots/{number}/content` | Same country |
| `GET /submissions/{id}/audit` | Same country |
| `GET /reviewers`, `GET /recipients` | Editor |
| `GET /me` | Any user |

Errors: 400 invalid input, 401 no valid user, 403 not allowed, 404 missing or in another country,
409 wrong state or concurrent change.

## Workflow

```text
Decision:      Draft -> InReview -> Approved
                        |     ^
                        v     |
                       Returned
Distribution:  Pending -> Completed   (only after approval)
```

## Design decisions and trade-offs

- **Rules in the domain.** `Submission` enforces role, country, assignment and state. Services
  coordinate loading and saving; controllers handle HTTP.
- **Immutable history.** Each submission copies the document bytes into a numbered snapshot with a
  SHA-256 hash. The approved step references the approved snapshot. `AppDbContext` rejects tracked 
  updates and deletes of snapshots and audit events, and foreign keys
  prevent deleting a submission that has history. Raw SQL and bulk operations can still change
  history rows directly; production would add database permissions or write-once storage.
- **Atomic audit.** A workflow change and its audit event are saved in one transaction. Successful
  actions are audited; denied attempts and reads are not.
- **Concurrency.** A version token lets only one of two simultaneous changes succeed. Reviewers also
  send the snapshot number, so they cannot approve a version they have not seen.
- **Country scoping.** Other countries' submissions return 404, so their existence is not revealed.
- **Simplified authentication.** `X-User-Id` is not secure: anyone can claim any ID. The app refuses
  to start outside Development and Testing. Production would use OIDC/JWT.
- **Files in the database.** Keeps files and workflow state in one transaction with no setup. At
  scale I would use blob storage.
- **One API project.** Folders give enough separation for one workflow.

## Assumptions

- A user has one role and one country. Any Editor in the country may act on its submissions.
- Any Reviewer in the country is eligible, and a different one may be chosen on resubmission.
- Same-country users can read submission details, snapshots and audit history. Only Editors can
  download the current draft file.
- An unchanged document may be resubmitted. Returning requires a comment.
- Selecting a recipient in the same country completes distribution. Nothing is sent.

## Limitations

- Uploads are limited to 10 MB PDF/DOCX files, checked by extension and leading bytes. There is no
  malware scan or full validation of file contents.
- Lists are not paginated, and workflow actions load document bytes.
- A submission stays in review if its assigned Reviewer becomes unavailable. I kept to the required
  approve/return actions; a next step would be an audited recall by an Editor, followed by resubmission.
- Editors in a country share one draft, and a later upload replaces an earlier one. Overlapping saves
  are rejected, but an Editor can submit a draft changed since they last viewed it. Requiring clients 
  to send back the version they last saw (`ETag`/`If-Match`) would prevent this.
- Audit events do not repeat the Reviewer (stored on the snapshot) or recipient (stored on the
  submission), and they do not record file details for replaced drafts.