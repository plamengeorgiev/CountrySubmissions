namespace CountrySubmissions.Api.Domain;

public class ForbiddenException(string message) : Exception(message);         // 403
