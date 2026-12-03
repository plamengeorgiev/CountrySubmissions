namespace CountrySubmissions.Api.Domain;

public class Recipient
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string CountryCode { get; set; }
}