using System;
using System.Collections.Generic;
using System.Linq;
using RQSapp.Core.Studies;
using RQSapp.Persistence;

namespace RQSapp.Reports;

public class CorrectiveActionGenerationResult
{
    public bool WasCreated { get; init; }
    public bool AlreadyExists { get; init; }
    public CorrectiveActionStudy? Study { get; init; }
}

public static class CorrectiveActionGeneratorService
{
    public static bool HasRequiredFailures(ReportModel model)
    {
        return ExtractFindingsByTag(model, "[REQUIRED]").Count > 0;
    }

    public static CorrectiveActionGenerationResult CreateFromReport(
        ReportModel model,
        CapaActionType actionType,
        int? originStudyId = null)
    {
        var repository = new StudyRepository();
        var existingCapas = repository.LoadByType<CorrectiveActionStudy>("CorrectiveAction");

        IStudy? sourceStudy = model.SourceStudy;
        var meta = model.Metadata ?? sourceStudy?.Metadata ?? new StudyMetadata();

        string originStudyType = model.ResolveEffectiveStudyType();
        string studyName = !string.IsNullOrWhiteSpace(model.StudyName)
            ? model.StudyName
            : (!string.IsNullOrWhiteSpace(sourceStudy?.StudyName) ? sourceStudy.StudyName : meta.StudyName);

        // Resolve ID from explicit override -> live IStudy.Id -> ReportModel.StudyId
        int resolvedId = originStudyId
            ?? (sourceStudy != null && sourceStudy.Id > 0 ? sourceStudy.Id : model.StudyId);

        // If the origin study hasn't been saved to SQLite yet, persist it now so it gets a real ID
        if (resolvedId <= 0 && sourceStudy != null)
        {
            repository.Save(sourceStudy);
            resolvedId = sourceStudy.Id;
            model.StudyId = resolvedId;
        }

        string studyOriginId = resolvedId > 0
            ? $"{resolvedId} - {originStudyType}"
            : $"Unassigned - {originStudyType}";

        // Prevent duplicate creation of the same ActionType for the same origin study
        if (resolvedId > 0)
        {
            var duplicate = existingCapas.FirstOrDefault(c =>
                c.ActionType == actionType &&
                string.Equals(c.StudyOriginId, studyOriginId, StringComparison.OrdinalIgnoreCase));

            if (duplicate != null)
            {
                return new CorrectiveActionGenerationResult
                {
                    WasCreated = false,
                    AlreadyExists = true,
                    Study = duplicate
                };
            }
        }

        var requiredFindings = ExtractFindingsByTag(model, "[REQUIRED]");
        var suggestionFindings = ExtractFindingsByTag(model, "[SUGGESTION]");

        var triggerFindings = actionType == CapaActionType.Corrective
            ? (requiredFindings.Count > 0 ? requiredFindings : suggestionFindings)
            : (suggestionFindings.Count > 0 ? suggestionFindings : requiredFindings);

        DateTime activationDate = DateTime.Now;
        string capaId = GenerateNextCapaId(originStudyType, activationDate, existingCapas);
        string instrumentId = ResolveInstrumentId(meta, sourceStudy?.Metadata, repository);
        string triggerEvent = BuildTriggerPlaceholder(actionType, originStudyType, studyName, meta.Characteristic, triggerFindings);

        var capa = new CorrectiveActionStudy
        {
            StudyName = !string.IsNullOrWhiteSpace(studyName) ? $"{capaId} - {studyName}" : capaId,
            CreatedAt = activationDate,
            ActionType = actionType,
            CapaId = capaId,
            ExternalId = "",
            StudyOriginId = studyOriginId,
            InstrumentId = instrumentId,
            ActivationDate = activationDate,
            CutOffDate = null,
            TriggerEvent = triggerEvent,
            RootCauseMethodology = "",
            ActionTaken = "",
            EffectivenessVerification = "",
            Metadata = new StudyMetadata
            {
                OrganizationName = meta.OrganizationName,
                DepartmentName = meta.DepartmentName,
                Project = meta.Project,
                Responsible = meta.Responsible,
                Characteristic = meta.Characteristic,
                Units = meta.Units,
                Instrument1 = !string.IsNullOrWhiteSpace(meta.Instrument1) ? meta.Instrument1 : (sourceStudy?.Metadata?.Instrument1 ?? ""),
                Resolution1 = !string.IsNullOrWhiteSpace(meta.Resolution1) ? meta.Resolution1 : (sourceStudy?.Metadata?.Resolution1 ?? ""),
                StudyType = "CorrectiveAction",
                StudyDate = activationDate
            }
        };

        repository.Save(capa);

        return new CorrectiveActionGenerationResult
        {
            WasCreated = true,
            Study = capa
        };
    }

