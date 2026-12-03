namespace CountrySubmissions.Api.Domain;

public class InvalidInputException(string message) : Exception(message);      // 400
