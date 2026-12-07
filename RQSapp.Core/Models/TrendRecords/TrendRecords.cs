namespace RQSapp.Core.Records
{
    public class ProcessRecord
    {
        public string StudyName { get; set; } = "";

        public DateTime Date { get; set; }

        public double Mean { get; set; }

        public double StDev { get; set; }

        public int SampleSize { get; set; }
    }

    public class RQSRecord
    {
        public string StudyName { get; set; } = "";

        public DateTime Date { get; set; }

        public double RQS { get; set; }
    }
}