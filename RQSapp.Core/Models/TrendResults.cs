using RQSapp.Core.Models;
using RQSapp.Core.Studies;
using RQSapp.Core.Records;

namespace RQSapp.Core.Models
{
    public class TrendPoint
    {
        public DateTime Date { get; set; }

        public double Value { get; set; }
    }

    public class TrendResult
    {
        // Model
        public double Alpha { get; set; }

        public double Beta { get; set; }

        public double RSquared { get; set; }

        // Variances
        public double ResidualVariance { get; set; }

        public double Sigma2 { get; set; }

        public double VarAlpha { get; set; }

        public double VarBeta { get; set; }

        public double CovAlphaBeta { get; set; }

        public int EffectiveSampleSize { get; set; }

        // Prediction
        public double PredictedValue { get; set; }

        public double PredictedVariance { get; set; }

        public double PredictionLower { get; set; }

        public double PredictionUpper { get; set; }

        // Additional metrics
        public double SlopeSensitivity { get; set; }

        // Plotting support
        public DateTime BaseDate { get; set; }

        public DateTime PredictionDate { get; set; }

        public TrendPoint? PredictionPoint { get; set; }

        public List<TrendPoint> RawSeries { get; set; } = new();

        public List<TrendPoint> FittedLine { get; set; } = new();

        public List<Recommendation> Recommendations { get; set; } = new();

        public List<TrendPoint> UpperPredictionBand { get; set; } = new();

        public List<TrendPoint> LowerPredictionBand { get; set; } = new();
    }

    public class ProcessTrendResult
    {
        public double? USL { get; set; }

        public double? LSL { get; set; }

        public double? Target { get; set; }

        // Sub-trend linear models
        public TrendResult MeanTrend { get; set; } = new();

        public TrendResult StDevTrend { get; set; } = new();

        // Historical Capability Series
        public List<TrendPoint> RawPpSeries { get; set; } = new();

        public List<TrendPoint> RawPpkSeries { get; set; } = new();

        public List<TrendPoint> FittedPpLine { get; set; } = new();

        public List<TrendPoint> FittedPpkLine { get; set; } = new();

        // Process Behavior Chart Series (SPC)
        public List<TrendPoint> ProcessMeanSeries { get; set; } = new();

        public List<TrendPoint> UpperProcessBehaviorSeries { get; set; } = new(); // Mean + 3*StDev

        public List<TrendPoint> LowerProcessBehaviorSeries { get; set; } = new(); // Mean - 3*StDev

        // Predictions at PredictionDate
        public double PredictedMean { get; set; }

        public double PredictedStDev { get; set; }

        public double? PredictedPp { get; set; }

        public double? PredictedPpk { get; set; }

        public double PredictedPpkVariance { get; set; }

        public double? PredictedPpkLower { get; set; }

        public double? PredictedPpkUpper { get; set; }

        // Prediction Horizon Bands
        public List<TrendPoint> UpperPpkPredictionBand { get; set; } = new();

        public List<TrendPoint> LowerPpkPredictionBand { get; set; } = new();
    }
}