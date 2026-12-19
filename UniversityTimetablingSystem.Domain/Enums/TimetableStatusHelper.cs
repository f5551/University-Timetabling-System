using System.Linq;

namespace UniversityTimetablingSystem.Domain.Enums;

public static class TimetableStatusHelper
{
    public static readonly TimetableStatus[] ResourceHoldingStatuses = new[]
    {
        TimetableStatus.Generated,
        TimetableStatus.SubmittedForApproval,
        TimetableStatus.UnderReview,
        TimetableStatus.NeedsRevision,
        TimetableStatus.Approved,
        TimetableStatus.Published
    };

    public static bool IsResourceHolding(this TimetableStatus status)
    {
        return ResourceHoldingStatuses.Contains(status);
    }
}
