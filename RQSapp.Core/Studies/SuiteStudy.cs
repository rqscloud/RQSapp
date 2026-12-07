using RQSapp.Core.Models;
using RQSapp.Reports;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RQSapp.Core.Studies
{
    public class SuiteStudy : IStudy
    {
        public int Id { get; set; }
        public string StudyName { get; set; } = "";
        public StudyMetadata Metadata { get; set; } = new();
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public string StudyType => "Suite";
        public string? FilePath { get; set; }
        public bool IsDirty { get; set; }

        // ===================================================================
        // BANDERAS DE CONFIGURACIÓN (Activan o desactivan componentes en la UI)
        // ===================================================================
        public bool IsBasicStatsEnabled { get; set; }
        public bool IsCapabilityEnabled { get; set; }
        public bool IsRqsEnabled { get; set; }
        public bool IsTrendEnabled { get; set; }

        // ===================================================================
        // COMPOSICIÓN: Las instancias reales que contienen sus propios datos
        // ===================================================================
        public BasicStatisticsStudy BasicStatistics { get; set; } = new();
        public CapabilityStudy Capability { get; set; } = new();
        public RQSStudy Rqs { get; set; } = new();
        public TrendStudy Trend { get; set; } = new();
        public double GageRR { get; set; }
        public List<Recommendation> Recommendations { get; set; } = new();
    }
}