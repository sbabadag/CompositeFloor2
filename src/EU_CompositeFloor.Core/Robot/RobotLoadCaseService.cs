using System;
using System.Collections.Generic;
using EU_CompositeFloor.Core.Com;
using EU_CompositeFloor.Core.Models;
using RobotOM;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Reads load case and combination definitions from the active RSA model (Robot 2027 API).
    /// </summary>
    public sealed class RobotLoadCaseService
    {
        private readonly RobotConnectionService _connection;

        public RobotLoadCaseService(RobotConnectionService connection)
        {
            _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        }

        public IReadOnlyList<RobotCaseInfo> GetAllCases()
        {
            _connection.EnsureConnected();

            var cases = new List<RobotCaseInfo>();
            using (var scope = new ComScope())
            {
                var structure = scope.Track(_connection.Application.Project.Structure);
                var caseServer = scope.Track(structure.Cases) as IRobotCaseServer;
                if (caseServer == null)
                {
                    return cases;
                }

                var collection = scope.Track(caseServer.GetAll() as IRobotCaseCollection);
                if (collection == null || collection.Count == 0)
                {
                    return cases;
                }

                for (var i = 1; i <= collection.Count; i++)
                {
                    IRobotCase loadCase = null;
                    try
                    {
                        loadCase = collection.Get(i) as IRobotCase;
                        if (loadCase == null)
                        {
                            continue;
                        }

                        cases.Add(new RobotCaseInfo
                        {
                            Number = loadCase.Number > 0 ? loadCase.Number : i,
                            Name = loadCase.Name ?? $"Case{i}",
                            Kind = ClassifyCaseKind(loadCase.Type)
                        });
                    }
                    finally
                    {
                        ComReleaseHelper.Release(loadCase);
                    }
                }
            }

            return cases;
        }

        private static RobotCaseKind ClassifyCaseKind(IRobotCaseType caseType)
        {
            switch (caseType)
            {
                case IRobotCaseType.I_CT_COMBINATION:
                case IRobotCaseType.I_CT_CODE_COMBINATION:
                    return RobotCaseKind.Combination;
                default:
                    return RobotCaseKind.LoadCase;
            }
        }
    }
}
