using CountrySubmissions.Api.Domain;

namespace CountrySubmissions.Api.Services;

public static class DocumentValidator
{
    public const int MaxBytes = 10 * 1024 * 1024;

    // Returns the content type. The client's own claim is not trusted.
    public static string Validate(string fileName, byte[] content)
    {
        if (content.Length == 0)
            throw new InvalidInputException("The file is empty.");
        if (content.Length > MaxBytes)
            throw new InvalidInputException("The file is larger than 10 MB.");

        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        if (extension == ".pdf" && content.AsSpan().StartsWith("%PDF-"u8))
            return "application/pdf";
        if (extension == ".docx" && content.AsSpan().StartsWith("PK\u0003\u0004"u8))
            return "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

        throw new InvalidInputException("Only valid PDF and DOCX files are allowed.");
    }
}