namespace CountrySubmissions.Api.Domain;

public class NotFoundException(string message) : Exception(message);   // 404