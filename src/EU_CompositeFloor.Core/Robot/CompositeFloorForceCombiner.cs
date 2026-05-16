using System;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Linear superposition of bar force samples for plugin load combinations.
    /// </summary>
    public static class CompositeFloorForceCombiner
    {
        public sealed class CombinedEnvelope
        {
            public double VminKn { get; set; }
            public double VmaxKn { get; set; }
            public double MminKnm { get; set; }
            public double MmaxKnm { get; set; }
            public double DeltaMinMm { get; set; }
            public double DeltaMaxMm { get; set; }
            public double VminPositionM { get; set; }
            public double VmaxPositionM { get; set; }
            public double MminPositionM { get; set; }
            public double MmaxPositionM { get; set; }
            public double DeltaMinPositionM { get; set; }
            public double DeltaMaxPositionM { get; set; }
        }

        public static CombinedEnvelope Combine(
            double[] momentPermanent,
            double[] momentVariable,
            double[] shearPermanent,
            double[] shearVariable,
            double[] deflectionPermanent,
            double[] deflectionVariable,
            double[] positionsM,
            double gammaG,
            double gammaQ,
            double deflectionGammaG,
            double deflectionGammaQ)
        {
            if (positionsM == null || positionsM.Length == 0)
            {
                throw new ArgumentException("Sample positions are required.", nameof(positionsM));
            }

            var n = positionsM.Length;
            EnsureLength(momentPermanent, n, nameof(momentPermanent));
            EnsureLength(momentVariable, n, nameof(momentVariable));
            EnsureLength(shearPermanent, n, nameof(shearPermanent));
            EnsureLength(shearVariable, n, nameof(shearVariable));
            EnsureLength(deflectionPermanent, n, nameof(deflectionPermanent));
            EnsureLength(deflectionVariable, n, nameof(deflectionVariable));

            var result = new CombinedEnvelope();
            var initialized = false;

            for (var i = 0; i < n; i++)
            {
                var m = gammaG * momentPermanent[i] + gammaQ * momentVariable[i];
                var v = gammaG * shearPermanent[i] + gammaQ * shearVariable[i];
                var d = deflectionGammaG * deflectionPermanent[i] + deflectionGammaQ * deflectionVariable[i];
                var x = positionsM[i];

                if (!initialized)
                {
                    result.MminKnm = result.MmaxKnm = m;
                    result.VminKn = result.VmaxKn = v;
                    result.DeltaMinMm = result.DeltaMaxMm = d;
                    result.MminPositionM = result.MmaxPositionM = x;
                    result.VminPositionM = result.VmaxPositionM = x;
                    result.DeltaMinPositionM = result.DeltaMaxPositionM = x;
                    initialized = true;
                    continue;
                }

                if (m < result.MminKnm) { result.MminKnm = m; result.MminPositionM = x; }
                if (m > result.MmaxKnm) { result.MmaxKnm = m; result.MmaxPositionM = x; }
                if (v < result.VminKn) { result.VminKn = v; result.VminPositionM = x; }
                if (v > result.VmaxKn) { result.VmaxKn = v; result.VmaxPositionM = x; }
                if (d < result.DeltaMinMm) { result.DeltaMinMm = d; result.DeltaMinPositionM = x; }
                if (d > result.DeltaMaxMm) { result.DeltaMaxMm = d; result.DeltaMaxPositionM = x; }
            }

            return result;
        }

        public static double[] BuildSampleArray(int count, Func<int, double> valueAtIndex)
        {
            var values = new double[count];
            for (var i = 0; i < count; i++)
            {
                values[i] = valueAtIndex(i);
            }

            return values;
        }

        private static void EnsureLength(double[] array, int expected, string paramName)
        {
            if (array == null || array.Length != expected)
            {
                throw new ArgumentException($"Expected {expected} samples.", paramName);
            }
        }
    }
}
