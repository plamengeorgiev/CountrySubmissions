namespace CountrySubmissions.Api.Domain;

public class DraftDocument   // editable
{
    public int Id { get; set; }
    public Guid SubmissionId { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public required byte[] Content { get; set; }
}
