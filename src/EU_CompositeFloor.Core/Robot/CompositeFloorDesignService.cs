using System;
using System.Collections.Generic;
using System.Linq;
using EU_CompositeFloor.Core.Design;
using EU_CompositeFloor.Core.Models;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Facade orchestrating connection, selection, profile catalog, and assignment for composite floor design.
    /// </summary>
    public sealed class CompositeFloorDesignService : IDisposable
    {
        private readonly RobotConnectionService _connection;
        private bool _disposed;

        public CompositeFloorDesignService()
        {
            _connection = new RobotConnectionService();
            BarSelection = new BarSelectionService(_connection);
            BarClassifier = new BarMemberClassifierService(_connection);
            LoadCases = new RobotLoadCaseService(_connection);
            BarLoads = new RobotBarLoadsService(_connection, LoadCases);
            Results = new RobotResultsService(_connection, LoadCases);
            ModelResults = new RobotModelResultsFacade(LoadCases, Results);
            Profiles = new EuropeanProfileService(_connection);
            SectionAssignment = new SectionAssignmentService(_connection);
            DesignEngine = new CompositeFloorDesignEngine();
        }

        public RobotConnectionService Connection => _connection;
        public BarSelectionService BarSelection { get; }
        public BarMemberClassifierService BarClassifier { get; }
        public RobotLoadCaseService LoadCases { get; }
        public RobotBarLoadsService BarLoads { get; }
        public RobotResultsService Results { get; }
        public RobotModelResultsFacade ModelResults { get; }
        public EuropeanProfileService Profiles { get; }
        public SectionAssignmentService SectionAssignment { get; }
        public CompositeFloorDesignEngine DesignEngine { get; }

        public CompositeSlabProperties SlabProperties { get; } = new CompositeSlabProperties();

        public CompositeFloorCombinationDefinition DesignCombination { get; } =
            CompositeFloorCombinationDefinition.DefaultUls();

        private IReadOnlyList<CompositeFloorLoadMapping> _loadMappings = Array.Empty<CompositeFloorLoadMapping>();

        public void SetLoadMappings(IReadOnlyList<CompositeFloorLoadMapping> mappings) =>
            _loadMappings = mappings ?? Array.Empty<CompositeFloorLoadMapping>();

        public CompositeDesignResult RunDesign(
            CompositeDesignInput input,
            EuropeanProfileFamily? profileFamily = null)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (input.Mode == CompositeDesignMode.PickBestSection)
            {
                var profiles = LoadEuropeanProfiles(profileFamily ?? EuropeanProfileFamily.IPE);
                return DesignEngine.PickBestSection(input, profiles);
            }

            return DesignEngine.Design(input);
        }

        /// <summary>
        /// Re-reads RSA selection, classifies members, and pulls current analysis envelopes.
        /// </summary>
        public RobotModelResultsSnapshot SyncSelectionAndResultsFromRobot(
            string caseFilter = "All",
            bool designOnlyInnerSubBeams = true)
        {
            RefreshSelection(designOnlyInnerSubBeams);
            return PullResultsFromRobot(caseFilter);
        }

        /// <summary>
        /// Designs each inner sub-beam individually; frame/column members are skipped.
        /// </summary>
        public IReadOnlyList<PerBarDesignResult> DesignInnerSubBeams(
            CompositeDesignInput template,
            IReadOnlyList<SelectedBarInfo> selection,
            IReadOnlyList<BarForceEnvelope> envelopes,
            string materialName = null,
            bool assignPassingSections = true)
        {
            if (template == null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            var profiles = LoadEuropeanProfiles(EuropeanProfileFamily.IPE);
            var envelopeByBar = (envelopes ?? Array.Empty<BarForceEnvelope>())
                .GroupBy(e => e.BarNumber)
                .ToDictionary(g => g.Key, g => g.First());

            var outcomes = new List<PerBarDesignResult>();
            foreach (var bar in selection ?? Array.Empty<SelectedBarInfo>())
            {
                if (!bar.IsDesignable)
                {
                    outcomes.Add(new PerBarDesignResult
                    {
                        BarNumber = bar.Number,
                        SpanLabel = bar.DisplayName,
                        Role = bar.Role,
                        WasDesigned = false,
                        SkippedReason = bar.RoleDescription
                    });
                    continue;
                }

                if (!envelopeByBar.TryGetValue(bar.Number, out var envelope))
                {
                    outcomes.Add(new PerBarDesignResult
                    {
                        BarNumber = bar.Number,
                        SpanLabel = bar.DisplayName,
                        Role = bar.Role,
                        WasDesigned = false,
                        SkippedReason = "No analysis results for this bar."
                    });
                    continue;
                }

                var input = BuildInputForEnvelope(template, envelope);
                input.Mode = CompositeDesignMode.PickBestSection;
                var result = DesignEngine.PickBestSection(input, profiles);

                if (assignPassingSections && result.Passed)
                {
                    var profile = profiles.FirstOrDefault(
                        p => string.Equals(p.Name, result.ProfileName, StringComparison.OrdinalIgnoreCase));
                    if (profile != null)
                    {
                        SectionAssignment.AssignProfileToBars(new[] { bar.Number }, profile, materialName);
                    }
                }

                outcomes.Add(new PerBarDesignResult
                {
                    BarNumber = bar.Number,
                    SpanLabel = envelope.SpanLabel,
                    Role = bar.Role,
                    WasDesigned = true,
                    DesignInput = input,
                    DesignResult = result
                });
            }

            return outcomes;
        }

        public static CompositeDesignInput BuildInputForEnvelope(
            CompositeDesignInput template,
            BarForceEnvelope envelope)
        {
            var input = CloneInput(template);
            input.SpanMm = envelope.LengthM > 0 ? envelope.LengthM * 1000.0 : template.SpanMm;
            input.AppliedMomentKnm = Math.Max(
                Math.Abs(envelope.MmaxKnm),
                Math.Abs(envelope.MminKnm));
            input.AppliedShearKn = Math.Max(
                Math.Abs(envelope.VmaxKn),
                Math.Abs(envelope.VminKn));
            input.AppliedDeflectionMm = Math.Max(
                Math.Abs(envelope.DeltaMaxMm),
                Math.Abs(envelope.DeltaMinMm));
            return input;
        }

        public void Connect() => _connection.Connect();

        public void Disconnect() => _connection.Disconnect();

        public IReadOnlyList<SelectedBarInfo> RefreshSelection(
            bool designOnlyInnerSubBeams = true,
            bool designAllSelectedBeams = false)
        {
            var bars = BarSelection.GetSelectedBars().ToList();
            if (bars.Count > 0)
            {
                BarClassifier.Classify(bars, designOnlyInnerSubBeams, designAllSelectedBeams);
            }

            return bars;
        }

        public IReadOnlyList<RobotCaseInfo> GetRobotLoadCases() => LoadCases.GetAllCases();

        public IReadOnlyList<RobotBarLineLoadDetail> GetBarLineLoads(
            int barNumber,
            string caseFilter = "All",
            double tributaryWidthM = 0.0) =>
            BarLoads.GetLineLoadsForBar(barNumber, caseFilter, tributaryWidthM);

        public RobotModelResultsSnapshot PullResultsFromRobot(
            string caseFilter = "All",
            bool forStructuralDesign = false) =>
            ModelResults.PullResults(caseFilter, forStructuralDesign, _loadMappings, DesignCombination);

        public IReadOnlyList<SteelProfileInfo> LoadEuropeanProfiles(EuropeanProfileFamily? family = null)
            => Profiles.GetFilteredProfiles(family);

        public int AssignSelectedProfile(
            IEnumerable<SelectedBarInfo> selectedBars,
            SteelProfileInfo profile,
            string materialName = null,
            bool designOnlyInnerSubBeams = true)
        {
            if (selectedBars == null)
            {
                throw new ArgumentNullException(nameof(selectedBars));
            }

            var bars = selectedBars
                .Where(b => !designOnlyInnerSubBeams || b.IsDesignable)
                .ToList();

            var barNumbers = bars.Select(b => b.Number).ToList();
            if (barNumbers.Count == 0)
            {
                return 0;
            }

            return SectionAssignment.AssignProfileToBars(barNumbers, profile, materialName);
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

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _connection.Dispose();
            _disposed = true;
        }
    }
}
