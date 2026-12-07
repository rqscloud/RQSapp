using System;
using System.Collections.Generic;
using System.Linq;

namespace RQSapp.Core.Models
{
    public enum RecommendationLevel
    {
        Suggestion,
        Required
    }

    public class Recommendation
    {
        public RecommendationLevel Level { get; set; }

        // Required primary line.
        public string MainLine { get; set; } = string.Empty;

        // Up to 3 optional supporting detail lines.
        public List<string> SupportingLines { get; set; } = new();

        // Combines all active lines (max 4 total).
        public IEnumerable<string> DisplayLines
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(MainLine))
                {
                    yield return MainLine;
                }

                foreach (var line in SupportingLines.Where(l => !string.IsNullOrWhiteSpace(l)).Take(3))
                {
                    yield return line;
                }
            }
        }


        /// Formatted string separated by line breaks for standard text displays.
        public string FormattedText => string.Join(Environment.NewLine, DisplayLines);
    }
}