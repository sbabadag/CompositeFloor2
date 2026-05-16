using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EU_CompositeFloor.Core.Models;

namespace EU_CompositeFloor.Core.Design
{
    public sealed class CompositeFloorDesignEngine
    {
        private const double MinAppliedAction = 0.01;

        private static readonly Regex ProfileSerialRegex = new Regex(@"\d+", RegexOptions.Compiled);

        public CompositeDesignResult Design(CompositeDesignInput input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            var section = ProfileGeometryCatalog.Resolve(input.ProfileName, input.ProfileFamily);
            var materials = DesignValueParser.ParseMaterials(
                input.SteelGrade,
                input.ConcreteGrade,
                input.ConcreteStrengthMpa);

            var useComposite = input.UseCompositeAction &&
                               input.Mode != CompositeDesignMode.DesignNonComposite;

            var concreteAboveDeck = Eurocode4CompositeCalculator.ConcreteAboveDeckMm(
                input.ConcreteSlabThicknessMm,
                input.DeckThicknessMm,
                input.RibDepthMm);

            var beff = Eurocode4CompositeCalculator.CalculateEffectiveWidthMm(
                input.SpanMm,
                input.EffectiveSlabWidthMm);

            var studResistance = Eurocode4CompositeCalculator.StudShearResistanceKn(
                input.ShearStudDiameterMm,
                input.StudUltimateStrengthMpa,
                concreteAboveDeck,
                beff,
                materials.ConcreteCylinderStrengthMpa,
                input.PartialFactorGammaV);

            var studsHalf = Eurocode4CompositeCalculator.StudsPerHalfSpan(
                input.SpanMm,
                input.ShearStudSpacingMm);

            var eta = useComposite
                ? Eurocode4CompositeCalculator.DegreeOfShearConnection(
                    studsHalf,
                    studResistance,
                    materials.ConcreteDesignStrengthMpa,
                    beff,
                    concreteAboveDeck,
                    section.AreaMm2,
                    materials.SteelYieldStrengthMpa)
                : 0.0;

            double steelTension;
            double concreteCompression;
            double steelCompression;
            double momentResistance;

            if (useComposite)
            {
                momentResistance = Eurocode4CompositeCalculator.CompositePlasticMomentKnm(
                    section,
                    materials,
                    beff,
                    concreteAboveDeck,
                    eta,
                    input.PartialFactorGammaM0,
                    input.PartialFactorGammaC,
                    out steelTension,
                    out concreteCompression,
                    out steelCompression);
            }
            else
            {
                momentResistance = Eurocode4CompositeCalculator.SteelPlasticMomentKnm(
                    section,
                    materials,
                    input.PartialFactorGammaM0);
                steelTension = section.AreaMm2 * materials.SteelYieldStrengthMpa / 1000.0;
                concreteCompression = 0.0;
                steelCompression = 0.0;
            }

            var shearResistance = Eurocode4CompositeCalculator.ShearResistanceKn(
                section,
                materials,
                input.PartialFactorGammaM0);

            var appliedMoment = Math.Abs(input.AppliedMomentKnm);
            var appliedShear = Math.Abs(input.AppliedShearKn);
            var deflectionLimit = Eurocode4CompositeCalculator.DeflectionLimitMm(input.SpanMm);
            var appliedDeflection = Math.Abs(input.AppliedDeflectionMm - input.CamberMm);

            var utilMoment = appliedMoment > 0 && momentResistance > 0
                ? appliedMoment / momentResistance
                : 0.0;

            var utilShear = appliedShear > 0 && shearResistance > 0
                ? appliedShear / shearResistance
                : 0.0;

            var utilDeflection = appliedDeflection > 0 && deflectionLimit > 0
                ? appliedDeflection / deflectionLimit
                : 0.0;

            var utilSpanDepth = input.SuppressSpanDepthCheck
                ? 0.0
                : Eurocode4CompositeCalculator.SpanDepthUtilization(
                    input.SpanMm,
                    section.HeightMm,
                    useComposite ? 24.0 : 20.0);

            var governing = input.SuppressSpanDepthCheck
                ? Math.Max(Math.Max(utilMoment, utilShear), utilDeflection)
                : Math.Max(Math.Max(utilMoment, utilShear), Math.Max(utilDeflection, utilSpanDepth));

            var failures = new List<string>();
            string governingCheck = "—";

            if (!HasAppliedActions(input))
            {
                failures.Add("No applied forces from analysis (refresh Robot results or select a ULS combination).");
            }

            if (utilMoment >= 1.0)
            {
                failures.Add("Bending resistance");
            }

            if (utilShear >= 1.0)
            {
                failures.Add("Shear resistance");
            }

            if (utilDeflection >= 1.0)
            {
                failures.Add("Deflection");
            }

            if (!input.SuppressSpanDepthCheck && utilSpanDepth >= 1.0)
            {
                failures.Add("Span/depth ratio");
            }

            if (governing == utilMoment)
            {
                governingCheck = "Bending";
            }
            else if (governing == utilShear)
            {
                governingCheck = "Shear";
            }
            else if (governing == utilDeflection)
            {
                governingCheck = "Deflection";
            }
            else if (!input.SuppressSpanDepthCheck && governing == utilSpanDepth)
            {
                governingCheck = "Span/depth";
            }

            var failureMode = governing < 1.0
                ? input.SuppressSpanDepthCheck
                    ? "Within capacity (L/h ignored)"
                    : "Within capacity"
                : governingCheck == "Bending"
                    ? "Plastic bending"
                    : governingCheck;

            var weightKg = Eurocode4CompositeCalculator.EstimateSteelWeightKg(section, input.SpanMm);
            var cost = weightKg * 1.85 + studsHalf * 2.0 * 4.5;

            return new CompositeDesignResult
            {
                ProfileName = section.Name,
                IsCompositeDesign = useComposite,
                Passed = HasAppliedActions(input) && governing <= 1.0 && failures.Count == 0,
                AppliedMomentKnm = appliedMoment,
                AppliedShearKn = appliedShear,
                MomentResistanceKnm = momentResistance,
                DesignMoment09Knm = 0.9 * momentResistance,
                ShearResistanceKn = shearResistance,
                DegreeOfShearConnection = eta,
                StudsPerHalfSpan = studsHalf,
                StudResistanceKn = studResistance,
                SteelTensionKn = steelTension,
                ConcreteCompressionKn = concreteCompression,
                SteelCompressionKn = steelCompression,
                UtilizationMoment = utilMoment,
                UtilizationShear = utilShear,
                UtilizationDeflection = utilDeflection,
                UtilizationSpanDepth = utilSpanDepth,
                GoverningUtilization = governing,
                GoverningCheck = governingCheck,
                FailureMode = failureMode,
                Failures = failures,
                CostEstimate = cost,
                EffectiveWidthMm = beff,
                ConcreteAboveDeckMm = concreteAboveDeck,
                SectionAreaMm2 = section.AreaMm2,
                SectionInertiaMm4 = section.InertiaYMm4,
                SectionModulusMm3 = section.PlasticModulusYMm3
            };
        }

