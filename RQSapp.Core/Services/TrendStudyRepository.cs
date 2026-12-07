using RQSapp.Core.Studies;

public static class TrendStudyRepository
{
    public static List<CapabilityStudy>
        CapabilityStudies
    { get; } = new();

    public static List<RQSStudy>
        RQSStudies
    { get; } = new();
}