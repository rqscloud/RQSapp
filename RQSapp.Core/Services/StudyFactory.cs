namespace RQSapp.Core.Studies
{
    public static class StudyFactory
    {
        public static IStudy CreateStudy(
            StudyType studyType)
        {
            return studyType switch
            {
                StudyType.BasicStatistics =>
                    new BasicStatisticsStudy
                    {
                        StudyName = "Untitled Study"
                    },

                StudyType.Capability =>
                    new CapabilityStudy
                    {
                        StudyName = "Untitled Study"
                    },

                StudyType.RQS =>
                    new RQSStudy
                    {
                        StudyName = "Untitled Study"
                    },

                StudyType.Trend =>
                    new TrendStudy
                    {
                        StudyName = "Untitled Study"
                    },

                _ => throw new NotSupportedException(
                    $"Study type {studyType} is not supported.")
            };
        }
    }
}