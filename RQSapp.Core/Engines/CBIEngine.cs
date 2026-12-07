using RQSapp.Core.Models;

namespace RQSapp.Core
{
    public class CBIEngine
    {
        public RQSResult Analyze(
            IEnumerable<double> data,
            IEnumerable<double> referenceData,
            IEnumerable<double> quantileLevels,
            double gamma,
            IEnumerable<double>? quantileWeights = null)
        {
            var result = new RQSResult();

            double[] values =
                data.ToArray();

            double[] reference =
                referenceData.ToArray();

            double[] quantiles = 
                quantileLevels.ToArray();


            if (values.Length == 0 ||
                reference.Length == 0)
            {
                return result;
            }

            Array.Sort(values);
            Array.Sort(reference);

            double referenceMedian =
    Quantile(reference, 0.50);

            double sampleMedian =
                Quantile(values, 0.50);

            result.MedianShift =
                sampleMedian - referenceMedian;

            List<double> weights;

            if (quantileWeights is null)
            {
                weights = new();

                foreach (double p in quantiles)
                {
                    weights.Add(
                        p * (1.0 - p));
                }
            }
            else
            {
                weights =
                    quantileWeights.ToList();

                if (weights.Count != quantiles.Length)
                {
                    throw new ArgumentException(
                        "Weight vector length must match quantile levels length.");
                }
            }

            double weightSum = weights.Sum();

            if (weightSum <= 0)
            {
                throw new ArgumentException(
                    "Weight sum must be greater than zero.");
            }

            for (int i = 0; i < weights.Count; i++)
            {
                weights[i] /= weightSum;
            }

            result.QuantileWeights = new List<double>(weights);

            double scaleReference = 0.0;

            for (int i = 0; i < quantiles.Length; i++)
            {
                double p =
                    quantiles[i];

                double qLow =
                    Quantile(reference, p);

                double qHigh =
                    Quantile(reference, 1.0 - p);

                scaleReference +=
                    weights[i] *
                    Math.Abs(qHigh - qLow);
            }

            double maxError = double.MinValue;
            double maxErrorLevel = 0;

            if (scaleReference <= 0.0)
            {
                scaleReference = 1e-5;
            }

            double delta = 0.0;

            for (int i = 0; i < quantiles.Length; i++)
            {
                double p =
                    quantiles[i];

                double qReference =
                    Quantile(reference, p);

                double qData =
                    Quantile(values, p);

                result.QuantileLevels.Add(p);

                result.QuantilesReference.Add(qReference);

                result.QuantilesData.Add(qData);

                double deltaK =
                    Math.Abs(qData - qReference)
                    / scaleReference;

                double error =
                 Math.Abs(qData - qReference);

                if (error > maxError)
                {
                    maxError = error;
                    maxErrorLevel = p;
                }

                double contribution =
                    weights[i] * deltaK;

                result.QuantileContributions.Add(
                    contribution);

                delta += contribution;
            }

            double largestContribution =
                result.QuantileContributions.Max();

            int largestIndex =
                result.QuantileContributions
                .IndexOf(largestContribution);

            result.LargestContribution =
                largestContribution;

            result.LargestContributionLevel =
                result.QuantileLevels[largestIndex];

            if (delta > 0)
            {
                result.LargestContributionPercentage =
                    100.0 * largestContribution / delta;
            }
            else
            {
                result.LargestContributionPercentage = 0;
            }

            result.DataSizeComparison =
                values.Length;

            result.DataSizeReference =
                reference.Length;

            result.Delta = delta;

            result.MaximumQuantileError =
                maxError;

            result.MaximumQuantileLevel =
                maxErrorLevel;

            result.CBIValue =
                delta;

            result.RQSValue = 
                Math.Exp(-(gamma) * delta);

            result.ScaleReference =
                scaleReference;


            return result;
        }

        private static double Quantile(
            IReadOnlyList<double> sortedData,
            double probability)
        {
            if (sortedData.Count == 0)
            {
                return 0.0;
            }

            double position =
                probability *
                (sortedData.Count - 1);

            int index =
                (int)Math.Floor(position);

            double fraction =
                position - index;

            if (index + 1 < sortedData.Count)
            {
                return sortedData[index] *
                       (1.0 - fraction)
                     + sortedData[index + 1] *
                       fraction;
            }

            return sortedData[index];
        }

    }
}