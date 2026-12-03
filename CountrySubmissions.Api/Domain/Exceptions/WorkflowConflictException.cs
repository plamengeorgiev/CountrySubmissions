namespace CountrySubmissions.Api.Domain;
public class WorkflowConflictException(string message) : Exception(message);  // 409