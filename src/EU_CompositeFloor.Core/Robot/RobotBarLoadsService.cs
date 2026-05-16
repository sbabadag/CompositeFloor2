using System;
using System.Collections.Generic;
using System.Linq;
using EU_CompositeFloor.Core.Com;
using EU_CompositeFloor.Core.Models;
using RobotOM;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Reads load records from RSA cases for a bar (line loads, bar uniform, slab uniform tributary).
    /// </summary>
    public sealed class RobotBarLoadsService
    {
        private readonly RobotConnectionService _connection;
        private readonly RobotLoadCaseService _loadCases;

        public RobotBarLoadsService(RobotConnectionService connection, RobotLoadCaseService loadCases)
        {
            _connection = connection ?? throw new ArgumentNullException(nameof(connection));
            _loadCases = loadCases ?? throw new ArgumentNullException(nameof(loadCases));
        }

        public IReadOnlyList<RobotBarLineLoadDetail> GetLineLoadsForBar(
            int barNumber,
            string caseFilter = "All",
            double tributaryWidthM = 0.0)
        {
            _connection.EnsureConnected();

            var cases = ResolveCases(caseFilter);
            var loads = new List<RobotBarLineLoadDetail>();
            var index = 1;

            using (var scope = new ComScope())
            {
                var structure = scope.Track(_connection.Application.Project.Structure);
                var caseServer = scope.Track(structure.Cases) as IRobotCaseServer;
                var barsServer = scope.Track(structure.Bars);
                var bar = scope.Track(barsServer.Get(barNumber) as IRobotBar);
                if (bar == null || caseServer == null)
                {
                    return loads;
                }

                var barLengthM = Math.Max(bar.Length, 0.001);

                foreach (var caseInfo in cases)
                {
                    IRobotCase loadCase = null;
                    try
                    {
                        loadCase = caseServer.Get(caseInfo.Number) as IRobotCase;
                        if (loadCase == null)
                        {
                            continue;
                        }

                        var simpleCase = loadCase as IRobotSimpleCase;
                        if (simpleCase == null)
                        {
                            continue;
                        }

                        var records = simpleCase.Records as IRobotLoadRecordMngr;
                        if (records == null || records.Count == 0)
                        {
                            continue;
                        }

                        var category = DescribeNature(simpleCase.Nature);

                        for (var i = 1; i <= records.Count; i++)
                        {
                            IRobotLoadRecord record = null;
                            try
                            {
                                record = records.Get(i) as IRobotLoadRecord;
                                if (record == null)
                                {
                                    continue;
                                }

                                if (!ShouldIncludeRecord(record, barNumber))
                                {
                                    continue;
                                }

                                foreach (var detail in ParseRecord(
                                             record,
                                             caseInfo.Name,
                                             category,
                                             barLengthM,
                                             tributaryWidthM))
                                {
                                    detail.Index = index++;
                                    loads.Add(detail);
                                }
                            }
                            finally
                            {
                                ComReleaseHelper.Release(record);
                            }
                        }
                    }
                    finally
                    {
                        ComReleaseHelper.Release(loadCase);
                    }
                }
            }

            return loads;
        }

        private static IEnumerable<RobotBarLineLoadDetail> ParseRecord(
            IRobotLoadRecord record,
            string caseName,
            string category,
            double barLengthM,
            double tributaryWidthM)
        {
            switch (record.Type)
            {
                case IRobotLoadRecordType.I_LRT_BAR_UNIFORM:
                    yield return CreateBarLineLoad(
                        caseName,
                        category,
                        "Robot bar",
                        barLengthM,
                        RobotLoadUnits.ToLineLoadKnPerM(record.GetValue((int)IRobotBarUniformRecordValues.I_BURV_PZ)),
                        RobotLoadUnits.ToLineLoadKnPerM(record.GetValue((int)IRobotBarUniformRecordValues.I_BURV_PZ)));
                    break;

                case IRobotLoadRecordType.I_LRT_BAR_TRAPEZOIDALE:
                    yield return CreateBarLineLoad(
                        caseName,
                        category,
                        "Robot bar",
                        barLengthM,
                        RobotLoadUnits.ToLineLoadKnPerM(record.GetValue((int)IRobotBarTrapezoidaleRecordValues.I_BTRV_PZ1)),
                        RobotLoadUnits.ToLineLoadKnPerM(record.GetValue((int)IRobotBarTrapezoidaleRecordValues.I_BTRV_PZ2)));
                    break;

                case IRobotLoadRecordType.I_LRT_LINEAR_3D:
                    yield return CreateBarLineLoad(
                        caseName,
                        category,
                        "Robot bar",
                        barLengthM,
                        RobotLoadUnits.ToLineLoadKnPerM(record.GetValue((int)IRobotLinear3DRecordValues.I_L3DRV_PZ1)),
                        RobotLoadUnits.ToLineLoadKnPerM(record.GetValue((int)IRobotLinear3DRecordValues.I_L3DRV_PZ2)));
                    break;

                case IRobotLoadRecordType.I_LRT_UNIFORM:
                {
                    var pressure = RobotLoadUnits.ToPressureKnM2(
                        record.GetValue((int)IRobotUniformRecordValues.I_URV_PZ));
                    var width = tributaryWidthM > 0 ? tributaryWidthM : 0.0;
                    var lineFromSlab = width > 0 ? pressure * width : 0.0;
                    yield return new RobotBarLineLoadDetail
                    {
                        CaseName = caseName,
                        Category = category,
                        Source = width > 0 ? "Slab (q × b)" : "Slab area",
                        StartPositionRel = 0.0,
                        EndPositionRel = 1.0,
                        StartOffsetM = 0.0,
                        EndOffsetM = barLengthM,
                        IsAreaLoad = true,
                        AreaPressureKnM2 = pressure,
                        TributaryWidthM = width > 0 ? width : (double?)null,
                        StartForceKnPerM = lineFromSlab,
                        EndForceKnPerM = lineFromSlab
                    };
                    break;
                }

                case IRobotLoadRecordType.I_LRT_IN_CONTOUR:
                {
                    var pressure = RobotLoadUnits.ToPressureKnM2(
                        record.GetValue((int)IRobotInContourRecordValues.I_ICRV_PZ1));
                    var width = tributaryWidthM > 0 ? tributaryWidthM : 0.0;
                    var lineFromSlab = width > 0 ? pressure * width : 0.0;
                    yield return new RobotBarLineLoadDetail
                    {
                        CaseName = caseName,
                        Category = category,
                        Source = width > 0 ? "Contour (q × b)" : "Contour area",
                        StartPositionRel = 0.0,
                        EndPositionRel = 1.0,
                        StartOffsetM = 0.0,
                        EndOffsetM = barLengthM,
                        IsAreaLoad = true,
                        AreaPressureKnM2 = pressure,
                        TributaryWidthM = width > 0 ? width : (double?)null,
                        StartForceKnPerM = lineFromSlab,
                        EndForceKnPerM = lineFromSlab
                    };
                    break;
                }
            }
        }

        private static bool ShouldIncludeRecord(IRobotLoadRecord record, int barNumber)
        {
            if (RecordAppliesToBar(record.Objects, barNumber))
            {
                return true;
            }

            switch (record.Type)
            {
                case IRobotLoadRecordType.I_LRT_UNIFORM:
                case IRobotLoadRecordType.I_LRT_IN_CONTOUR:
                    return true;
                default:
                    return false;
            }
        }

        private static RobotBarLineLoadDetail CreateBarLineLoad(
            string caseName,
            string category,
            string source,
            double barLengthM,
            double startKnPerM,
            double endKnPerM)
        {
            return new RobotBarLineLoadDetail
            {
                CaseName = caseName,
                Category = category,
                Source = source,
                StartPositionRel = 0.0,
                EndPositionRel = 1.0,
                StartOffsetM = 0.0,
                EndOffsetM = barLengthM,
                StartForceKnPerM = startKnPerM,
                EndForceKnPerM = endKnPerM,
                IsAreaLoad = false
            };
        }

        private static bool RecordAppliesToBar(object objects, int barNumber)
        {
            var selection = objects as IRobotSelection;
            if (selection == null || selection.Count == 0)
            {
                return false;
            }

            for (var i = 1; i <= selection.Count; i++)
            {
                if (selection.Get(i) == barNumber)
                {
                    return true;
                }
            }

            return false;
        }

        private static string DescribeNature(IRobotCaseNature nature)
        {
            switch (nature)
            {
                case IRobotCaseNature.I_CN_PERMANENT:
                    return "Dead";
                case IRobotCaseNature.I_CN_EXPLOATATION:
                    return "Live";
                case IRobotCaseNature.I_CN_SNOW:
                    return "Snow";
                case IRobotCaseNature.I_CN_WIND:
                    return "Wind";
                default:
                    return nature.ToString();
            }
        }

        private List<RobotCaseInfo> ResolveCases(string caseFilter) =>
            RobotCaseResolver.ResolveForEnvelope(_loadCases.GetAllCases(), caseFilter);
    }
}