    /// <summary>
    /// Generates CapaId using format: {First3LettersOfStudyType}-{MM}{yyyy}-{000}
    /// Capability -> CAP, BasicStatistics -> BAS, RQS -> RQS, Trend -> TRE, Suite -> SUI, Gage R&R -> GAG
    /// </summary>
    public static string GenerateNextCapaId(
        string originPrefixSource,
        DateTime activationDate,
        IEnumerable<CorrectiveActionStudy> existingCapas)
    {
        string sanitized = new string((originPrefixSource ?? "GEN")
            .Where(char.IsLetterOrDigit)
            .ToArray())
            .ToUpperInvariant();

        string prefix = sanitized.Length >= 3
            ? sanitized.Substring(0, 3)
            : sanitized.PadRight(3, 'X');

        string monthYear = activationDate.ToString("MMyyyy");
        string baseCode = $"{prefix}-{monthYear}-";

        int maxNumber = existingCapas
            .Select(c => c.CapaId)
            .Where(id => !string.IsNullOrWhiteSpace(id) &&
                         id.StartsWith(baseCode, StringComparison.OrdinalIgnoreCase))
            .Select(id => int.TryParse(id.Substring(baseCode.Length), out int seq) ? seq : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"{baseCode}{(maxNumber + 1):D3}";
    }

    private static List<string> ExtractFindingsByTag(ReportModel model, string tag)
    {
        var findings = new List<string>();

        foreach (var block in model.GetRenderableBlocks())
        {
            if (block is TextBlock tb)
            {
                foreach (var paragraph in tb.Paragraphs)
                {
                    if (paragraph.Contains(tag, StringComparison.OrdinalIgnoreCase))
                    {
                        string clean = paragraph
                            .Replace($"• {tag}", "")
                            .Replace(tag, "")
                            .Trim();

                        if (!string.IsNullOrWhiteSpace(clean))
                            findings.Add(clean);
                    }
                }
            }
        }

        return findings;
    }

    private static string ResolveInstrumentId(
    StudyMetadata primaryMeta,
    StudyMetadata? fallbackMeta,
    StudyRepository repository)
    {
        var savedInstruments = repository.LoadByType<InstrumentStudy>("Instrument");

        string raw1 = !string.IsNullOrWhiteSpace(primaryMeta.Instrument1)
            ? primaryMeta.Instrument1
            : (fallbackMeta?.Instrument1 ?? string.Empty);

        string raw2 = !string.IsNullOrWhiteSpace(primaryMeta.Instrument2)
            ? primaryMeta.Instrument2
            : (fallbackMeta?.Instrument2 ?? string.Empty);

        string MatchSavedEquipmentId(string rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
                return string.Empty;

            string trimmed = rawValue.Trim();

            // 1. Exact EquipmentId match
            var exactIdMatch = savedInstruments.FirstOrDefault(inst =>
                !string.IsNullOrWhiteSpace(inst.EquipmentId) &&
                string.Equals(inst.EquipmentId.Trim(), trimmed, StringComparison.OrdinalIgnoreCase));
            if (exactIdMatch != null)
                return exactIdMatch.EquipmentId;

            // 2. Formatted label match (e.g., "EQ-001 - Digital Caliper")
            var embeddedIdMatch = savedInstruments.FirstOrDefault(inst =>
                !string.IsNullOrWhiteSpace(inst.EquipmentId) &&
                trimmed.Contains(inst.EquipmentId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (embeddedIdMatch != null)
                return embeddedIdMatch.EquipmentId;

            // 3. Instrument StudyName match -> return its saved EquipmentId
            var nameMatch = savedInstruments.FirstOrDefault(inst =>
                !string.IsNullOrWhiteSpace(inst.StudyName) &&
                string.Equals(inst.StudyName.Trim(), trimmed, StringComparison.OrdinalIgnoreCase));
            if (nameMatch != null && !string.IsNullOrWhiteSpace(nameMatch.EquipmentId))
                return nameMatch.EquipmentId;

            // 4. Fallback to raw metadata value if unlisted
            return trimmed;
        }

        string inst1 = MatchSavedEquipmentId(raw1);
        string inst2 = MatchSavedEquipmentId(raw2);

        if (!string.IsNullOrWhiteSpace(inst1) && !string.IsNullOrWhiteSpace(inst2))
            return $"{inst1} / {inst2}";

        return !string.IsNullOrWhiteSpace(inst1) ? inst1 : inst2;
    }

    private static string BuildTriggerPlaceholder(
        CapaActionType actionType,
        string studyType,
        string studyName,
        string characteristic,
        List<string> findings)
    {
        string context = string.IsNullOrWhiteSpace(characteristic)
            ? $"[{studyType}] {studyName}"
            : $"[{studyType}] {studyName} ({characteristic})";

        if (findings.Count > 0)
        {
            return $"{context} — {string.Join(" | ", findings)}";
        }

        string fallbackReason = actionType == CapaActionType.Corrective
            ? "Corrective action initiated from study report evaluation."
            : "Preventive action initiated from study report evaluation.";

        return $"{context} — {fallbackReason}";
    }
}