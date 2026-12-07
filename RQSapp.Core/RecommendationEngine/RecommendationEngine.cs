using System;
using System.Collections.Generic;
using System.Linq;
using RQSapp.Core.Models;

namespace RQSapp.Core.Studies
{
    public static class CapabilityRecommendationEngine
    {
        public static List<Recommendation> GetCapabilityRecommendations(
            CapabilityResult result,
            CapabilityStudy study,
            Func<string, object[], string> getString)
        {
            List<Recommendation> rec = new();

            double minCpk = study.minimumThreshold;
            double targetCpk = study.targetThreshold;

            bool hasUSL = study.USL.HasValue;
            bool hasLSL = study.LSL.HasValue;
            bool hasBothSpecs = hasUSL && hasLSL;

            // =========================================================================
            // 1. NORMALITY DIAGNOSTICS & CALCULATION METHOD
            // =========================================================================

            // Normality test diagnostic
            if (!study.AutomaticNormalityCheck)
            {
                rec.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Cap_AutoNormDisabled_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_AutoNormDisabled_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_AutoNormDisabled_Supp2", Array.Empty<object>())
                    }
                });
            }
            else
            {
                string testName = study.NormalityTest.ToString();
                string pOverallStr = result.PValueOverall.HasValue ? $"{result.PValueOverall.Value:F3}" : "N/A";
                string pWithinStr = result.PValueWithin.HasValue ? $"{result.PValueWithin.Value:F3}" : "N/A";

                if (result.IsNormalOverall == true && result.IsNormalWithin == true)
                {
                    rec.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Cap_NormConfirmed_Main", new object[] { testName, study.Alpha }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Cap_NormConfirmed_Supp1", new object[] { pOverallStr, pWithinStr }),
                            getString("Rec_Cap_NormConfirmed_Supp2", Array.Empty<object>())
                        }
                    });
                }
                else if (result.IsNonParametricFallback)
                {
                    string nonNormalScope = (result.IsNormalOverall == false && result.IsNormalWithin == false)
                        ? getString("Rec_Cap_Scope_Both", Array.Empty<object>())
                        : (result.IsNormalOverall == false
                            ? getString("Rec_Cap_Scope_Overall", Array.Empty<object>())
                            : getString("Rec_Cap_Scope_Within", Array.Empty<object>()));

                    rec.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Cap_NonParametric_Main", new object[] { testName, study.Alpha }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Cap_NonParametric_Supp1", new object[] { nonNormalScope, pOverallStr, pWithinStr }),
                            getString("Rec_Cap_NonParametric_Supp2", Array.Empty<object>())
                        }
                    });
                }
            }

            // Subgroup method fallback alternatives (only reported if auto-adjusted)
            if (study.WithinMethod != result.WithinMethod)
            {
                if (result.NumberOfSubgroups <= 1)
                {
                    rec.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Cap_SubgroupAutoMR_Main", Array.Empty<object>()),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Cap_SubgroupAutoMR_Supp1", Array.Empty<object>()),
                            getString("Rec_Cap_SubgroupAutoMR_Supp2", new object[] { study.WithinMethod })
                        }
                    });
                }
                else if (result.WithinMethod == WithinStdDevMethod.Pooled)
                {
                    rec.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Cap_SubgroupAutoPooled_Main", Array.Empty<object>()),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Cap_SubgroupAutoPooled_Supp1", new object[] { study.WithinMethod }),
                            getString("Rec_Cap_SubgroupAutoPooled_Supp2", Array.Empty<object>())
                        }
                    });
                }
            }

            // =========================================================================
            // 2. DATA INTEGRITY & SAMPLE ADEQUACY
            // =========================================================================

            // Zero process variation
            if (result.StandardDeviationOverall <= 1e-9 || result.StandardDeviationWithin <= 1e-9)
            {
                rec.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Cap_ZeroVar_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_ZeroVar_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_ZeroVar_Supp2", Array.Empty<object>())
                    }
                });
            }

            // Sample size adequacy
            int n = result.TotalSampleSize;
            if (n < 20)
            {
                rec.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Cap_SampleInsufficient_Main", new object[] { n }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_SampleInsufficient_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_SampleInsufficient_Supp2", Array.Empty<object>())
                    }
                });
            }
            else if (n < 30)
            {
                rec.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Cap_SampleSmall_Main", new object[] { n }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_SampleSmall_Supp1", Array.Empty<object>())
                    }
                });
            }

            // Non-parametric extreme percentile sampling uncertainty
            if (result.IsNonParametricFallback && n < 100)
            {
                rec.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Cap_NonParametricSmallN_Main", new object[] { n }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_NonParametricSmallN_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_NonParametricSmallN_Supp2", Array.Empty<object>())
                    }
                });
            }

            // =========================================================================
            // 3. CAPABILITY LEVEL & DEFECT RATES
            // =========================================================================

            double? activeActualIndex = result.IsNonParametricFallback ? result.Ppk : result.Cpk;
            double activeExpectedPpm = result.IsNonParametricFallback ? result.ExpectedPPMOverall : result.ExpectedPPMWithin;

            if (activeActualIndex.HasValue)
            {
                double capIndex = activeActualIndex.Value;

                if (capIndex < minCpk)
                {
                    rec.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Required,
                        MainLine = getString("Rec_Cap_CpkInsufficient_Main", new object[] { capIndex, minCpk }),
                        SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_CpkInsufficient_Supp1", new object[] { activeExpectedPpm }),
                        getString("Rec_Cap_CpkInsufficient_Supp2", Array.Empty<object>())
                    }
                    });
                }
                else if (capIndex < targetCpk)
                {
                    rec.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Cap_CpkMarginal_Main", new object[] { capIndex }),
                        SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_CpkMarginal_Supp1", new object[] { minCpk, targetCpk }),
                        getString("Rec_Cap_CpkMarginal_Supp2", new object[] { activeExpectedPpm })
                    }
                    });
                }
            }

            // High expected PPM alert
            string formattedPpm = activeExpectedPpm > 0 && activeExpectedPpm < 1
                ? getString("Rec_Cap_PpmLessThanOne", Array.Empty<object>())
                : $"{activeExpectedPpm:N0}";

            if (activeExpectedPpm >= study.MaximumAllowedPpm)
            {
                rec.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Cap_HighPpm_Main", new object[] { formattedPpm, study.MaximumAllowedPpm }),
                    SupportingLines = new List<string>
                {
                    getString("Rec_Cap_HighPpm_Supp1", Array.Empty<object>()),
                    getString("Rec_Cap_HighPpm_Supp2", Array.Empty<object>())
                }
                });
            }

            // Observed non-conforming defects containment alert
            if (result.ObservedDefects > 0)
            {
                rec.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Cap_ObservedDefects_Main", new object[] { result.ObservedDefects }),
                    SupportingLines = new List<string>
                {
                    getString("Rec_Cap_ObservedDefects_Supp1", Array.Empty<object>()),
                    getString("Rec_Cap_ObservedDefects_Supp2", Array.Empty<object>())
                }
                });
            }

            // =========================================================================
            // 4. CENTERING & PROCESS STABILITY DIAGNOSTICS
            // =========================================================================

            double? activePotentialIndex = result.IsNonParametricFallback ? result.Pp : result.Cp;
            double? activeUpperIndex = result.IsNonParametricFallback ? result.Ppu : result.Cpu;
            double? activeLowerIndex = result.IsNonParametricFallback ? result.Ppl : result.Cpl;

            // Centering deficit (Cp vs Cpk, or Pp vs Ppk in non-parametric mode)
            if (hasBothSpecs && activePotentialIndex.HasValue && activeActualIndex.HasValue)
            {
                double potential = activePotentialIndex.Value;
                double actual = activeActualIndex.Value;

                if (potential >= minCpk && actual < minCpk)
                {
                    rec.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Required,
                        MainLine = getString("Rec_Cap_CenteringCpk_Main", new object[] { actual }),
                        SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_CenteringCpk_Supp1", new object[] { potential, minCpk }),
                        getString("Rec_Cap_CenteringCpk_Supp2", Array.Empty<object>())
                    }
                    });
                }
                else if ((potential - actual) >= 0.25)
                {
                    rec.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Cap_CenteringGap_Main", new object[] { potential, actual }),
                        SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_CenteringGap_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_CenteringGap_Supp2", Array.Empty<object>())
                    }
                    });
                }
            }
            else if (activeUpperIndex.HasValue && activeLowerIndex.HasValue)
            {
                double diff = Math.Abs(activeUpperIndex.Value - activeLowerIndex.Value);
                if (diff >= 0.35)
                {
                    rec.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Cap_Asymmetric_Main", new object[] { activeUpperIndex.Value, activeLowerIndex.Value }),
                        SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_Asymmetric_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_Asymmetric_Supp2", Array.Empty<object>())
                    }
                    });
                }
            }

            // Between-subgroup instability gap (Cpk vs Ppk — skipped automatically when Cpk is null)
            if (result.Cpk.HasValue && result.Ppk.HasValue && result.Cpk.Value > 0)
            {
                double cpk = result.Cpk.Value;
                double ppk = result.Ppk.Value;

                if ((cpk - ppk) / cpk >= 0.15)
                {
                    rec.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Cap_InstabilityGap_Main", new object[] { cpk, ppk }),
                        SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_InstabilityGap_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_InstabilityGap_Supp2", Array.Empty<object>())
                    }
                    });
                }
            }

            // =========================================================================
            // 5. DEFAULT STANDARD STATE
            // =========================================================================

            if (rec.Count == 0)
            {
                rec.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Cap_Default_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_Default_Supp1", Array.Empty<object>())
                    }
                });
            }

            return rec;
        }
    }

    public static class RQSRecommendationEngine
    {
        public static List<Recommendation> GetRQSRecommendations(
            RQSResult result,
            Func<string, object[], string> getString)
        {
            List<Recommendation> recommendations = new();

            // -------------------------------------
            // Sample size adequacy
            // -------------------------------------

            if (result.DataSizeComparison < 20)
            {
                recommendations.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Rqs_CompSampleInsufficient_Main", new object[] { result.DataSizeComparison }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Rqs_CompSampleInsufficient_Supp1", Array.Empty<object>()),
                        getString("Rec_Rqs_CompSampleInsufficient_Supp2", Array.Empty<object>())
                    }
                });
            }
            else if (result.DataSizeComparison < 30)
            {
                recommendations.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Rqs_CompSampleSmall_Main", new object[] { result.DataSizeComparison }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Rqs_CompSampleSmall_Supp1", Array.Empty<object>()),
                        getString("Rec_Rqs_CompSampleSmall_Supp2", Array.Empty<object>())
                    }
                });
            }

            if (result.DataSizeReference < 30)
            {
                recommendations.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Rqs_RefSampleInsufficient_Main", new object[] { result.DataSizeReference }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Rqs_RefSampleInsufficient_Supp1", Array.Empty<object>()),
                        getString("Rec_Rqs_RefSampleInsufficient_Supp2", Array.Empty<object>())
                    }
                });
            }
            else if (result.DataSizeReference < 50)
            {
                recommendations.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Rqs_RefSampleSmall_Main", new object[] { result.DataSizeReference }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Rqs_RefSampleSmall_Supp1", Array.Empty<object>()),
                        getString("Rec_Rqs_RefSampleSmall_Supp2", Array.Empty<object>())
                    }
                });
            }

            // -------------------------------------------------
            // Overall RQS
            // -------------------------------------------------

            if (result.RQSValue < 0.80)
            {
                recommendations.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Rqs_ValueSubstantial_Main", new object[] { result.RQSValue }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Rqs_ValueSubstantial_Supp1", Array.Empty<object>()),
                        getString("Rec_Rqs_ValueSubstantial_Supp2", Array.Empty<object>())
                    }
                });
            }
            else if (result.RQSValue < 0.85)
            {
                recommendations.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Rqs_ValueModerate_Main", new object[] { result.RQSValue }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Rqs_ValueModerate_Supp1", Array.Empty<object>()),
                        getString("Rec_Rqs_ValueModerate_Supp2", Array.Empty<object>())
                    }
                });
            }

            // -------------------------------------------------
            // Distribution Asymmetry
            // -------------------------------------------------

            double leftContribution = 0;
            double rightContribution = 0;

            for (int i = 0; i < result.QuantileLevels.Count; i++)
            {
                if (result.QuantileLevels[i] < 0.50)
                {
                    leftContribution += result.QuantileContributions[i];
                }
                else if (result.QuantileLevels[i] > 0.50)
                {
                    rightContribution += result.QuantileContributions[i];
                }
            }

            if (leftContribution > 0 && rightContribution > 0)
            {
                double asymmetryRatio = Math.Max(leftContribution, rightContribution) /
                                        Math.Max(Math.Min(leftContribution, rightContribution), 0.0001);

                if (asymmetryRatio >= 1.4)
                {
                    recommendations.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Required,
                        MainLine = getString("Rec_Rqs_AsymmetryHigh_Main", Array.Empty<object>()),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Rqs_AsymmetryHigh_Supp1", Array.Empty<object>()),
                            getString("Rec_Rqs_AsymmetryHigh_Supp2", Array.Empty<object>())
                        }
                    });
                }
                else if (asymmetryRatio >= 1.2)
                {
                    recommendations.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Rqs_AsymmetryModerate_Main", Array.Empty<object>()),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Rqs_AsymmetryModerate_Supp1", Array.Empty<object>()),
                            getString("Rec_Rqs_AsymmetryModerate_Supp2", Array.Empty<object>())
                        }
                    });
                }
            }

            // -------------------------------------------------
            // Localized Quantile Problem
            // -------------------------------------------------

            if (result.QuantileContributions.Count > 0)
            {
                double averageContribution = result.QuantileContributions.Average();
                double dominance = result.LargestContribution / Math.Max(averageContribution, 0.0001);

                if (dominance >= 3.0)
                {
                    recommendations.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Required,
                        MainLine = getString("Rec_Rqs_DominanceHigh_Main", Array.Empty<object>()),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Rqs_DominanceHigh_Supp1", new object[] { result.LargestContributionLevel * 100 }),
                            getString("Rec_Rqs_DominanceHigh_Supp2", Array.Empty<object>())
                        }
                    });
                }
                else if (dominance >= 2.0)
                {
                    recommendations.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Rqs_DominanceModerate_Main", new object[] { result.LargestContributionLevel * 100 }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Rqs_DominanceModerate_Supp1", Array.Empty<object>()),
                            getString("Rec_Rqs_DominanceModerate_Supp2", Array.Empty<object>())
                        }
                    });
                }
            }

            // -------------------------------------------------
            // Maximum Quantile Error
            // -------------------------------------------------

            if (result.MaximumQuantileError > 2.0 * result.ScaleReference)
            {
                recommendations.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Rqs_MaxErrorSevere_Main", new object[] { result.MaximumQuantileLevel * 100 }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Rqs_MaxErrorSevere_Supp1", Array.Empty<object>()),
                        getString("Rec_Rqs_MaxErrorSevere_Supp2", Array.Empty<object>())
                    }
                });
            }
            else if (result.MaximumQuantileError > result.ScaleReference)
            {
                recommendations.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Rqs_MaxErrorNoticeable_Main", new object[] { result.MaximumQuantileLevel * 100 }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Rqs_MaxErrorNoticeable_Supp1", Array.Empty<object>()),
                        getString("Rec_Rqs_MaxErrorNoticeable_Supp2", Array.Empty<object>())
                    }
                });
            }

            // -------------------------------------------------
            // Upper Tail Warning
            // -------------------------------------------------

            if (result.LargestContributionLevel >= 0.90)
            {
                recommendations.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Rqs_UpperTail_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Rqs_UpperTail_Supp1", Array.Empty<object>()),
                        getString("Rec_Rqs_UpperTail_Supp2", Array.Empty<object>()),
                        getString("Rec_Rqs_UpperTail_Supp3", Array.Empty<object>())
                    }
                });
            }

            // -------------------------------------------------
            // Lower Tail Warning
            // -------------------------------------------------

            if (result.LargestContributionLevel <= 0.10)
            {
                recommendations.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Rqs_LowerTail_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Rqs_LowerTail_Supp1", Array.Empty<object>()),
                        getString("Rec_Rqs_LowerTail_Supp2", Array.Empty<object>()),
                        getString("Rec_Rqs_LowerTail_Supp3", Array.Empty<object>())
                    }
                });
            }

            // -------------------------------------------------
            // Uniform Degradation
            // -------------------------------------------------

            if (result.QuantileContributions.Count > 0)
            {
                double averageContribution = result.QuantileContributions.Average();
                double maximumContribution = result.QuantileContributions.Max();
                double uniformity = maximumContribution / Math.Max(averageContribution, 0.0001);

                if (result.RQSValue < 0.80 && uniformity < 1.5)
                {
                    recommendations.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Required,
                        MainLine = getString("Rec_Rqs_UniformDegradation_Main", Array.Empty<object>()),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Rqs_UniformDegradation_Supp1", Array.Empty<object>()),
                            getString("Rec_Rqs_UniformDegradation_Supp2", Array.Empty<object>()),
                            getString("Rec_Rqs_UniformDegradation_Supp3", Array.Empty<object>())
                        }
                    });
                }
            }

            return recommendations;
        }
    }


    public static class TrendRecommendationEngine
    {
        public static List<Recommendation> GenerateRQSRecommendations(
            TrendResult result,
            TrendStudy study,
            Func<string, object[], string> getString)
        {
            List<Recommendation> recs = new();

            double betaRQS = result.Beta;
            bool highDecliningSlope = betaRQS <= -study.RQSHighSlopeThreshold;
            bool highImprovingSlope = betaRQS >= study.RQSHighSlopeThreshold;
            bool highResidualVar = result.ResidualVariance > study.RQSHighVarianceThreshold;
            double r2 = result.RSquared;

            // Safely extract current value for struct or class elements
            double? currentRQS = (result.RawSeries != null && result.RawSeries.Count > 0)
                ? result.RawSeries[^1].Value
                : null;

            // =========================================================================
            // 1. DATA INTEGRITY & STATISTICAL MODEL RELIABILITY
            // =========================================================================

            // Effective Sample Size Check
            if (result.EffectiveSampleSize < study.RQSMinimumEffectiveSampleSize)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_RqsTrend_LimitedData_Main", new object[] { result.EffectiveSampleSize, study.RQSMinimumEffectiveSampleSize }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_RqsTrend_LimitedData_Supp1", Array.Empty<object>()),
                        getString("Rec_RqsTrend_LimitedData_Supp2", Array.Empty<object>())
                    }
                });
            }

            // Prediction Horizon vs Half-Life Assessment
            double daysToPrediction = (study.PredictionDate - result.BaseDate).TotalDays;
            if (study.HalfLife > 0 && daysToPrediction > 2.0 * study.HalfLife)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_RqsTrend_HorizonExceeded_Main", new object[] { $"{daysToPrediction:F0}", $"{study.HalfLife:F0}" }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_RqsTrend_HorizonExceeded_Supp1", Array.Empty<object>()),
                        getString("Rec_RqsTrend_HorizonExceeded_Supp2", Array.Empty<object>())
                    }
                });
            }

            // High Residual Scatter around RQS Trend
            if (highResidualVar)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_RqsTrend_HighResidualVar_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_RqsTrend_HighResidualVar_Supp1", Array.Empty<object>()),
                        getString("Rec_RqsTrend_HighResidualVar_Supp2", Array.Empty<object>()),
                        getString("Rec_RqsTrend_HighResidualVar_Supp3", Array.Empty<object>())
                    }
                });
            }

            // R-Squared Linearity Tiers
            string r2Str = $"{r2:F2}";

            if (r2 < 0.30)
            {
                if (highDecliningSlope)
                {
                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Required,
                        MainLine = getString("Rec_RqsTrend_LowR2ActiveSlope_Main", new object[] { r2Str }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_RqsTrend_LowR2ActiveSlope_Supp1", Array.Empty<object>()),
                            getString("Rec_RqsTrend_LowR2ActiveSlope_Supp2", Array.Empty<object>())
                        }
                    });
                }
                else
                {
                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_RqsTrend_NoLinearTrend_Main", new object[] { r2Str }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_RqsTrend_NoLinearTrend_Supp1", Array.Empty<object>())
                        }
                    });
                }
            }
            else if (r2 < 0.40)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_RqsTrend_LowLinearity_Main", new object[] { r2Str }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_RqsTrend_LowLinearity_Supp1", Array.Empty<object>()),
                        getString("Rec_RqsTrend_LowLinearity_Supp2", Array.Empty<object>())
                    }
                });
            }
            else if (r2 < 0.60)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_RqsTrend_ModLinearity_Main", new object[] { r2Str }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_RqsTrend_ModLinearity_Supp1", Array.Empty<object>()),
                        getString("Rec_RqsTrend_ModLinearity_Supp2", Array.Empty<object>())
                    }
                });
            }

            // =========================================================================
            // 2. CONFORMITY PROFILE & DIRECTIONAL DRIVERS (Requires R² >= 0.30)
            // =========================================================================

            if (r2 >= 0.30)
            {
                if (highDecliningSlope)
                {
                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Required,
                        MainLine = getString("Rec_RqsTrend_Degrading_Main", new object[] { $"{betaRQS:F4}" }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_RqsTrend_Degrading_Supp1", Array.Empty<object>()),
                            getString("Rec_RqsTrend_Degrading_Supp2", Array.Empty<object>())
                        }
                    });
                }
                else if (highImprovingSlope)
                {
                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_RqsTrend_Improving_Main", new object[] { $"{betaRQS:F4}" }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_RqsTrend_Improving_Supp1", Array.Empty<object>())
                        }
                    });
                }
            }

            // =========================================================================
            // 3. CONFORMITY SCORE & RISK HORIZON PROJECTIONS
            // =========================================================================

            double predictedRQS = result.PredictedValue;
            double lowerRQS = result.PredictionLower;
            bool isCurrentlyInDeficit = currentRQS.HasValue && currentRQS.Value < study.RQSMinimumThreshold;
            string minThreshStr = $"{study.RQSMinimumThreshold:F2}";
            string predRqsStr = $"{predictedRQS:F2}";

            // Active Current Conformity Deficit
            if (isCurrentlyInDeficit)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_RqsTrend_CurrentDeficit_Main", new object[] { $"{currentRQS.Value:F2}", minThreshStr }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_RqsTrend_CurrentDeficit_Supp1", Array.Empty<object>()),
                        getString("Rec_RqsTrend_CurrentDeficit_Supp2", Array.Empty<object>())
                    }
                });
            }

            // Projected Minimum Threshold Breach
            if (predictedRQS < study.RQSMinimumThreshold && !isCurrentlyInDeficit)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_RqsTrend_PredBreachMin_Main", new object[] { predRqsStr, minThreshStr }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_RqsTrend_PredBreachMin_Supp1", new object[] { $"{study.PredictionDate:d}" }),
                        getString("Rec_RqsTrend_PredBreachMin_Supp2", Array.Empty<object>())
                    }
                });
            }
            // Target Benchmark Drop
            else if (predictedRQS < study.RQSTargetThreshold && predictedRQS >= study.RQSMinimumThreshold)
            {
                bool isBelowTarget = !currentRQS.HasValue || currentRQS.Value >= study.RQSTargetThreshold;
                if (isBelowTarget)
                {
                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_RqsTrend_PredBelowTarget_Main", new object[] { predRqsStr, $"{study.RQSTargetThreshold:F2}" }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_RqsTrend_PredBelowTarget_Supp1", new object[] { minThreshStr }),
                            getString("Rec_RqsTrend_PredBelowTarget_Supp2", Array.Empty<object>())
                        }
                    });
                }
            }

            // Prediction Interval Uncertainty Risk (Only relevant if not currently in deficit)
            if (!isCurrentlyInDeficit && predictedRQS >= study.RQSMinimumThreshold && lowerRQS < study.RQSMinimumThreshold)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_RqsTrend_ConfidenceBandRisk_Main", new object[] { minThreshStr }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_RqsTrend_ConfidenceBandRisk_Supp1", new object[] { $"{lowerRQS:F2}" }),
                        getString("Rec_RqsTrend_ConfidenceBandRisk_Supp2", Array.Empty<object>()),
                        getString("Rec_RqsTrend_ConfidenceBandRisk_Supp3", Array.Empty<object>())
                    }
                });
            }

            // =========================================================================
            // 4. DEFAULT STABLE STATUS
            // =========================================================================

            if (recs.Count == 0)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_RqsTrend_Stable_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_RqsTrend_Stable_Supp1", Array.Empty<object>())
                    }
                });
            }

            return recs;
        }

        public static List<Recommendation> GetCapabilityRecommendations(
            ProcessTrendResult result,
            TrendStudy study,
            Func<string, object[], string> getString)
        {
            List<Recommendation> recs = new();

            bool hasUSL = study.USL.HasValue;
            bool hasLSL = study.LSL.HasValue;
            bool hasBothSpecs = hasUSL && hasLSL;

            double betaMean = result.MeanTrend.Beta;
            double absBetaMean = Math.Abs(betaMean);
            double betaStDev = result.StDevTrend.Beta;

            bool highMeanSlope = absBetaMean >= study.CapabilityHighSlopeThreshold;
            bool highStDevSlope = betaStDev >= study.CapabilityHighSlopeThreshold;

            bool highMeanVar = result.MeanTrend.ResidualVariance > study.CapabilityHighVarianceThreshold;
            bool highStDevVar = result.StDevTrend.ResidualVariance > study.CapabilityHighVarianceThreshold;

            // =========================================================================
            // 1. DATA INTEGRITY & STATISTICAL MODEL RELIABILITY
            // =========================================================================

            // Effective Sample Size Check
            if (result.MeanTrend.EffectiveSampleSize < study.CapabilityMinimumEffectiveSampleSize)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Cap_LimitedData_Main", new object[] { result.MeanTrend.EffectiveSampleSize, study.CapabilityMinimumEffectiveSampleSize }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_LimitedData_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_LimitedData_Supp2", Array.Empty<object>())
                    }
                });
            }

            // Prediction Horizon vs Half-Life Assessment
            double daysToPrediction = (study.PredictionDate - result.MeanTrend.BaseDate).TotalDays;
            if (daysToPrediction > 2.0 * study.HalfLife)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Cap_HorizonExceeded_Main", new object[] { $"{daysToPrediction:F0}", $"{study.HalfLife:F0}" }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_HorizonExceeded_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_HorizonExceeded_Supp2", Array.Empty<object>())
                    }
                });
            }

            // Residual Variance Check (Unmodeled Scatter / Instability)
            if (highMeanVar || highStDevVar)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Cap_HighResidualVar_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_HighResidualVar_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_HighResidualVar_Supp2", Array.Empty<object>()),
                        getString("Rec_Cap_HighResidualVar_Supp3", Array.Empty<object>())
                    }
                });
            }

            // R-Squared Linearity Tiers
            double r2 = result.MeanTrend.RSquared;
            string r2Str = $"{r2:F2}";

            if (r2 < 0.30)
            {
                if (highMeanSlope)
                {
                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Required,
                        MainLine = getString("Rec_Cap_LowR2ActiveSlope_Main", new object[] { r2Str }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Cap_LowR2ActiveSlope_Supp1", Array.Empty<object>()),
                            getString("Rec_Cap_LowR2ActiveSlope_Supp2", Array.Empty<object>())
                        }
                    });
                }
                else
                {
                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Cap_NoLinearTrend_Main", new object[] { r2Str }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Cap_NoLinearTrend_Supp1", Array.Empty<object>())
                        }
                    });
                }
            }
            else if (r2 < 0.40)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Cap_LowLinearity_Main", new object[] { r2Str }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_LowLinearity_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_LowLinearity_Supp2", Array.Empty<object>())
                    }
                });
            }
            else if (r2 < 0.60)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Cap_ModLinearity_Main", new object[] { r2Str }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_ModLinearity_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_ModLinearity_Supp2", Array.Empty<object>())
                    }
                });
            }

            // =========================================================================
            // 2. DIAGNOSTIC PROCESS DRIVERS (Mean Drift vs. Variance Expansion)
            // =========================================================================

            bool meanDriftingToRisk = false;
            string specThreatened = "";

            if (hasUSL && !hasLSL && betaMean > study.CapabilityHighSlopeThreshold)
            {
                meanDriftingToRisk = true;
                specThreatened = "USL";
            }
            else if (hasLSL && !hasUSL && betaMean < -study.CapabilityHighSlopeThreshold)
            {
                meanDriftingToRisk = true;
                specThreatened = "LSL";
            }
            else if (hasBothSpecs && highMeanSlope)
            {
                meanDriftingToRisk = true;
                specThreatened = betaMean > 0 ? "USL" : "LSL";
            }

            if (meanDriftingToRisk && !highStDevSlope)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Cap_MeanDrifting_Main", new object[] { specThreatened }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_MeanDrifting_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_MeanDrifting_Supp2", Array.Empty<object>())
                    }
                });
            }
            else if (highStDevSlope && !meanDriftingToRisk)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Cap_VarianceExpanding_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_VarianceExpanding_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_VarianceExpanding_Supp2", Array.Empty<object>())
                    }
                });
            }
            else if (meanDriftingToRisk && highStDevSlope)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Cap_CompoundDrift_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_CompoundDrift_Supp1", new object[] { specThreatened }),
                        getString("Rec_Cap_CompoundDrift_Supp2", Array.Empty<object>()),
                        getString("Rec_Cap_CompoundDrift_Supp3", Array.Empty<object>())
                    }
                });
            }

            // =========================================================================
            // 3. CAPABILITY PROJECTIONS & HORIZON RISK (Ppk)
            // =========================================================================

            double? currentPpk = result.RawPpkSeries.LastOrDefault()?.Value;
            string minThreshStr = $"{study.CapabilityMinimumThreshold:F2}";

            if (currentPpk.HasValue && currentPpk.Value < study.CapabilityMinimumThreshold)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Cap_CurrentPpkBelowMin_Main", new object[] { $"{currentPpk.Value:F2}", minThreshStr }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_CurrentPpkBelowMin_Supp1", Array.Empty<object>()),
                        getString("Rec_Cap_CurrentPpkBelowMin_Supp2", Array.Empty<object>())
                    }
                });
            }

            if (result.PredictedPpk.HasValue)
            {
                double predPpk = result.PredictedPpk.Value;
                string predPpkStr = $"{predPpk:F2}";
                double? lowerPpk = result.PredictedPpkLower;

                // Projected Minimum Breach (When currently compliant)
                if (predPpk < study.CapabilityMinimumThreshold && (!currentPpk.HasValue || currentPpk.Value >= study.CapabilityMinimumThreshold))
                {
                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Required,
                        MainLine = getString("Rec_Cap_PredPpkBreachMin_Main", new object[] { predPpkStr, minThreshStr }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Cap_PredPpkBreachMin_Supp1", new object[] { $"{study.PredictionDate:d}" }),
                            getString("Rec_Cap_PredPpkBreachMin_Supp2", Array.Empty<object>())
                        }
                    });
                }
                // Capability Target Tier Drop
                else if (predPpk < study.CapabilityTargetThreshold && predPpk >= study.CapabilityMinimumThreshold)
                {
                    if (!currentPpk.HasValue || currentPpk.Value >= study.CapabilityTargetThreshold)
                    {
                        recs.Add(new Recommendation
                        {
                            Level = RecommendationLevel.Suggestion,
                            MainLine = getString("Rec_Cap_PredPpkBelowTarget_Main", new object[] { predPpkStr, $"{study.CapabilityTargetThreshold:F2}" }),
                            SupportingLines = new List<string>
                            {
                                getString("Rec_Cap_PredPpkBelowTarget_Supp1", new object[] { minThreshStr }),
                                getString("Rec_Cap_PredPpkBelowTarget_Supp2", Array.Empty<object>())
                            }
                        });
                    }
                }

                // Confidence Band Risk
                if (predPpk >= study.CapabilityMinimumThreshold &&
                    lowerPpk.HasValue &&
                    lowerPpk.Value < study.CapabilityMinimumThreshold)
                {
                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Cap_ConfidenceBandRisk_Main", new object[] { minThreshStr }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Cap_ConfidenceBandRisk_Supp1", new object[] { $"{lowerPpk.Value:F2}" }),
                            getString("Rec_Cap_ConfidenceBandRisk_Supp2", Array.Empty<object>()),
                            getString("Rec_Cap_ConfidenceBandRisk_Supp3", Array.Empty<object>())
                        }
                    });
                }

                // Centering Deficit vs Spread Capacity (Both Specs Only)
                if (hasBothSpecs && result.PredictedPp.HasValue)
                {
                    if (result.PredictedPp.Value >= study.CapabilityMinimumThreshold && predPpk < study.CapabilityMinimumThreshold)
                    {
                        recs.Add(new Recommendation
                        {
                            Level = RecommendationLevel.Required,
                            MainLine = getString("Rec_Cap_CenteringDeficit_Main", new object[] { predPpkStr }),
                            SupportingLines = new List<string>
                            {
                                getString("Rec_Cap_CenteringDeficit_Supp1", new object[] { $"{result.PredictedPp.Value:F2}" }),
                                getString("Rec_Cap_CenteringDeficit_Supp2", Array.Empty<object>())
                            }
                        });
                    }
                }
            }

            // =========================================================================
            // 4. DEFAULT STABLE STATUS
            // =========================================================================

            if (recs.Count == 0)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Cap_TrendStable_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Cap_TrendStable_Supp1", Array.Empty<object>())
                    }
                });
            }

            return recs;
        }
    }


    public static class SuiteRecommendationEngine
    {
        public static List<Recommendation> GetAllRecommendations(
            SuiteStudy study,
            ProcessTrendResult? processTrendResult,
            TrendResult? rqsTrendResult,
            Func<string, object[], string> getString)
        {
            var recommendations = new List<Recommendation>();
            if (study == null) return recommendations;

            // 1. Capability Module Recommendations
            if (study.IsCapabilityEnabled && study.Capability?.Result != null)
            {
                var capRecs = CapabilityRecommendationEngine.GetCapabilityRecommendations(
                    study.Capability.Result,
                    study.Capability,
                    getString);

                if (capRecs != null)
                {
                    recommendations.AddRange(capRecs);
                }
            }

            // 2. RQS Module Recommendations
            if (study.IsRqsEnabled && study.Rqs?.Result != null)
            {
                var rqsRecs = RQSRecommendationEngine.GetRQSRecommendations(study.Rqs.Result, getString);

                if (rqsRecs != null)
                {
                    recommendations.AddRange(rqsRecs);
                }
            }

            // 3. Trend Module Recommendations (Process & RQS Trends)
            if (study.IsTrendEnabled && study.Trend != null)
            {
                // Capability / Process Trend Recommendations
                if (processTrendResult != null)
                {
                    var procTrendRecs = TrendRecommendationEngine.GetCapabilityRecommendations(
                        processTrendResult,
                        study.Trend,
                        getString);

                    if (procTrendRecs != null)
                    {
                        recommendations.AddRange(procTrendRecs);
                    }
                }

                // RQS Trend Recommendations
                if (rqsTrendResult != null)
                {
                    var rqsTrendRecs = TrendRecommendationEngine.GenerateRQSRecommendations(
                        rqsTrendResult,
                        study.Trend,
                        getString);

                    if (rqsTrendRecs != null)
                    {
                        recommendations.AddRange(rqsTrendRecs);
                    }
                }
            }

            // 4. Sort: Prioritize Required items first, then Suggestions
            return recommendations
                .OrderByDescending(r => r.Level == RecommendationLevel.Required)
                .ToList();
        }
    }


    public static class GageRrRecommendationEngine
    {
        public static List<Recommendation> GetGageRrRecommendations(
            GageRrResult result,
            GageRrStudy study,
            Func<string, object[], string> getString)
        {
            var recs = new List<Recommendation>();

            if (result == null || study == null)
                return recs;

            // Extract baseline parameters
            double percentGrrStudyVar = result.PercentGageRrStudyVar;
            double targetThreshold = study.TargetThreshold;
            double minThreshold = study.MinimumThreshold;

            // Extract variance component rows
            var gageRow = result.VarianceComponents.FirstOrDefault(r => r.Source.Trim() == "Total Gage R&R");
            var evRow = result.VarianceComponents.FirstOrDefault(r => r.Source.Trim() == "Repeatability");
            var avRow = result.VarianceComponents.FirstOrDefault(r => r.Source.Trim() == "Reproducibility");
            var opRow = result.VarianceComponents.FirstOrDefault(r => r.Source.Trim() == "Operator");
            var interactRow = result.VarianceComponents.FirstOrDefault(r => r.Source.Trim() == "Operator*Part");

            double? percentGrrTolerance = gageRow?.PercentTolerance;
            bool hasSpecLimits = study.USL.HasValue && study.LSL.HasValue;

            double vcGageRr = gageRow?.VarComp ?? (result.TotalGageRrStdDev * result.TotalGageRrStdDev);
            double vcEv = evRow?.VarComp ?? 0.0;
            double vcAv = avRow?.VarComp ?? 0.0;
            double vcOp = opRow?.VarComp ?? 0.0;
            double vcInteract = interactRow?.VarComp ?? 0.0;

            // 1. Overall Acceptance & Specification Duality
            EvaluateAcceptanceAndDuality(recs, percentGrrStudyVar, percentGrrTolerance, targetThreshold, minThreshold, hasSpecLimits, getString);

            // 2. Physical Root-Cause Variance Isolation (EV vs AV vs Interaction)
            EvaluateVarianceComponents(recs, percentGrrStudyVar, targetThreshold, vcGageRr, vcEv, vcAv, vcOp, vcInteract, result.IsInteractionPooled, getString);

            // 3. Granular Operator Diagnostics (Bias Offset & Inconsistency)
            EvaluateOperatorDiagnostics(recs, study, vcEv, getString);

            // 4. Repetition & Temporal Diagnostics (Drift, Warm-Up, Fatigue)
            EvaluateTrialDiagnostics(recs, study, result.TotalGageRrStdDev, getString);

            // 5. Discrimination & Resolution (ndc)
            EvaluateDiscrimination(recs, result.NumberOfDistinctCategories, result.NdcTolerance, getString);

            // 6. SPC Chart Sensitivity & Statistical Model Audits
            EvaluateControlChartsAndModel(recs, result, study, getString);

            // 7. Statistical Uncertainty & Confidence Interval Diagnostics
            EvaluateUncertaintyAndConfidence(recs, result, targetThreshold, minThreshold, getString);

            return recs;
        }


        private static void EvaluateAcceptanceAndDuality(
            List<Recommendation> recs,
            double percentGrrStudyVar,
            double? percentGrrTolerance,
            double targetThreshold,
            double minThreshold,
            bool hasSpecLimits,
            Func<string, object[], string> getString)
        {
            string pGrrVarStr = $"{percentGrrStudyVar:F2}";
            string targetThreshStr = $"{targetThreshold:F1}";
            string minThreshStr = $"{minThreshold:F1}";

            // --- Overall Acceptance Status ---
            if (percentGrrStudyVar <= targetThreshold)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Gage_Acceptable_Main", new object[] { pGrrVarStr, targetThreshStr }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_Acceptable_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_Acceptable_Supp2", Array.Empty<object>())
                    }
                });
            }
            else if (percentGrrStudyVar <= minThreshold)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Gage_Marginal_Main", new object[] { pGrrVarStr, targetThreshStr, minThreshStr }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_Marginal_Supp1", new object[] { pGrrVarStr }),
                        getString("Rec_Gage_Marginal_Supp2", Array.Empty<object>())
                    }
                });
            }
            else
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Gage_Unacceptable_Main", new object[] { pGrrVarStr, minThreshStr }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_Unacceptable_Supp1", new object[] { pGrrVarStr }),
                        getString("Rec_Gage_Unacceptable_Supp2", Array.Empty<object>())
                    }
                });
            }

            // --- Process Variation vs. Spec Tolerance Duality ---
            if (hasSpecLimits && percentGrrTolerance.HasValue)
            {
                string pGrrTolStr = $"{percentGrrTolerance.Value:F2}";

                if (percentGrrStudyVar > minThreshold && percentGrrTolerance.Value <= targetThreshold)
                {
                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Gage_DualityStudyBadSpecGood_Main", new object[] { pGrrVarStr, pGrrTolStr }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Gage_DualityStudyBadSpecGood_Supp1", Array.Empty<object>()),
                            getString("Rec_Gage_DualityStudyBadSpecGood_Supp2", Array.Empty<object>())
                        }
                    });
                }
                else if (percentGrrStudyVar <= targetThreshold && percentGrrTolerance.Value > minThreshold)
                {
                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Required,
                        MainLine = getString("Rec_Gage_DualityStudyGoodSpecBad_Main", new object[] { pGrrTolStr, minThreshStr }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Gage_DualityStudyGoodSpecBad_Supp1", new object[] { pGrrTolStr }),
                            getString("Rec_Gage_DualityStudyGoodSpecBad_Supp2", Array.Empty<object>())
                        }
                    });
                }
            }
            else if (!hasSpecLimits)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Gage_NoSpecLimits_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_NoSpecLimits_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_NoSpecLimits_Supp2", Array.Empty<object>())
                    }
                });
            }
        }

        private static void EvaluateVarianceComponents(
            List<Recommendation> recs,
            double percentGrrStudyVar,
            double targetThreshold,
            double vcGageRr,
            double vcEv,
            double vcAv,
            double vcOp,
            double vcInteract,
            bool isInteractionPooled,
            Func<string, object[], string> getString)
        {
            // Only execute physical root-cause diagnostics if overall %GRR exceeds target
            if (percentGrrStudyVar <= targetThreshold || vcGageRr <= 0)
                return;

            double evRatio = vcEv / vcGageRr;
            double avRatio = vcAv / vcGageRr;

            if (evRatio > 0.60)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Gage_EvDominated_Main", new object[] { $"{evRatio * 100:F1}" }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_EvDominated_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_EvDominated_Supp2", Array.Empty<object>())
                    }
                });
            }
            else if (avRatio > 0.60)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Gage_AvDominated_Main", new object[] { $"{avRatio * 100:F1}" }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_AvDominated_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_AvDominated_Supp2", Array.Empty<object>())
                    }
                });
            }
            else if (evRatio >= 0.40 && avRatio >= 0.40)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Gage_CoDominant_Main", Array.Empty<object>()),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_CoDominant_Supp1", new object[] { $"{evRatio * 100:F1}", $"{avRatio * 100:F1}" }),
                        getString("Rec_Gage_CoDominant_Supp2", Array.Empty<object>())
                    }
                });
            }

            // Operator x Part Interaction check
            if (!isInteractionPooled && vcAv > 0 && (vcInteract / vcAv) > 0.50)
            {
                double interactPctOfAv = (vcInteract / vcAv) * 100.0;
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Gage_Interaction_Main", new object[] { $"{interactPctOfAv:F1}" }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_Interaction_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_Interaction_Supp2", Array.Empty<object>())
                    }
                });
            }
        }

        private static void EvaluateOperatorDiagnostics(
            List<Recommendation> recs,
            GageRrStudy study,
            double vcEv,
            Func<string, object[], string> getString)
        {
            if (study.Measurements == null || !study.Measurements.Any())
                return;

            var opGroups = study.Measurements.GroupBy(m => m.Operator).ToList();
            if (opGroups.Count <= 1)
                return;

            double grandMean = study.Measurements.Average(m => m.Value);
            double sdRepeatability = Math.Sqrt(vcEv);

            var opStats = opGroups.Select(g =>
            {
                var partVariances = g.GroupBy(m => m.Part).Select(pg =>
                {
                    var vals = pg.Select(m => m.Value).ToList();
                    if (vals.Count <= 1) return 0.0;
                    double mean = vals.Average();
                    return vals.Sum(v => Math.Pow(v - mean, 2)) / (vals.Count - 1);
                }).ToList();

                return new
                {
                    Operator = g.Key,
                    Mean = g.Average(m => m.Value),
                    AveragePartVariance = partVariances.Any() ? partVariances.Average() : 0.0
                };
            }).ToList();

            // 1. Operator Systematic Shift / Bias Test
            int repsPerOp = study.NumParts * study.NumRepetitions;
            double seOpMean = (repsPerOp > 0 && sdRepeatability > 0)
                ? sdRepeatability / Math.Sqrt(repsPerOp)
                : 0.0;

            if (seOpMean > 0)
            {
                var biasedOp = opStats.FirstOrDefault(op => Math.Abs(op.Mean - grandMean) > 2.0 * seOpMean);
                if (biasedOp != null)
                {
                    double diff = biasedOp.Mean - grandMean;
                    string direction = diff > 0 ? "above" : "below";

                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Suggestion,
                        MainLine = getString("Rec_Gage_OpBias_Main", new object[] { biasedOp.Operator }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Gage_OpBias_Supp1", new object[] { $"{Math.Abs(diff):F4}", direction }),
                            getString("Rec_Gage_OpBias_Supp2", Array.Empty<object>()),
                            getString("Rec_Gage_OpBias_Supp3", Array.Empty<object>())
                        }
                    });
                }
            }

            // 2. Operator Inconsistency (Repeatability Outlier) Test
            double groupAvgVar = opStats.Average(op => op.AveragePartVariance);
            if (groupAvgVar > 0)
            {
                var inconsistentOp = opStats.FirstOrDefault(op => op.AveragePartVariance > 2.2 * groupAvgVar);
                if (inconsistentOp != null)
                {
                    double ratio = inconsistentOp.AveragePartVariance / groupAvgVar;
                    recs.Add(new Recommendation
                    {
                        Level = RecommendationLevel.Required,
                        MainLine = getString("Rec_Gage_OpInconsistency_Main", new object[] { inconsistentOp.Operator }),
                        SupportingLines = new List<string>
                        {
                            getString("Rec_Gage_OpInconsistency_Supp1", new object[] { $"{ratio:F1}" }),
                            getString("Rec_Gage_OpInconsistency_Supp2", Array.Empty<object>()),
                            getString("Rec_Gage_OpInconsistency_Supp3", Array.Empty<object>())
                        }
                    });
                }
            }
        }

        private static void EvaluateTrialDiagnostics(
            List<Recommendation> recs,
            GageRrStudy study,
            double totalGageRrStdDev,
            Func<string, object[], string> getString)
        {
            if (study.Measurements == null || study.NumRepetitions < 2)
                return;

            var trialGroups = study.Measurements
                .GroupBy(m => m.Trial)
                .OrderBy(g => g.Key)
                .ToList();

            if (trialGroups.Count < 2)
                return;

            var trialStats = trialGroups.Select(g =>
            {
                var vals = g.Select(m => m.Value).ToList();
                double mean = vals.Average();
                double variance = vals.Count > 1
                    ? vals.Sum(v => Math.Pow(v - mean, 2)) / (vals.Count - 1)
                    : 0.0;
                return new { Trial = g.Key, Mean = mean, Variance = variance };
            }).ToList();

            // Check for Monotonic Measurement Drift
            bool isStrictlyIncreasing = true;
            bool isStrictlyDecreasing = true;

            for (int i = 0; i < trialStats.Count - 1; i++)
            {
                if (trialStats[i + 1].Mean <= trialStats[i].Mean) isStrictlyIncreasing = false;
                if (trialStats[i + 1].Mean >= trialStats[i].Mean) isStrictlyDecreasing = false;
            }

            double totalDelta = Math.Abs(trialStats.Last().Mean - trialStats.First().Mean);
            double thresholdDelta = totalGageRrStdDev > 0 ? 0.5 * totalGageRrStdDev : 0.001;

            if ((isStrictlyIncreasing || isStrictlyDecreasing) && totalDelta > thresholdDelta)
            {
                string direction = isStrictlyIncreasing ? "ascending" : "descending";
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Gage_TrialDrift_Main", new object[] { direction }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_TrialDrift_Supp1", new object[] { $"{totalDelta:F4}", trialStats.First().Trial, trialStats.Last().Trial }),
                        getString("Rec_Gage_TrialDrift_Supp2", Array.Empty<object>()),
                        getString("Rec_Gage_TrialDrift_Supp3", Array.Empty<object>())
                    }
                });
            }

            // Check for Trial Variance Inflation (Fatigue or Loosening)
            double firstTrialVar = trialStats.First().Variance;
            double lastTrialVar = trialStats.Last().Variance;

            if (firstTrialVar > 0 && (lastTrialVar / firstTrialVar) > 2.5)
            {
                double varRatio = lastTrialVar / firstTrialVar;
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Gage_TrialVarInflation_Main", new object[] { $"{varRatio:F1}" }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_TrialVarInflation_Supp1", new object[] { trialStats.Last().Trial, trialStats.First().Trial }),
                        getString("Rec_Gage_TrialVarInflation_Supp2", Array.Empty<object>()),
                        getString("Rec_Gage_TrialVarInflation_Supp3", Array.Empty<object>())
                    }
                });
            }
        }

        private static void EvaluateDiscrimination(
            List<Recommendation> recs,
            int ndcProcess,
            int? ndcTolerance,
            Func<string, object[], string> getString)
        {
            if (ndcProcess < 5 && (!ndcTolerance.HasValue || ndcTolerance.Value >= 5))
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Gage_PoorProcessNdc_Main", new object[] { ndcProcess }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_PoorProcessNdc_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_PoorProcessNdc_Supp2", Array.Empty<object>()),
                        getString("Rec_Gage_PoorProcessNdc_Supp3", Array.Empty<object>())
                    }
                });
            }
            else if (ndcProcess < 5 && ndcTolerance.HasValue && ndcTolerance.Value < 5)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Gage_SevereResolutionDeficit_Main", new object[] { ndcProcess, ndcTolerance.Value }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_SevereResolutionDeficit_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_SevereResolutionDeficit_Supp2", Array.Empty<object>()),
                        getString("Rec_Gage_SevereResolutionDeficit_Supp3", Array.Empty<object>())
                    }
                });
            }
        }

        private static void EvaluateControlChartsAndModel(
            List<Recommendation> recs,
            GageRrResult result,
            GageRrStudy study,
            Func<string, object[], string> getString)
        {
            // X-Bar Sensitivity Diagnostic
            if (result.ControlLimits != null && result.ControlLimits.PercentXBarOutOfControl < 50.0)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Gage_LowXBarSensitivity_Main", new object[] { $"{result.ControlLimits.PercentXBarOutOfControl:F1}" }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_LowXBarSensitivity_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_LowXBarSensitivity_Supp2", Array.Empty<object>()),
                        getString("Rec_Gage_LowXBarSensitivity_Supp3", Array.Empty<object>())
                    }
                });
            }

            // R-Chart Special Cause Outliers
            if (result.SubgroupPoints != null && result.SubgroupPoints.Any(p => p.IsRangeOutOfControl))
            {
                int count = result.SubgroupPoints.Count(p => p.IsRangeOutOfControl);
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Gage_ROutOfControl_Main", new object[] { count }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_ROutOfControl_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_ROutOfControl_Supp2", Array.Empty<object>())
                    }
                });
            }

            // Statistical Power Warning (df < 15)
            var eqAnova = result.AnovaTable?.FirstOrDefault(r => r.Source.Contains("Repeatability") || r.Source.Contains("Equipment"));
            if (eqAnova != null && eqAnova.DegreesOfFreedom < 15)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Gage_LowDegreesOfFreedom_Main", new object[] { eqAnova.DegreesOfFreedom }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_LowDegreesOfFreedom_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_LowDegreesOfFreedom_Supp2", Array.Empty<object>())
                    }
                });
            }

            // Interaction Pooling Audit Note
            if (result.IsInteractionPooled && result.StudyType == GageRrType.Crossed)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Gage_InteractionPooled_Main", new object[] { $"{result.AlphaPoolingThreshold:F2}" }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_InteractionPooled_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_InteractionPooled_Supp2", Array.Empty<object>())
                    }
                });
            }
        }

        private static void EvaluateUncertaintyAndConfidence(
            List<Recommendation> recs,
            GageRrResult result,
            double targetThreshold,
            double minThreshold,
            Func<string, object[], string> getString)
        {
            if (!result.PercentGageRrLowerCi.HasValue || !result.PercentGageRrUpperCi.HasValue)
                return;

            double lowerCi = result.PercentGageRrLowerCi.Value;
            double upperCi = result.PercentGageRrUpperCi.Value;
            double pointEstimate = result.PercentGageRrStudyVar;
            double ciWidth = upperCi - lowerCi;

            string lowerCiStr = $"{lowerCi:F1}";
            string upperCiStr = $"{upperCi:F1}";
            string pointEstStr = $"{pointEstimate:F1}";
            string targetThreshStr = $"{targetThreshold:F0}";
            string minThreshStr = $"{minThreshold:F0}";

            // 1. False Security / Threshold Crossing Risk
            if (pointEstimate <= minThreshold && upperCi > minThreshold)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Required,
                    MainLine = getString("Rec_Gage_FalseApprovalRisk_Main", new object[] { minThreshStr, lowerCiStr, upperCiStr }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_FalseApprovalRisk_Supp1", new object[] { pointEstStr }),
                        getString("Rec_Gage_FalseApprovalRisk_Supp2", Array.Empty<object>()),
                        getString("Rec_Gage_FalseApprovalRisk_Supp3", Array.Empty<object>())
                    }
                });
            }

            // 2. Wide Margin of Error / Inconclusive Study
            if (ciWidth > 20.0)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Gage_ImpreciseStudy_Main", new object[] { $"{ciWidth / 2.0:F1}", lowerCiStr, upperCiStr }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_ImpreciseStudy_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_ImpreciseStudy_Supp2", Array.Empty<object>())
                    }
                });
            }

            // 3. Definitive High-Confidence Clearance
            if (upperCi <= targetThreshold)
            {
                recs.Add(new Recommendation
                {
                    Level = RecommendationLevel.Suggestion,
                    MainLine = getString("Rec_Gage_HighConfidenceClearance_Main", new object[] { targetThreshStr, lowerCiStr, upperCiStr }),
                    SupportingLines = new List<string>
                    {
                        getString("Rec_Gage_HighConfidenceClearance_Supp1", Array.Empty<object>()),
                        getString("Rec_Gage_HighConfidenceClearance_Supp2", Array.Empty<object>())
                    }
                });
            }
        }
    }
}