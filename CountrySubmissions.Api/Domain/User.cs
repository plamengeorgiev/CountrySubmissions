namespace CountrySubmissions.Api.Domain;

public class User
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public UserRole Role { get; set; }
    public required string CountryCode { get; set; }
}
