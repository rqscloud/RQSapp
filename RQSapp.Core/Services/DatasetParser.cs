using RQSapp.Core.Datasets;

namespace RQSapp.Core.Services
{
    public class DatasetParser
    {
        public Dataset Parse(string input)
        {
            Dataset dataset = new Dataset();

            string[] tokens = input.Split(
                new[] { ',', '\n', '\r', '\t', ' ' },
                StringSplitOptions.RemoveEmptyEntries);

            int index = 1;

            foreach (string token in tokens)
            {
                dataset.Points.Add(new DatasetPoint
                {
                    Index = index++,
                    Value = double.Parse(token.Trim())
                });
            }

            return dataset;
        }
    }
}