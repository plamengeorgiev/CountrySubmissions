namespace CountrySubmissions.Api.Domain
{
    public enum AuditAction
    {
        Created,
        DocumentUploaded,
        DecisionSubmitted,
        DecisionApproved,
        DecisionReturned,
        DistributionCompleted
    }
}
