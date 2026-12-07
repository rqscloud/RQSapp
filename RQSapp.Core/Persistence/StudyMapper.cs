using Microsoft.Data.Sqlite;
using RQSapp.Core.Datasets;
using RQSapp.Core.Models;
using RQSapp.Core.Records;
using RQSapp.Core.Studies;
using RQSapp.Reports;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RQSapp.Persistence;

public static class StudyMapper
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static StudyRecord ToRecord(IStudy study)
    {
        string operationalName = !string.IsNullOrWhiteSpace(study.StudyName)
            ? study.StudyName.Trim()
            : (study.Metadata?.StudyName ?? "Untitled Study");

        if (study.Metadata != null)
        {
            study.Metadata.StudyName = operationalName;
        }

        return new StudyRecord
        {
            Id = study.Id,
            StudyType = study.StudyType,
            StudyName = operationalName,
            CreatedAt = study.CreatedAt,
            LastModifiedAt = DateTime.Now,
            Version = 1,

            MetadataJson = JsonSerializer.Serialize(study.Metadata, JsonOptions),
            DataJson = JsonSerializer.Serialize(GetData(study), JsonOptions),
            ResultJson = "{}"
        };
    }

    public static IStudy FromRecord(StudyRecord record)
    {
        return record.StudyType switch
        {
            "Capability" => BuildCapabilityStudy(record),
            "BasicStatistics" => BuildBasicStatisticsStudy(record),
            "RQS" => BuildRQSStudy(record),
            "Trend" => BuildTrendStudy(record),
            "Suite" => BuildSuiteStudy(record),
            "Gage R&R" => BuildGageRrStudy(record),
            "Reference" => BuildReferenceData(record),
            "Instrument" => BuildInstrumentData(record),
            "CorrectiveAction" => BuildCorrectiveActionData(record),

            _ => throw new NotSupportedException($"Study type '{record.StudyType}' is not supported.")
        };
    }

    private static CapabilityStudy BuildCapabilityStudy(StudyRecord record)
    {
        var study = JsonSerializer.Deserialize<CapabilityStudy>(record.DataJson, JsonOptions)
            ?? throw new InvalidOperationException("Invalid DataJson for Capability");

        var metadata = JsonSerializer.Deserialize<StudyMetadata>(record.MetadataJson, JsonOptions)
            ?? new StudyMetadata();

        study.Id = record.Id;
        study.StudyName = record.StudyName;
        study.CreatedAt = record.CreatedAt;
        study.Metadata = metadata;

        return study;
    }

    private static BasicStatisticsStudy BuildBasicStatisticsStudy(StudyRecord record)
    {
        var study = JsonSerializer.Deserialize<BasicStatisticsStudy>(record.DataJson, JsonOptions)
            ?? throw new InvalidOperationException("Invalid DataJson");

        var metadata = JsonSerializer.Deserialize<StudyMetadata>(record.MetadataJson, JsonOptions)
            ?? new StudyMetadata();

        study.Id = record.Id;
        study.StudyName = record.StudyName;
        study.CreatedAt = record.CreatedAt;
        study.Metadata = metadata;

        return study;
    }

    private static RQSStudy BuildRQSStudy(StudyRecord record)
    {
        var study = JsonSerializer.Deserialize<RQSStudy>(record.DataJson, JsonOptions)
            ?? throw new InvalidOperationException("Invalid DataJson");

        var metadata = JsonSerializer.Deserialize<StudyMetadata>(record.MetadataJson, JsonOptions)
            ?? new StudyMetadata();

        study.Id = record.Id;
        study.StudyName = record.StudyName;
        study.CreatedAt = record.CreatedAt;
        study.Metadata = metadata;

        return study;
    }

    private static TrendStudy BuildTrendStudy(StudyRecord record)
    {
        var study = JsonSerializer.Deserialize<TrendStudy>(record.DataJson, JsonOptions)
            ?? throw new InvalidOperationException("Invalid DataJson");

        var metadata = JsonSerializer.Deserialize<StudyMetadata>(record.MetadataJson, JsonOptions)
            ?? new StudyMetadata();

        study.Id = record.Id;
        study.StudyName = record.StudyName;
        study.CreatedAt = record.CreatedAt;
        study.Metadata = metadata;

        return study;
    }

    public class DayRecordData
    {
        public ProcessRecord? Process { get; set; }
        public RQSRecord? Rqs { get; set; }
    }

    private static GageRrStudy BuildGageRrStudy(StudyRecord record)
    {
        var study = JsonSerializer.Deserialize<GageRrStudy>(record.DataJson, JsonOptions)
            ?? throw new InvalidOperationException("Invalid DataJson for Gage R&R");

        var metadata = JsonSerializer.Deserialize<StudyMetadata>(record.MetadataJson, JsonOptions)
            ?? new StudyMetadata();

        study.Id = record.Id;
        study.StudyName = record.StudyName;
        study.CreatedAt = record.CreatedAt;
        study.Metadata = metadata;

        return study;
    }

    public static SuiteStudy BuildSuiteStudy(StudyRecord record)
    {
        var suite = new SuiteStudy
        {
            Id = record.Id,
            StudyName = record.StudyName,
            CreatedAt = record.CreatedAt
        };

        var metadata = JsonSerializer.Deserialize<StudyMetadata>(record.MetadataJson, JsonOptions) ?? new StudyMetadata();
        suite.Metadata = metadata;

        using var doc = JsonDocument.Parse(record.DataJson);
        var root = doc.RootElement;

        // SAFE LOOKUPS FOR FLAT CONFIG FLAGS
        suite.IsBasicStatsEnabled = root.TryGetProperty("IsBasicStatsEnabled", out var prop) && prop.GetBoolean();
        suite.IsCapabilityEnabled = root.TryGetProperty("IsCapabilityEnabled", out prop) && prop.GetBoolean();
        suite.IsRqsEnabled = root.TryGetProperty("IsRqsEnabled", out prop) && prop.GetBoolean();
        suite.IsTrendEnabled = root.TryGetProperty("IsTrendEnabled", out prop) && prop.GetBoolean();

        // CAPABILITY CONFIGURATION & PRIMITIVES
        suite.Capability.USL = root.TryGetProperty("USL", out prop) && prop.ValueKind != JsonValueKind.Null ? prop.GetDouble() : null;
        suite.Capability.LSL = root.TryGetProperty("LSL", out prop) && prop.ValueKind != JsonValueKind.Null ? prop.GetDouble() : null;
        suite.Capability.NumSubgroups = root.TryGetProperty("NumSubgroups", out prop) ? prop.GetInt32() : 5;
        suite.Capability.SubgroupSize = root.TryGetProperty("SubgroupSize", out prop) ? prop.GetInt32() : 15;

        if (root.TryGetProperty("WithinMethod", out prop) && Enum.TryParse<WithinStdDevMethod>(prop.GetString(), out var method))
        {
            suite.Capability.WithinMethod = method;
        }

        if (root.TryGetProperty("CapabilityMinimumThreshold", out prop) && prop.ValueKind != JsonValueKind.Null)
            suite.Capability.minimumThreshold = prop.GetDouble();
        else if (root.TryGetProperty("minimumThreshold", out prop) && prop.ValueKind != JsonValueKind.Null)
            suite.Capability.minimumThreshold = prop.GetDouble();

        if (root.TryGetProperty("CapabilityTargetThreshold", out prop) && prop.ValueKind != JsonValueKind.Null)
            suite.Capability.targetThreshold = prop.GetDouble();
        else if (root.TryGetProperty("targetThreshold", out prop) && prop.ValueKind != JsonValueKind.Null)
            suite.Capability.targetThreshold = prop.GetDouble();

        if (root.TryGetProperty("MaximumAllowedPpm", out prop) && prop.ValueKind != JsonValueKind.Null)
            suite.Capability.MaximumAllowedPpm = prop.GetDouble();

        if (root.TryGetProperty("AutomaticNormalityCheck", out prop) && prop.ValueKind != JsonValueKind.Null)
            suite.Capability.AutomaticNormalityCheck = prop.GetBoolean();

        if (root.TryGetProperty("NormalityTest", out prop) && prop.ValueKind != JsonValueKind.Null && Enum.TryParse<NormalityTest>(prop.GetString(), out var normTest))
            suite.Capability.NormalityTest = normTest;

        if (root.TryGetProperty("Alpha", out prop) && prop.ValueKind != JsonValueKind.Null)
            suite.Capability.Alpha = prop.GetDouble();

        // RQS CONFIGURATION
        suite.Rqs.GammaValue = root.TryGetProperty("GammaValue", out prop) ? prop.GetDouble() : 1.0;

        if (root.TryGetProperty("QuantileLevels", out prop) && prop.ValueKind == JsonValueKind.Array)
        {
            var qLevels = JsonSerializer.Deserialize<List<double>>(prop.GetRawText(), JsonOptions);
            if (qLevels != null && qLevels.Count > 0) suite.Rqs.QuantileLevels = qLevels;
        }

        if (root.TryGetProperty("QuantileWeights", out prop) && prop.ValueKind == JsonValueKind.Array)
        {
            var qWeights = JsonSerializer.Deserialize<List<double>>(prop.GetRawText(), JsonOptions);
            if (qWeights != null && qWeights.Count > 0) suite.Rqs.QuantileWeights = qWeights;
        }

        // TREND CONFIGURATION
        suite.Trend.PredictionHorizon = root.TryGetProperty("PredictionHorizon", out prop) ? prop.GetInt32() : 30;
        if (root.TryGetProperty("HalfLife", out prop) && prop.ValueKind != JsonValueKind.Null) suite.Trend.HalfLife = prop.GetDouble();
        if (root.TryGetProperty("ConfidenceMultiplier", out prop) && prop.ValueKind != JsonValueKind.Null) suite.Trend.ConfidenceMultiplier = prop.GetDouble();

        if (root.TryGetProperty("CapabilityHighVarianceThreshold", out prop) && prop.ValueKind != JsonValueKind.Null) suite.Trend.CapabilityHighVarianceThreshold = prop.GetDouble();
        if (root.TryGetProperty("CapabilityHighSlopeThreshold", out prop) && prop.ValueKind != JsonValueKind.Null) suite.Trend.CapabilityHighSlopeThreshold = prop.GetDouble();
        if (root.TryGetProperty("CapabilityMinimumEffectiveSampleSize", out prop) && prop.ValueKind != JsonValueKind.Null) suite.Trend.CapabilityMinimumEffectiveSampleSize = prop.GetInt32();
        if (root.TryGetProperty("TrendCapabilityMinimumThreshold", out prop) && prop.ValueKind != JsonValueKind.Null) suite.Trend.CapabilityMinimumThreshold = prop.GetDouble();
        if (root.TryGetProperty("TrendCapabilityTargetThreshold", out prop) && prop.ValueKind != JsonValueKind.Null) suite.Trend.CapabilityTargetThreshold = prop.GetDouble();

        if (root.TryGetProperty("RQSHighVarianceThreshold", out prop) && prop.ValueKind != JsonValueKind.Null) suite.Trend.RQSHighVarianceThreshold = prop.GetDouble();
        if (root.TryGetProperty("RQSHighSlopeThreshold", out prop) && prop.ValueKind != JsonValueKind.Null) suite.Trend.RQSHighSlopeThreshold = prop.GetDouble();
        if (root.TryGetProperty("RQSMinimumEffectiveSampleSize", out prop) && prop.ValueKind != JsonValueKind.Null) suite.Trend.RQSMinimumEffectiveSampleSize = prop.GetInt32();
        if (root.TryGetProperty("TrendRQSMinimumThreshold", out prop) && prop.ValueKind != JsonValueKind.Null) suite.Trend.RQSMinimumThreshold = prop.GetDouble();
        if (root.TryGetProperty("TrendRQSTargetThreshold", out prop) && prop.ValueKind != JsonValueKind.Null) suite.Trend.RQSTargetThreshold = prop.GetDouble();

        // 1. Map Capability Measurements Subgroups
        if (root.TryGetProperty("CapabilityMeasurements", out prop) && prop.ValueKind == JsonValueKind.Array)
        {
            var measurements = JsonSerializer.Deserialize<List<CapabilityMeasurement>>(prop.GetRawText(), JsonOptions);
            if (measurements != null)
            {
                suite.Capability.Measurements = measurements;
            }
        }

        // 2. Map SamplePoints (Basic Statistics)
        if (root.TryGetProperty("SamplePoints", out prop) && prop.ValueKind == JsonValueKind.Array)
        {
            var values = JsonSerializer.Deserialize<List<double>>(prop.GetRawText(), JsonOptions);
            if (values != null)
            {
                foreach (var val in values)
                    suite.BasicStatistics.Dataset.Points.Add(new DatasetPoint { Value = val });
            }
        }

        // 3. Map RqsReferencePoints
        if (root.TryGetProperty("RqsReferencePoints", out prop) && prop.ValueKind == JsonValueKind.Array)
        {
            var values = JsonSerializer.Deserialize<List<double>>(prop.GetRawText(), JsonOptions);
            if (values != null)
            {
                foreach (var val in values)
                    suite.Rqs.ReferenceDataset.Points.Add(new DatasetPoint { Value = val });
            }
        }

        // 4. Map RqsComparisonPoints
        if (root.TryGetProperty("RqsComparisonPoints", out prop) && prop.ValueKind == JsonValueKind.Array)
        {
            var values = JsonSerializer.Deserialize<List<double>>(prop.GetRawText(), JsonOptions);
            if (values != null)
            {
                foreach (var val in values)
                    suite.Rqs.ComparisonDataset.Points.Add(new DatasetPoint { Value = val });
            }
        }

        // 5. DAILY TIMELINE DICTIONARY (Process & RQS Records)
        if (root.TryGetProperty("DailyRecords", out var dailyRecordsProp))
        {
            var dailyDict = JsonSerializer.Deserialize<Dictionary<string, DayRecordData>>(dailyRecordsProp.GetRawText(), JsonOptions);
            if (dailyDict != null)
            {
                foreach (var kvp in dailyDict)
                {
                    if (kvp.Value.Process != null)
                        suite.Trend.ProcessRecords.Add(kvp.Value.Process);

                    if (kvp.Value.Rqs != null)
                        suite.Trend.RQSRecords.Add(kvp.Value.Rqs);
                }
            }
        }
        else if (root.TryGetProperty("Trend", out var oldTrendProp))
        {
            using var oldTrendDoc = JsonDocument.Parse(oldTrendProp.GetRawText());
            var oldTrendRoot = oldTrendDoc.RootElement;

            if (oldTrendRoot.TryGetProperty("ProcessRecords", out var oldProcRecords))
            {
                var procList = JsonSerializer.Deserialize<List<ProcessRecord>>(oldProcRecords.GetRawText(), JsonOptions);
                if (procList != null)
                {
                    foreach (var rec in procList) suite.Trend.ProcessRecords.Add(rec);
                }
            }

            if (oldTrendRoot.TryGetProperty("RQSRecords", out var oldRqsRecords))
            {
                var rqsList = JsonSerializer.Deserialize<List<RQSRecord>>(oldRqsRecords.GetRawText(), JsonOptions);
                if (rqsList != null)
                {
                    foreach (var rec in rqsList) suite.Trend.RQSRecords.Add(rec);
                }
            }
        }

        return suite;
    }

    public static ReferenceData BuildReferenceData(StudyRecord record)
    {
        var study = JsonSerializer.Deserialize<ReferenceData>(record.DataJson, JsonOptions)
            ?? throw new InvalidOperationException("Invalid DataJson");

        var metadata = JsonSerializer.Deserialize<StudyMetadata>(record.MetadataJson, JsonOptions)
            ?? new StudyMetadata();

        study.Id = record.Id;
        study.StudyName = record.StudyName;
        study.CreatedAt = record.CreatedAt;
        study.Metadata = metadata;
        study.ReferenceDataset = study.ReferenceDataset ?? new Dataset();

        return study;
    }

    private static InstrumentStudy BuildInstrumentData(StudyRecord record)
    {
        var study = JsonSerializer.Deserialize<InstrumentStudy>(record.DataJson, JsonOptions)
            ?? throw new InvalidOperationException("Invalid DataJson for Instrument");

        var metadata = JsonSerializer.Deserialize<StudyMetadata>(record.MetadataJson, JsonOptions)
            ?? new StudyMetadata();

        study.Id = record.Id;
        study.StudyName = record.StudyName;
        study.CreatedAt = record.CreatedAt;
        study.Metadata = metadata;

        return study;
    }

    private static CorrectiveActionStudy BuildCorrectiveActionData(StudyRecord record)
    {
        var study = JsonSerializer.Deserialize<CorrectiveActionStudy>(record.DataJson, JsonOptions)
            ?? throw new InvalidOperationException("Invalid DataJson for Corrective Action");

        var metadata = JsonSerializer.Deserialize<StudyMetadata>(record.MetadataJson, JsonOptions)
            ?? new StudyMetadata();

        study.Id = record.Id;
        study.StudyName = record.StudyName;
        study.CreatedAt = record.CreatedAt;
        study.Metadata = metadata;

        return study;
    }

    private static object GetData(IStudy study)
    {
        return study switch
        {
            BasicStatisticsStudy b => new
            {
                b.Dataset
            },

            CapabilityStudy c => new
            {
                c.USL,
                c.LSL,
                c.NumSubgroups,
                c.SubgroupSize,
                c.WithinMethod,
                c.minimumThreshold,
                c.targetThreshold,
                c.MaximumAllowedPpm,
                c.Measurements,
                c.Result,
                c.AutomaticNormalityCheck,
                c.NormalityTest,
                c.Alpha

            },

            RQSStudy r => new
            {
                r.ReferenceDataset,
                r.ComparisonDataset,
                r.QuantileLevels,
                r.QuantileWeights,
                r.GammaValue
            },

            TrendStudy t => new
            {
                t.USL,
                t.LSL,
                t.Target,

                t.ProcessRecords,
                t.RQSRecords,
                t.PredictionDate,
                t.PredictionHorizon,
                t.ConfidenceMultiplier,
                t.HalfLife,

                t.CapabilityHighVarianceThreshold,
                t.CapabilityHighSlopeThreshold,
                t.CapabilityMinimumEffectiveSampleSize,
                t.CapabilityMinimumThreshold,
                t.CapabilityTargetThreshold,

                t.RQSHighVarianceThreshold,
                t.RQSHighSlopeThreshold,
                t.RQSMinimumEffectiveSampleSize,
                t.RQSMinimumThreshold,
                t.RQSTargetThreshold
            },

            GageRrStudy g => new
            {
                g.Dataset,
                g.GageType,
                g.InteractionPolicy,
                g.AlphaPooling,
                g.Multiplier,
                g.TargetThreshold,
                g.MinimumThreshold,
                g.USL,
                g.LSL,
                g.NumOperators,
                g.NumParts,
                g.NumRepetitions,
                g.Measurements
            },

            SuiteStudy s => new
            {
                s.IsBasicStatsEnabled,
                s.IsCapabilityEnabled,
                s.IsRqsEnabled,
                s.IsTrendEnabled,

                // Capability Configuration & Subgroups
                s.Capability.USL,
                s.Capability.LSL,
                s.Capability.NumSubgroups,
                s.Capability.SubgroupSize,
                s.Capability.WithinMethod,
                CapabilityMinimumThreshold = s.Capability.minimumThreshold,
                CapabilityTargetThreshold = s.Capability.targetThreshold,
                s.Capability.minimumThreshold,
                s.Capability.targetThreshold,
                s.Capability.MaximumAllowedPpm,
                s.Capability.AutomaticNormalityCheck,
                s.Capability.NormalityTest,
                s.Capability.Alpha,
                CapabilityMeasurements = s.Capability.Measurements,

                // RQS Configuration
                s.Rqs.GammaValue,
                s.Rqs.QuantileLevels,
                s.Rqs.QuantileWeights,

                // Trend Configuration
                s.Trend.PredictionHorizon,
                s.Trend.HalfLife,
                s.Trend.ConfidenceMultiplier,
                s.Trend.CapabilityHighVarianceThreshold,
                s.Trend.CapabilityHighSlopeThreshold,
                s.Trend.CapabilityMinimumEffectiveSampleSize,
                TrendCapabilityMinimumThreshold = s.Trend.CapabilityMinimumThreshold,
                TrendCapabilityTargetThreshold = s.Trend.CapabilityTargetThreshold,
                s.Trend.RQSHighVarianceThreshold,
                s.Trend.RQSHighSlopeThreshold,
                s.Trend.RQSMinimumEffectiveSampleSize,
                TrendRQSMinimumThreshold = s.Trend.RQSMinimumThreshold,
                TrendRQSTargetThreshold = s.Trend.RQSTargetThreshold,

                // Datasets & Daily Timeline Records
                SamplePoints = s.BasicStatistics?.Dataset?.Points?.Select(p => p.Value).ToList() ?? new List<double>(),
                RqsReferencePoints = s.Rqs?.ReferenceDataset?.Points?.Select(p => p.Value).ToList() ?? new List<double>(),
                RqsComparisonPoints = s.Rqs?.ComparisonDataset?.Points?.Select(p => p.Value).ToList() ?? new List<double>(),

                DailyRecords = s.Trend.ProcessRecords
                        .Select(c => c.Date.ToString("yyyy-MM-dd"))
                        .Union(s.Trend.RQSRecords.Select(r => r.Date.ToString("yyyy-MM-dd")))
                        .ToDictionary(
                            dateStr => dateStr,
                            dateStr => new DayRecordData
                            {
                                Process = s.Trend.ProcessRecords.FirstOrDefault(c => c.Date.ToString("yyyy-MM-dd") == dateStr),
                                Rqs = s.Trend.RQSRecords.FirstOrDefault(r => r.Date.ToString("yyyy-MM-dd") == dateStr)
                            }
                        )
            },

            ReferenceData d => new
            {
                d.ReferenceDataset
            },

            InstrumentStudy inst => new
            {
                inst.EquipmentId,
                inst.InstrumentType,
                inst.Resolution,
                inst.Units,
                inst.MeasurementProcedure,
                inst.CalibrationCertificate,
                inst.CalibrationStatus,
                inst.AccreditationBody,
                inst.NextCalibrationDate
            },

            CorrectiveActionStudy ca => new
            {
                ca.ActionType,
                ca.CapaId,
                ca.ExternalId,
                ca.StudyOriginId,
                ca.InstrumentId,
                ca.ActivationDate,
                ca.CutOffDate,
                ca.TriggerEvent,
                ca.RootCauseMethodology,
                ca.ActionTaken,
                ca.EffectivenessVerification,
                ca.Description
            },

            _ => throw new NotSupportedException("Unknown study type")
        };
    }
}