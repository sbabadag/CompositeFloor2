using System;
using System.Collections.Generic;
using System.Linq;
using EU_CompositeFloor.Core.Models;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// High-level API used by the UI to synchronize Robot analysis data.
    /// </summary>
    public sealed class RobotModelResultsFacade
    {
        private readonly RobotLoadCaseService _loadCases;
        private readonly RobotResultsService _results;

        public RobotModelResultsFacade(RobotLoadCaseService loadCases, RobotResultsService results)
        {
            _loadCases = loadCases;
            _results = results;
        }

        public IReadOnlyList<RobotCaseInfo> GetCases() => _loadCases.GetAllCases();

        public RobotModelResultsSnapshot PullResults(
            string caseFilter = "All",
            bool forStructuralDesign = false,
            IReadOnlyList<CompositeFloorLoadMapping> loadMappings = null,
            CompositeFloorCombinationDefinition combination = null)
        {
            var envelopes = _results.GetSelectedBarEnvelopes(
                caseFilter,
                forStructuralDesign,
                loadMappings,
                combination);
            var reactions = new List<NodeReactionSummary>();

            if (envelopes.Count > 0)
            {
                reactions.AddRange(_results.GetSupportReactions(
                    envelopes[0].BarNumber,
                    caseFilter,
                    forStructuralDesign));
            }

            return new RobotModelResultsSnapshot
            {
                CaseFilter = caseFilter,
                BarEnvelopes = envelopes,
                SupportReactions = reactions
            };
        }
    }

    public sealed class RobotModelResultsSnapshot
    {
        public string CaseFilter { get; set; }
        public IReadOnlyList<BarForceEnvelope> BarEnvelopes { get; set; }
        public IReadOnlyList<NodeReactionSummary> SupportReactions { get; set; }

        /// <summary>Envelope with the largest design bending moment among selected bars.</summary>
        public BarForceEnvelope PrimaryBar => SelectGoverningEnvelope(BarEnvelopes);

        internal static BarForceEnvelope SelectGoverningEnvelope(IReadOnlyList<BarForceEnvelope> envelopes)
        {
            if (envelopes == null || envelopes.Count == 0)
            {
                return null;
            }

            return envelopes
                .OrderByDescending(e => Math.Max(Math.Abs(e.MmaxKnm), Math.Abs(e.MminKnm)))
                .ThenByDescending(e => Math.Max(Math.Abs(e.VmaxKn), Math.Abs(e.VminKn)))
                .First();
        }
    }
}
