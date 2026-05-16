using System;

namespace EU_CompositeFloor.Core.Design
{
    /// <summary>
    /// Simplified EN 1994-1-1 composite beam resistance and utilisation checks.
    /// </summary>
    internal static class Eurocode4CompositeCalculator
    {
        public static double CalculateEffectiveWidthMm(double spanMm, double availableWidthMm)
        {
            var perSide = Math.Min(spanMm / 8.0, availableWidthMm / 2.0);
            return Math.Max(perSide * 2.0, 0.0);
        }

        public static double ConcreteAboveDeckMm(double totalThicknessMm, double deckThicknessMm, double ribDepthMm)
        {
            return Math.Max(totalThicknessMm - deckThicknessMm - 0.5 * ribDepthMm, 40.0);
        }

        public static double StudShearResistanceKn(
            double diameterMm,
            double fuMpa,
            double concreteAboveDeckMm,
            double beffMm,
            double fckMpa,
            double gammaV)
        {
            var areaMm2 = Math.PI * diameterMm * diameterMm / 4.0;
            var steelComponent = 0.8 * fuMpa * areaMm2 / 1000.0 / gammaV;
            var concreteComponent = 0.04 * areaMm2 * Math.Sqrt(22000.0 * Math.Pow(fckMpa / 10.0, 0.3) * fckMpa) / 1000.0 / gammaV;
            var deckReduction = concreteAboveDeckMm < 60.0 ? 0.85 : 1.0;
            return Math.Min(steelComponent, concreteComponent) * deckReduction;
        }

        public static int StudsPerHalfSpan(double spanMm, double spacingMm)
        {
            if (spacingMm <= 0)
            {
                return 0;
            }

            return Math.Max(1, (int)Math.Ceiling(spanMm / 2.0 / spacingMm));
        }

        public static double DegreeOfShearConnection(
            int studsPerHalfSpan,
            double studResistanceKn,
            double concreteDesignStrengthMpa,
            double beffMm,
            double concreteAboveDeckMm,
            double steelAreaMm2,
            double steelYieldMpa)
        {
            var ncPl = 0.85 * concreteDesignStrengthMpa * beffMm * concreteAboveDeckMm / 1000.0;
            var ncSteel = steelAreaMm2 * steelYieldMpa / 1000.0;
            var ncAvailable = Math.Min(ncPl, ncSteel);

            if (ncAvailable <= 0)
            {
                return 0.0;
            }

            var ncProvided = studsPerHalfSpan * 2.0 * studResistanceKn;
            return Math.Min(1.0, ncProvided / ncAvailable);
        }

        public static double SteelPlasticMomentKnm(
            SteelSectionGeometry section,
            MaterialProperties materials,
            double gammaM0)
        {
            return section.PlasticModulusYMm3 * materials.SteelYieldStrengthMpa / gammaM0 / 1e6;
        }

        public static double CompositePlasticMomentKnm(
            SteelSectionGeometry section,
            MaterialProperties materials,
            double beffMm,
            double concreteAboveDeckMm,
            double eta,
            double gammaM0,
            double gammaC,
            out double steelTensionKn,
            out double concreteCompressionKn,
            out double steelCompressionKn)
        {
            var fy = materials.SteelYieldStrengthMpa;
            var fcd = materials.ConcreteDesignStrengthMpa;
            var ha = section.HeightMm;
            var hf = concreteAboveDeckMm;
            var etaClamped = Math.Max(0.0, Math.Min(1.0, eta));

            var nA = section.AreaMm2 * fy / 1000.0;
            var nC = 0.85 * fcd * beffMm * hf / 1000.0;
            var nAct = Math.Min(nA, nC) * etaClamped;

            steelTensionKn = Math.Max(0.0, nA - nAct);
            concreteCompressionKn = nAct;
            steelCompressionKn = Math.Max(0.0, nAct - nA);

            var leverArmMm = ha / 2.0 + hf / 2.0;
            var mpSteelOnly = SteelPlasticMomentKnm(section, materials, gammaM0);
            var mpFullInteraction = mpSteelOnly + Math.Min(nA, nC) * leverArmMm / 1000.0 / gammaM0;
            var mpPartial = mpSteelOnly + etaClamped * (mpFullInteraction - mpSteelOnly);
            var mpCap = mpSteelOnly * (1.0 + 0.35 * etaClamped);

            var moment = Math.Min(mpPartial, mpCap);
            if (double.IsNaN(moment) || double.IsInfinity(moment) || moment <= 0)
            {
                return mpSteelOnly;
            }

            return moment;
        }

        public static double ShearResistanceKn(SteelSectionGeometry section, MaterialProperties materials, double gammaM0)
        {
            var av = section.ClearWebHeightMm * section.WebThicknessMm;
            return av * (materials.SteelYieldStrengthMpa / Math.Sqrt(3.0)) / gammaM0 / 1000.0;
        }

        public static double DeflectionLimitMm(double spanMm, double limitFactor = 250.0)
        {
            return spanMm / limitFactor;
        }

        public static double SpanDepthUtilization(double spanMm, double totalDepthMm, double limit = 20.0)
        {
            if (totalDepthMm <= 0)
            {
                return 999.0;
            }

            return (spanMm / totalDepthMm) / limit;
        }

        public static double EstimateSteelWeightKg(SteelSectionGeometry section, double spanMm)
        {
            return section.AreaMm2 * spanMm * 7.85e-6;
        }
    }
}
