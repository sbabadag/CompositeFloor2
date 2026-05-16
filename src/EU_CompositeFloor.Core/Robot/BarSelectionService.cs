using System;
using System.Collections.Generic;
using EU_CompositeFloor.Core.Com;
using EU_CompositeFloor.Core.Models;
using RobotOM;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Reads currently selected bar elements from the active RSA model.
    /// </summary>
    public sealed class BarSelectionService
    {
        private readonly RobotConnectionService _connection;

        public BarSelectionService(RobotConnectionService connection)
        {
            _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        }

        public IReadOnlyList<SelectedBarInfo> GetSelectedBars()
        {
            _connection.EnsureConnected();

            var bars = new List<SelectedBarInfo>();
            using (var scope = new ComScope())
            {
                var app = _connection.Application;
                var project = scope.Track(app.Project);
                var structure = scope.Track(project.Structure);
                var selection = scope.Track(structure.Selections);
                var barsServer = scope.Track(structure.Bars);

                IRobotSelection barSelection = null;
                try
                {
                    barSelection = selection.Get(IRobotObjectType.I_OT_BAR) as IRobotSelection;
                    if (barSelection == null || barSelection.Count == 0)
                    {
                        return bars;
                    }

                    scope.Track(barSelection);

                    for (var i = 1; i <= barSelection.Count; i++)
                    {
                        var barNumber = barSelection.Get(i);
                        IRobotBar bar = null;
                        try
                        {
                            bar = barsServer.Get(barNumber) as IRobotBar;
                            if (bar == null)
                            {
                                continue;
                            }

                            var sectionName = GetBarSectionName(bar);
                            bars.Add(new SelectedBarInfo
                            {
                                Number = barNumber,
                                CurrentSectionName = sectionName,
                                Label = bar.Name ?? $"Bar {barNumber}"
                            });
                        }
                        finally
                        {
                            ComReleaseHelper.Release(bar);
                        }
                    }
                }
                finally
                {
                    ComReleaseHelper.Release(barSelection);
                }
            }

            return bars;
        }

        private static string GetBarSectionName(IRobotBar bar)
        {
            IRobotLabel sectionLabel = null;
            try
            {
                sectionLabel = bar.GetLabel(IRobotLabelType.I_LT_BAR_SECTION) as IRobotLabel;
                return sectionLabel?.Name ?? string.Empty;
            }
            finally
            {
                ComReleaseHelper.Release(sectionLabel);
            }
        }
    }
}
