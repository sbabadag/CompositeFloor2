using System;
using System.Collections.Generic;
using System.Linq;
using EU_CompositeFloor.Core.Com;
using EU_CompositeFloor.Core.Models;
using RobotOM;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Reads bar forces, deflections, and node reactions using the Robot 2027 Results API.
    /// </summary>
    public sealed class RobotResultsService
    {
        private static readonly double[] SamplePositions = { 0.0, 0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9, 1.0 };

        private readonly RobotConnectionService _connection;
        private readonly RobotLoadCaseService _loadCases;

        public RobotResultsService(RobotConnectionService connection, RobotLoadCaseService loadCases)
        {
            _connection = connection ?? throw new ArgumentNullException(nameof(connection));
            _loadCases = loadCases ?? throw new ArgumentNullException(nameof(loadCases));
        }

        public IReadOnlyList<BarForceEnvelope> GetSelectedBarEnvelopes(
            string caseFilter = "All",
            bool forStructuralDesign = false,
            IReadOnlyList<CompositeFloorLoadMapping> loadMappings = null,
            CompositeFloorCombinationDefinition combination = null)
        {
            _connection.EnsureConnected();

            var bars = new BarSelectionService(_connection).GetSelectedBars();
            if (bars.Count == 0)
            {
                throw new RobotResultsException("No bars are selected in Robot. Select one or more bars and refresh.");
            }

            // Structural design always uses the plugin G+Q combination (never RSA combination results).
            if (forStructuralDesign || IsPluginCombinationFilter(caseFilter))
            {
                return GetSelectedBarEnvelopesForPluginCombination(bars, loadMappings, combination);
            }

            var cases = ResolveCases(caseFilter, forStructuralDesign: false);
            if (cases.Count == 0)
            {
                throw new RobotResultsException("No load cases or combinations were found in the Robot model.");
            }

            var envelopes = new List<BarForceEnvelope>();
            foreach (var bar in bars)
            {
                envelopes.Add(BuildEnvelopeAcrossCases(bar.Number, bar.Label, cases, caseFilter));
            }

            return envelopes;
        }

        /// <summary>True when display/results should show the built-in CF combination instead of RSA envelopes.</summary>
        public static bool IsPluginCombinationFilter(string caseFilter)
        {
            if (string.IsNullOrWhiteSpace(caseFilter))
            {
                return false;
            }

            return caseFilter.Equals(
                CompositeFloorCombinationDefinition.PluginUlsFilterName,
                StringComparison.OrdinalIgnoreCase);
        }

        public IReadOnlyList<NodeReactionSummary> GetSupportReactions(
            int barNumber,
            string caseFilter = "All",
            bool forStructuralDesign = false)
        {
            _connection.EnsureConnected();
            if (forStructuralDesign || IsPluginCombinationFilter(caseFilter))
            {
                return Array.Empty<NodeReactionSummary>();
            }

            var cases = ResolveCases(caseFilter, forStructuralDesign: false);
            var reactions = new List<NodeReactionSummary>();

            using (var scope = new ComScope())
            {
                var project = scope.Track(_connection.Application.Project);
                var structure = scope.Track(project.Structure);
                EnsureResultsAvailable(project, structure);

                var barsServer = scope.Track(structure.Bars);
                var bar = scope.Track(barsServer.Get(barNumber) as IRobotBar);
                if (bar == null)
                {
                    return reactions;
                }

                var nodeResults = scope.Track(structure.Results.Nodes);
                var reactionsServer = scope.Track(nodeResults.Reactions);

                foreach (var nodeNumber in new[] { bar.StartNode, bar.EndNode })
                {
                    if (nodeNumber <= 0)
                    {
                        continue;
                    }

                    foreach (var caseInfo in cases)
                    {
                        IRobotReactionData data = null;
                        try
                        {
                            data = reactionsServer.Value(nodeNumber, caseInfo.Number) as IRobotReactionData;
                            if (data == null)
                            {
                                continue;
                            }

                            reactions.Add(new NodeReactionSummary
                            {
                                NodeNumber = nodeNumber,
                                CaseName = caseInfo.Name,
                                RzKn = data.FZ / 1000.0,
                                MyKnm = RobotResultUnits.ToMomentKnm(
                                    RobotBarForceComponents.DominantReactionMoment(data))
                            });
                        }
                        finally
                        {
                            ComReleaseHelper.Release(data);
                        }
                    }
                }
            }

            return reactions;
        }

        private List<RobotCaseInfo> ResolveCases(string caseFilter, bool forStructuralDesign)
        {
            var all = _loadCases.GetAllCases();
            return RobotCaseResolver.ResolveForEnvelope(all, caseFilter);
        }

        private IReadOnlyList<BarForceEnvelope> GetSelectedBarEnvelopesForPluginCombination(
            IReadOnlyList<SelectedBarInfo> bars,
            IReadOnlyList<CompositeFloorLoadMapping> loadMappings,
            CompositeFloorCombinationDefinition combination)
        {
            var def = combination ?? CompositeFloorCombinationDefinition.DefaultUls();
            var allCases = _loadCases.GetAllCases();
            var resolved = CompositeFloorCombinationResolver.Resolve(allCases, loadMappings, def);
            var caseLabel = resolved.Description ?? def.DisplayName;

            var envelopes = new List<BarForceEnvelope>();
            using (var scope = new ComScope())
            {
                var project = scope.Track(_connection.Application.Project);
                var structure = scope.Track(project.Structure);
                EnsureResultsAvailable(project, structure);

                var barsServer = scope.Track(structure.Bars);
                var barResults = scope.Track(structure.Results.Bars);
                var forces = scope.Track(barResults.Forces);
                var deflections = scope.Track(barResults.Deflections);

                foreach (var bar in bars)
                {
                    var robotBar = scope.Track(barsServer.Get(bar.Number) as IRobotBar);
                    if (robotBar == null)
                    {
                        throw new RobotResultsException($"Bar {bar.Number} was not found in the Robot model.");
                    }

                    var lengthM = robotBar.Length > 0 ? robotBar.Length : 1.0;
                    var permanent = resolved.Permanent != null
                        ? SampleBarCaseSeries(forces, deflections, bar.Number, resolved.Permanent, lengthM)
                        : null;
                    var variable = resolved.Variable != null
                        ? SampleBarCaseSeries(forces, deflections, bar.Number, resolved.Variable, lengthM)
                        : null;

                    if ((permanent == null || !permanent.HasData) && (variable == null || !variable.HasData))
                    {
                        throw new RobotResultsException(
                            "No bar results for the mapped dead/live cases. Run static analysis in Robot, then refresh.");
                    }

                    var sampleCount = SamplePositions.Length;
                    var zero = new double[sampleCount];
                    var mG = permanent?.MomentKnm ?? zero;
                    var mQ = variable?.MomentKnm ?? zero;
                    var vG = permanent?.ShearKn ?? zero;
                    var vQ = variable?.ShearKn ?? zero;
                    var dG = permanent?.DeflectionMm ?? zero;
                    var dQ = variable?.DeflectionMm ?? zero;
                    var positions = permanent?.PositionM ?? variable?.PositionM;

                    var combined = CompositeFloorForceCombiner.Combine(
                        mG,
                        mQ,
                        vG,
                        vQ,
                        dG,
                        dQ,
                        positions,
                        resolved.Permanent != null ? def.GammaG : 0.0,
                        resolved.Variable != null ? def.GammaQ : 0.0,
                        resolved.Permanent != null ? def.DeflectionGammaG : 0.0,
                        resolved.Variable != null ? def.DeflectionGammaQ : 0.0);

                    envelopes.Add(ToEnvelope(
                        bar.Number,
                        bar.Label,
                        robotBar.StartNode,
                        robotBar.EndNode,
                        lengthM,
                        caseLabel,
                        combined));
                }
            }

            return envelopes;
        }

        private static BarForceEnvelope ToEnvelope(
            int barNumber,
            string barLabel,
            int startNode,
            int endNode,
            double lengthM,
            string caseName,
            CompositeFloorForceCombiner.CombinedEnvelope combined)
        {
            return new BarForceEnvelope
            {
                BarNumber = barNumber,
                SpanLabel = string.IsNullOrWhiteSpace(barLabel)
                    ? $"Span (Nodes {startNode} → {endNode})"
                    : $"{barLabel} (Nodes {startNode} → {endNode})",
                CaseName = caseName,
                StartNode = startNode,
                EndNode = endNode,
                LengthM = lengthM,
                VminKn = combined.VminKn,
                VmaxKn = combined.VmaxKn,
                MminKnm = combined.MminKnm,
                MmaxKnm = combined.MmaxKnm,
                DeltaMinMm = combined.DeltaMinMm,
                DeltaMaxMm = combined.DeltaMaxMm,
                VminPositionM = combined.VminPositionM,
                VmaxPositionM = combined.VmaxPositionM,
                MminPositionM = combined.MminPositionM,
                MmaxPositionM = combined.MmaxPositionM,
                DeltaMinPositionM = combined.DeltaMinPositionM,
                DeltaMaxPositionM = combined.DeltaMaxPositionM
            };
        }

        private BarForceEnvelope BuildEnvelopeAcrossCases(
            int barNumber,
            string barLabel,
            IList<RobotCaseInfo> cases,
            string caseFilter)
        {
            var aggregate = new SampleAccumulator();
            var anyValue = false;

            using (var scope = new ComScope())
            {
                var project = scope.Track(_connection.Application.Project);
                var structure = scope.Track(project.Structure);
                EnsureResultsAvailable(project, structure);

                var barsServer = scope.Track(structure.Bars);
                var bar = scope.Track(barsServer.Get(barNumber) as IRobotBar);
                if (bar == null)
                {
                    throw new RobotResultsException($"Bar {barNumber} was not found in the Robot model.");
                }

                var lengthM = bar.Length > 0 ? bar.Length : 1.0;
                var barResults = scope.Track(structure.Results.Bars);
                var forces = scope.Track(barResults.Forces);
                var deflections = scope.Track(barResults.Deflections);

                foreach (var caseInfo in cases)
                {
                    var sample = SampleBarCase(forces, deflections, barNumber, caseInfo, lengthM);
                    if (sample.HasData)
                    {
                        anyValue = true;
                        aggregate.Merge(sample);
                    }
                }

                if (!anyValue)
                {
                    throw new RobotResultsException(
                        "No bar results are available. Run static analysis in Robot, then refresh results.");
                }

                return aggregate.ToEnvelope(
                    barNumber,
                    barLabel,
                    bar.StartNode,
                    bar.EndNode,
                    lengthM,
                    caseFilter);
            }
        }

        private sealed class BarCaseSeries
        {
            public bool HasData { get; set; }
            public double[] MomentKnm { get; set; }
            public double[] ShearKn { get; set; }
            public double[] DeflectionMm { get; set; }
            public double[] PositionM { get; set; }
        }

        private static BarCaseSeries SampleBarCaseSeries(
            IRobotBarForceServer forces,
            IRobotBarDeflectionServer deflections,
            int barNumber,
            RobotCaseInfo caseInfo,
            double lengthM)
        {
            var count = SamplePositions.Length;
            var series = new BarCaseSeries
            {
                MomentKnm = new double[count],
                ShearKn = new double[count],
                DeflectionMm = new double[count],
                PositionM = new double[count]
            };

            for (var i = 0; i < count; i++)
            {
                var rel = SamplePositions[i];
                series.PositionM[i] = rel * lengthM;
                IRobotBarForceData forceData = null;
                IRobotBarDeflectionData deflData = null;
                try
                {
                    forceData = forces.Value(barNumber, caseInfo.Number, rel) as IRobotBarForceData;
                    deflData = deflections.Value(barNumber, caseInfo.Number, rel) as IRobotBarDeflectionData;

                    if (forceData != null)
                    {
                        series.MomentKnm[i] = RobotResultUnits.ToMomentKnm(
                            RobotBarForceComponents.FloorBeamMomentMy(forceData));
                        series.ShearKn[i] = RobotResultUnits.ToShearKn(
                            RobotBarForceComponents.FloorBeamShear(forceData));
                    }

                    if (deflData != null)
                    {
                        series.DeflectionMm[i] = RobotResultUnits.ToDeflectionMm(
                            RobotBarForceComponents.FloorBeamDeflectionUz(deflData));
                    }

                    if (!IsNearZero(series.MomentKnm[i]) ||
                        !IsNearZero(series.ShearKn[i]) ||
                        !IsNearZero(series.DeflectionMm[i]))
                    {
                        series.HasData = true;
                    }
                }
                finally
                {
                    ComReleaseHelper.Release(forceData);
                    ComReleaseHelper.Release(deflData);
                }
            }

            return series;
        }

        private static SampleAccumulator SampleBarCase(
            IRobotBarForceServer forces,
            IRobotBarDeflectionServer deflections,
            int barNumber,
            RobotCaseInfo caseInfo,
            double lengthM)
        {
            var acc = new SampleAccumulator { CaseName = caseInfo.Name };

            foreach (var rel in SamplePositions)
            {
                IRobotBarForceData forceData = null;
                IRobotBarDeflectionData deflData = null;
                try
                {
                    forceData = forces.Value(barNumber, caseInfo.Number, rel) as IRobotBarForceData;
                    deflData = deflections.Value(barNumber, caseInfo.Number, rel) as IRobotBarDeflectionData;

                    if (forceData == null && deflData == null)
                    {
                        continue;
                    }

                    var momentKnm = 0.0;
                    var shearKn = 0.0;
                    var deflMm = 0.0;

                    if (forceData != null)
                    {
                        momentKnm = RobotResultUnits.ToMomentKnm(RobotBarForceComponents.FloorBeamMomentMy(forceData));
                        shearKn = RobotResultUnits.ToShearKn(RobotBarForceComponents.FloorBeamShear(forceData));
                    }

                    if (deflData != null)
                    {
                        deflMm = RobotResultUnits.ToDeflectionMm(RobotBarForceComponents.FloorBeamDeflectionUz(deflData));
                    }

                    if (IsNearZero(momentKnm) && IsNearZero(shearKn) && IsNearZero(deflMm))
                    {
                        continue;
                    }

                    acc.Include(momentKnm, shearKn, deflMm, rel * lengthM);
                }
                finally
                {
                    ComReleaseHelper.Release(forceData);
                    ComReleaseHelper.Release(deflData);
                }
            }

            return acc;
        }

        private static void EnsureResultsAvailable(IRobotProject project, IRobotStructure structure)
        {
            if (structure.Results.Available != 0)
            {
                return;
            }

            var engine = project.CalcEngine;
            if (engine == null)
            {
                throw new RobotResultsException("Results are not available and the calculation engine could not be reached.");
            }

            engine.Calculate();
            if (structure.Results.Available == 0)
            {
                throw new RobotResultsException("Calculation finished but no results are available for the current model.");
            }
        }

        private static bool IsNearZero(double value) => Math.Abs(value) < 1e-9;

        private sealed class SampleAccumulator
        {
            public string CaseName { get; set; } = "All";
            public bool HasData { get; private set; }

            private double _vMin;
            private double _vMax;
            private double _mMin;
            private double _mMax;
            private double _dMin;
            private double _dMax;
            private double _vMinX;
            private double _vMaxX;
            private double _mMinX;
            private double _mMaxX;
            private double _dMinX;
            private double _dMaxX;
            private bool _initialized;

            public void Include(double momentKnm, double shearKn, double deflectionMm, double xM)
            {
                if (!_initialized)
                {
                    _vMin = _vMax = shearKn;
                    _mMin = _mMax = momentKnm;
                    _dMin = _dMax = deflectionMm;
                    _vMinX = _vMaxX = _mMinX = _mMaxX = _dMinX = _dMaxX = xM;
                    _initialized = true;
                    HasData = true;
                    return;
                }

                if (shearKn < _vMin) { _vMin = shearKn; _vMinX = xM; }
                if (shearKn > _vMax) { _vMax = shearKn; _vMaxX = xM; }
                if (momentKnm < _mMin) { _mMin = momentKnm; _mMinX = xM; }
                if (momentKnm > _mMax) { _mMax = momentKnm; _mMaxX = xM; }
                if (deflectionMm < _dMin) { _dMin = deflectionMm; _dMinX = xM; }
                if (deflectionMm > _dMax) { _dMax = deflectionMm; _dMaxX = xM; }
                HasData = true;
            }

            public void Merge(SampleAccumulator other)
            {
                if (!other._initialized)
                {
                    return;
                }

                if (!_initialized)
                {
                    _vMin = other._vMin;
                    _vMax = other._vMax;
                    _mMin = other._mMin;
                    _mMax = other._mMax;
                    _dMin = other._dMin;
                    _dMax = other._dMax;
                    _vMinX = other._vMinX;
                    _vMaxX = other._vMaxX;
                    _mMinX = other._mMinX;
                    _mMaxX = other._mMaxX;
                    _dMinX = other._dMinX;
                    _dMaxX = other._dMaxX;
                    _initialized = true;
                    HasData = true;
                    return;
                }

                if (other._vMin < _vMin) { _vMin = other._vMin; _vMinX = other._vMinX; }
                if (other._vMax > _vMax) { _vMax = other._vMax; _vMaxX = other._vMaxX; }
                if (other._mMin < _mMin) { _mMin = other._mMin; _mMinX = other._mMinX; }
                if (other._mMax > _mMax) { _mMax = other._mMax; _mMaxX = other._mMaxX; }
                if (other._dMin < _dMin) { _dMin = other._dMin; _dMinX = other._dMinX; }
                if (other._dMax > _dMax) { _dMax = other._dMax; _dMaxX = other._dMaxX; }
            }

            public BarForceEnvelope ToEnvelope(
                int barNumber,
                string barLabel,
                int startNode,
                int endNode,
                double lengthM,
                string caseName)
            {
                return new BarForceEnvelope
                {
                    BarNumber = barNumber,
                    SpanLabel = string.IsNullOrWhiteSpace(barLabel)
                        ? $"Span (Nodes {startNode} → {endNode})"
                        : $"{barLabel} (Nodes {startNode} → {endNode})",
                    CaseName = caseName,
                    StartNode = startNode,
                    EndNode = endNode,
                    LengthM = lengthM,
                    VminKn = _vMin,
                    VmaxKn = _vMax,
                    MminKnm = _mMin,
                    MmaxKnm = _mMax,
                    DeltaMinMm = _dMin,
                    DeltaMaxMm = _dMax,
                    VminPositionM = _vMinX,
                    VmaxPositionM = _vMaxX,
                    MminPositionM = _mMinX,
                    MmaxPositionM = _mMaxX,
                    DeltaMinPositionM = _dMinX,
                    DeltaMaxPositionM = _dMaxX
                };
            }
        }
    }
}