        /// <summary>
        /// Returns the lightest (smallest serial) section that passes all checks.
        /// </summary>
        public CompositeDesignResult PickBestSection(
            CompositeDesignInput template,
            IEnumerable<SteelProfileInfo> candidates)
        {
            if (template == null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            if (!HasAppliedActions(template))
            {
                var noForces = Design(template);
                noForces.Passed = false;
                if (!noForces.Failures.Contains("No applied forces from analysis (refresh Robot results or select a ULS combination)."))
                {
                    noForces.Failures.Add("No applied forces from analysis (refresh Robot results or select a ULS combination).");
                }

                return noForces;
            }

            var ordered = (candidates ?? Enumerable.Empty<SteelProfileInfo>())
                .OrderBy(p => EstimateProfileWeightKg(p, template.SpanMm))
                .ThenBy(p => p.Family)
                .ThenBy(GetProfileSerial)
                .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (ordered.Count == 0)
            {
                return Design(template);
            }

            CompositeDesignResult bestFailed = null;

            foreach (var profile in ordered)
            {
                var trial = CloneInput(template);
                trial.ProfileName = profile.Name;
                trial.ProfileFamily = profile.Family;
                trial.Mode = CompositeDesignMode.PickBestSection;

                var result = Design(trial);
                if (result.Passed)
                {
                    return result;
                }

                if (bestFailed == null || result.GoverningUtilization < bestFailed.GoverningUtilization)
                {
                    bestFailed = result;
                }
            }

            return bestFailed ?? Design(template);
        }

        private static bool HasAppliedActions(CompositeDesignInput input) =>
            input.AppliedMomentKnm >= MinAppliedAction ||
            input.AppliedShearKn >= MinAppliedAction ||
            input.AppliedDeflectionMm >= MinAppliedAction;

        private static double EstimateProfileWeightKg(SteelProfileInfo profile, double spanMm)
        {
            var section = ProfileGeometryCatalog.Resolve(profile.Name, profile.Family);
            return Eurocode4CompositeCalculator.EstimateSteelWeightKg(section, spanMm);
        }

        private static int GetProfileSerial(SteelProfileInfo profile)
        {
            var match = ProfileSerialRegex.Match(profile?.Name ?? string.Empty);
            return match.Success && int.TryParse(match.Value, out var serial) ? serial : int.MaxValue;
        }

        private static CompositeDesignInput CloneInput(CompositeDesignInput source)
        {
            return new CompositeDesignInput
            {
                ProfileName = source.ProfileName,
                ProfileFamily = source.ProfileFamily,
                Mode = source.Mode,
                SpanMm = source.SpanMm,
                EffectiveSlabWidthMm = source.EffectiveSlabWidthMm,
                ConcreteSlabThicknessMm = source.ConcreteSlabThicknessMm,
                DeckThicknessMm = source.DeckThicknessMm,
                RibDepthMm = source.RibDepthMm,
                SteelGrade = source.SteelGrade,
                ConcreteGrade = source.ConcreteGrade,
                ConcreteStrengthMpa = source.ConcreteStrengthMpa,
                ShearStudDiameterMm = source.ShearStudDiameterMm,
                ShearStudSpacingMm = source.ShearStudSpacingMm,
                StudUltimateStrengthMpa = source.StudUltimateStrengthMpa,
                AppliedMomentKnm = source.AppliedMomentKnm,
                AppliedShearKn = source.AppliedShearKn,
                AppliedDeflectionMm = source.AppliedDeflectionMm,
                CamberMm = source.CamberMm,
                UseCompositeAction = source.UseCompositeAction,
                SuppressSpanDepthCheck = source.SuppressSpanDepthCheck,
                PartialFactorGammaM0 = source.PartialFactorGammaM0,
                PartialFactorGammaC = source.PartialFactorGammaC,
                PartialFactorGammaV = source.PartialFactorGammaV
            };
        }
    }
}
