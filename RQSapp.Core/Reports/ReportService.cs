using RQSapp.Core.Reports;
using RQSapp.Core.Studies;
using RQSapp.Reports.Builders;

namespace RQSapp.Reports
{
    public class ReportService
    {
        public ReportModel GenerateReport(IStudy study, Func<string, string> getString)
        {
            ArgumentNullException.ThrowIfNull(getString);
            return study switch
            {
                BasicStatisticsStudy bs => new BasicStatisticsReportBuilder().Build(bs, getString),
                CapabilityStudy cs => new CapabilityReportBuilder().Build(cs, getString),
                RQSStudy rqs => new RQSReportBuilder().Build(rqs, getString),
                TrendStudy tr => new TrendReportBuilder().Build(tr, getString),
                SuiteStudy su => new SuiteReportBuilder().Build(su, getString),
                GageRrStudy rr => new GageRRReportBuilder().Build(rr, getString),

                _ => throw new Exception("Unsupported study type")
            };
        }
    }
}