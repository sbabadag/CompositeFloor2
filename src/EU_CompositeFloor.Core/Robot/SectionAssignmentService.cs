using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EU_CompositeFloor.Core.Com;
using EU_CompositeFloor.Core.Design;
using EU_CompositeFloor.Core.Models;
using RobotOM;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Assigns IPE / HEA / HEB section labels to bars (Robot 2027 API).
    /// Sections are loaded from the RSA profile database (EUpro) so FEA uses real geometry.
    /// </summary>
    public sealed class SectionAssignmentService
    {
        private static readonly string[] SectionDatabaseNames = { "EUpro", "EURO", "EU" };
        private static readonly Regex ProfileNameRegex = new Regex(
            @"^(IPE|HEA|HEB)\s*(\d+)$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly RobotConnectionService _connection;

        public SectionAssignmentService(RobotConnectionService connection)
        {
            _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        }

        public int AssignProfileToBars(
            IEnumerable<int> barNumbers,
            SteelProfileInfo profile,
            string materialName = null)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            if (!EuropeanProfileClassifier.IsAllowedEuropeanProfile(profile.Name))
            {
                throw new InvalidOperationException(
                    $"Section '{profile.Name}' is not an allowed IPE, HEA, or HEB profile.");
            }

            _connection.EnsureConnected();

            var assigned = 0;
            using (var scope = new ComScope())
            {
                var project = scope.Track(_connection.Application.Project);
                var structure = scope.Track(project.Structure);
                var barsServer = scope.Track(structure.Bars);
                var labels = scope.Track(structure.Labels);

                var commitMultiOp = false;
                structure.BeginMultiOperation();

                try
                {
                    EnsureSectionLabelFromDatabase(project, labels, profile, materialName);

                    var selection = scope.Track(
                        structure.Selections.Create(IRobotObjectType.I_OT_BAR) as RobotSelection);
                    if (selection == null)
                    {
                        throw new InvalidOperationException("Could not create a bar selection in Robot.");
                    }

                    selection.Clear();
                    foreach (var barNumber in barNumbers)
                    {
                        selection.AddOne(barNumber);
                        assigned++;
                    }

                    barsServer.SetLabel(selection, IRobotLabelType.I_LT_BAR_SECTION, profile.Name);
                    commitMultiOp = true;
                }
                finally
                {
                    if (commitMultiOp)
                    {
                        structure.EndMultiOperation();
                    }
                }
            }

            return assigned;
        }

        /// <summary>
        /// Creates or refreshes a bar-section label with geometry from the steel database.
        /// Empty labels (Iy/Iz = 0) cause RSA to substitute 1.0 m⁴ and corrupt analysis results.
        /// </summary>
        private static void EnsureSectionLabelFromDatabase(
            IRobotProject project,
            IRobotLabelServer labels,
            SteelProfileInfo profile,
            string materialName)
        {
            IRobotLabel label = null;
            var created = false;

            try
            {
                if (labels.Exist(IRobotLabelType.I_LT_BAR_SECTION, profile.Name) != 0)
                {
                    label = labels.Get(IRobotLabelType.I_LT_BAR_SECTION, profile.Name) as IRobotLabel;
                }
                else
                {
                    label = labels.Create(IRobotLabelType.I_LT_BAR_SECTION, profile.Name) as IRobotLabel;
                    created = label != null;
                }

                if (label == null)
                {
                    throw new InvalidOperationException($"Could not access section label '{profile.Name}'.");
                }

                if (!TryLoadSectionFromDatabase(project, label, profile))
                {
                    throw new InvalidOperationException(
                        $"Could not load '{profile.Name}' from the RSA section database (EUpro). " +
                        "Assign the section manually in Robot (Profile → EUpro) and recalculate.");
                }

                if (!string.IsNullOrWhiteSpace(materialName))
                {
                    var sectionData = label.Data as IRobotBarSectionData;
                    if (sectionData != null)
                    {
                        sectionData.MaterialName = materialName;
                    }
                }

                labels.Store(label);

                if (created)
                {
                    ComReleaseHelper.Release(label);
                }
            }
            finally
            {
                if (!created)
                {
                    ComReleaseHelper.Release(label);
                }
            }
        }

        private static bool TryLoadSectionFromDatabase(
            IRobotProject project,
            IRobotLabel label,
            SteelProfileInfo profile)
        {
            var sectionData = label.Data as IRobotBarSectionData;
            if (sectionData == null)
            {
                return false;
            }

            var databases = BuildDatabaseSearchOrder(profile.DatabaseName);
            var names = BuildProfileNameVariants(profile.Name);

            foreach (var database in databases)
            {
                try
                {
                    project.Preferences.SetCurrentDatabase(IRobotDatabaseType.I_DT_SECTIONS, database);
                }
                catch
                {
                    continue;
                }

                foreach (var profileName in names)
                {
                    try
                    {
                        sectionData.LoadFromDBase(profileName);
                        return true;
                    }
                    catch
                    {
                        // Try next name / database combination.
                    }
                }
            }

            return false;
        }

        private static IEnumerable<string> BuildDatabaseSearchOrder(string preferredDatabase)
        {
            if (!string.IsNullOrWhiteSpace(preferredDatabase))
            {
                yield return preferredDatabase;
            }

            foreach (var database in SectionDatabaseNames)
            {
                if (!string.Equals(database, preferredDatabase, StringComparison.OrdinalIgnoreCase))
                {
                    yield return database;
                }
            }
        }

        private static IEnumerable<string> BuildProfileNameVariants(string profileName)
        {
            if (string.IsNullOrWhiteSpace(profileName))
            {
                yield break;
            }

            var trimmed = profileName.Trim();
            yield return trimmed;

            var match = ProfileNameRegex.Match(trimmed.Replace(" ", string.Empty));
            if (!match.Success)
            {
                match = ProfileNameRegex.Match(trimmed);
            }

            if (!match.Success)
            {
                yield break;
            }

            var family = match.Groups[1].Value.ToUpperInvariant();
            var serial = match.Groups[2].Value;
            var compact = family + serial;
            var spaced = family + " " + serial;

            if (!string.Equals(trimmed, compact, StringComparison.OrdinalIgnoreCase))
            {
                yield return compact;
            }

            if (!string.Equals(trimmed, spaced, StringComparison.OrdinalIgnoreCase))
            {
                yield return spaced;
            }
        }
    }
}
