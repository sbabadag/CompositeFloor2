using System;
using System.Collections.Generic;
using System.Linq;
using EU_CompositeFloor.Core.Com;
using EU_CompositeFloor.Core.Design;
using EU_CompositeFloor.Core.Models;
using RobotOM;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Queries available IPE / HEA / HEB sections from the active RSA model.
    /// </summary>
    public sealed class EuropeanProfileService
    {
        private static readonly string[] EuropeanDatabaseNames = { "EUpro", "EURO", "EU" };

        private readonly RobotConnectionService _connection;

        public EuropeanProfileService(RobotConnectionService connection)
        {
            _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        }

        public IReadOnlyList<SteelProfileInfo> GetFilteredProfiles(
            EuropeanProfileFamily? familyFilter = null)
        {
            _connection.EnsureConnected();

            var results = new Dictionary<string, SteelProfileInfo>(StringComparer.OrdinalIgnoreCase);

            using (var scope = new ComScope())
            {
                var structure = scope.Track(_connection.Application.Project.Structure);
                var labels = scope.Track(structure.Labels);

                IRobotNamesArray names = null;
                try
                {
                    names = labels.GetAvailableNames(IRobotLabelType.I_LT_BAR_SECTION) as IRobotNamesArray;
                    if (names != null)
                    {
                        scope.Track(names);
                        for (var i = 1; i <= names.Count; i++)
                        {
                            var name = names.Get(i);
                            TryAddProfile(name, "Model", familyFilter, results);
                        }
                    }
                }
                finally
                {
                    ComReleaseHelper.Release(names);
                }
            }

            foreach (var catalogName in ProfileGeometryCatalog.GetCatalogProfileNames())
            {
                TryAddProfile(catalogName, "EUpro", familyFilter, results);
            }

            return results.Values
                .OrderBy(p => p.Family)
                .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static void TryAddProfile(
            string profileName,
            string databaseName,
            EuropeanProfileFamily? familyFilter,
            IDictionary<string, SteelProfileInfo> results)
        {
            if (string.IsNullOrWhiteSpace(profileName))
            {
                return;
            }

            var family = EuropeanProfileClassifier.ClassifyProfile(profileName);
            if (!family.HasValue)
            {
                return;
            }

            if (familyFilter.HasValue && familyFilter.Value != family.Value)
            {
                return;
            }

            var key = profileName.Trim();
            if (!results.ContainsKey(key))
            {
                results[key] = new SteelProfileInfo
                {
                    Name = key,
                    Family = family.Value,
                    DatabaseName = databaseName
                };
            }
        }

        public static EuropeanProfileFamily? ClassifyProfile(string profileName) =>
            EuropeanProfileClassifier.ClassifyProfile(profileName);

        public static bool IsAllowedEuropeanProfile(string profileName) =>
            EuropeanProfileClassifier.IsAllowedEuropeanProfile(profileName);
    }
}
