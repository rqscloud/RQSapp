using RQSapp.Reports;

namespace RQSapp.Core.Studies;

public class InstrumentStudy : IStudy
{
    public int Id { get; set; }
    public string StudyName { get; set; } = "";
    public string StudyType => "Instrument";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string? FilePath { get; set; }
    public bool IsDirty { get; set; }
    public StudyMetadata Metadata { get; set; } = new();

    // Instrument Master Fields
    public string EquipmentId { get; set; } = "";
    public string InstrumentType { get; set; } = "";
    public double Resolution { get; set; }        // Changed to numeric
    public string Units { get; set; } = "";             // Added Units
    public string MeasurementProcedure { get; set; } = "";
    public string CalibrationCertificate { get; set; } = "";
    public string CalibrationStatus { get; set; } = "";
    public string AccreditationBody { get; set; } = "";
    public DateTime? NextCalibrationDate { get; set; }
}
