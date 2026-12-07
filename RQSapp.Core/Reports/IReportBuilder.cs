using RQSapp.Core.Studies;
using RQSapp.Reports;

namespace RQSapp.Reports.Builders
{
    public interface IReportBuilder
    {
        ReportModel Build(IStudy study, Func<string, string> getString);
    }

}