using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using EU_CompositeFloor.App.Models;
using EU_CompositeFloor.Core.Design;
using EU_CompositeFloor.Core.Models;
using EU_CompositeFloor.Core.Robot;

namespace EU_CompositeFloor.App.ViewModels
{
    public sealed class DesignShellViewModel : ViewModelBase, IDisposable
    {
        private readonly CompositeFloorDesignService _designService = new CompositeFloorDesignService();

        private DesignPageId _currentPage = DesignPageId.Geometry;
        private NavigationItem _selectedNavigationItem;
        private bool _isConnected;
        private string _cursorPosition = "x = 0,00 m   z = 0,00 m";
        private string _selectedBeamSection = "IPE 450";
        private SteelProfileInfo _selectedProfile;
        private EuropeanProfileFamily? _profileFamilyFilter;
        private string _statusMessage = "Connect to Robot Structural Analysis to begin.";
        private readonly ObservableCollection<RobotCaseInfo> _robotCases = new ObservableCollection<RobotCaseInfo>();
        private BarForceEnvelope _primaryEnvelope;
        private IReadOnlyList<BarForceEnvelope> _barEnvelopes = Array.Empty<BarForceEnvelope>();
        private IReadOnlyList<BarForceEnvelope> _designBarEnvelopes = Array.Empty<BarForceEnvelope>();
        private string _pluginCombinationDescription;
        private string _selectedAnalysisCase = "All";
        private bool _isBusy;
        private string _busyMessage = string.Empty;
        private bool _busyIsIndeterminate = true;
        private double _operationProgress;

        public DesignShellViewModel()
        {
            NavigationItems = new ObservableCollection<NavigationItem>(CreateNavigation());
            SelectedBars = new ObservableCollection<SelectedBarInfo>();
            AvailableProfiles = new ObservableCollection<SteelProfileInfo>();
            SectionComparison = new ObservableCollection<SectionComparisonRow>();
            LoadCaseMappings = new ObservableCollection<LoadCaseMappingItem>();
            LineLoads = new ObservableCollection<LineLoadItem>();
            BeamSpanResults = new ObservableCollection<BeamSpanResultItem>();
            DisplacementExtremes = new ObservableCollection<ExtremeResultItem>();
            ForceExtremes = new ObservableCollection<ExtremeResultItem>();
            NodalReactions = new ObservableCollection<NodalReactionItem>();
            PlanBeams = new ObservableCollection<PlanBeamItem>();
            RsaLoadCases = new ObservableCollection<string> { string.Empty };
            AnalysisCases = new ObservableCollection<string> { "All" };
            ReportLoadCases = new ObservableCollection<string>();

            SelectPageCommand = new RelayCommand<DesignPageId>(SelectPage);
            ConnectCommand = new RelayCommand(() => _ = ConnectAsync(), () => !IsBusy && !IsConnected);
            DisconnectCommand = new RelayCommand(() => _ = DisconnectAsync(), () => IsConnected && !IsBusy);
            RefreshSelectionCommand = new RelayCommand(() => _ = RefreshSelectionAsync(), () => IsConnected && !IsBusy);
            RefreshResultsCommand = new RelayCommand(() => _ = RefreshAnalysisResultsAsync(), () => IsConnected && !IsBusy);
            LoadProfilesCommand = new RelayCommand(() => _ = LoadProfilesAsync(), () => IsConnected && !IsBusy);
            AssignSectionCommand = new RelayCommand(() => _ = AssignSectionAsync(), () => CanAssignSection() && !IsBusy);
            DesignSelectedBeamCommand = new RelayCommand(() => _ = DesignSelectedBeamAsync(), () => !IsBusy);
            DesignAllBeamsCommand = new RelayCommand(() => _ = DesignAllBeamsAsync(), () => !IsBusy);
            OkCommand = new RelayCommand(() => Application.Current.MainWindow?.Close());
            CancelCommand = new RelayCommand(() => Application.Current.MainWindow?.Close());

            SelectedNavigationItem = NavigationItems.First();
            SeedSampleData();
        }

        public ObservableCollection<NavigationItem> NavigationItems { get; }
        public ObservableCollection<SelectedBarInfo> SelectedBars { get; }
        public ObservableCollection<SteelProfileInfo> AvailableProfiles { get; }
        public ObservableCollection<SectionComparisonRow> SectionComparison { get; }
        public ObservableCollection<LoadCaseMappingItem> LoadCaseMappings { get; }
        public ObservableCollection<LineLoadItem> LineLoads { get; }
        public ObservableCollection<BeamSpanResultItem> BeamSpanResults { get; }
        public ObservableCollection<ExtremeResultItem> DisplacementExtremes { get; }
        public ObservableCollection<ExtremeResultItem> ForceExtremes { get; }
        public ObservableCollection<NodalReactionItem> NodalReactions { get; }
        public ObservableCollection<PlanBeamItem> PlanBeams { get; }
        public ObservableCollection<RobotCaseInfo> RobotCases => _robotCases;
        public ObservableCollection<string> RsaLoadCases { get; }
        public ObservableCollection<string> AnalysisCases { get; }
        public ObservableCollection<string> ReportLoadCases { get; }

        public DesignPageId CurrentPage
        {
            get => _currentPage;
            private set => SetProperty(ref _currentPage, value);
        }

        public NavigationItem SelectedNavigationItem
        {
            get => _selectedNavigationItem;
            set
            {
                if (SetProperty(ref _selectedNavigationItem, value) && value != null)
                {
                    SelectPage(value.PageId);
                }
            }
        }

        public bool IsConnected
        {
            get => _isConnected;
            private set
            {
                if (SetProperty(ref _isConnected, value))
                {
                    OnPropertyChanged(nameof(ConnectionIndicatorBrush));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                if (SetProperty(ref _isBusy, value))
                {
                    OnPropertyChanged(nameof(BusyShowProgress));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public string BusyMessage
        {
            get => _busyMessage;
            private set => SetProperty(ref _busyMessage, value);
        }

        public bool BusyIsIndeterminate
        {
            get => _busyIsIndeterminate;
            private set
            {
                if (SetProperty(ref _busyIsIndeterminate, value))
                {
                    OnPropertyChanged(nameof(BusyShowProgress));
                }
            }
        }

        public bool BusyShowProgress => IsBusy && !BusyIsIndeterminate;

        public double OperationProgress
        {
            get => _operationProgress;
            set
            {
                var clamped = Math.Max(0, Math.Min(100, value));
                if (!SetProperty(ref _operationProgress, clamped))
                {
                    return;
                }

                if (Math.Abs(_designProgress - clamped) > 0.01)
                {
                    _designProgress = clamped;
                    OnPropertyChanged(nameof(DesignProgress));
                }
            }
        }

        public string StatusMessage
        {
            get => _statusMessage;
            private set => SetProperty(ref _statusMessage, value);
        }
        public string CursorPosition
        {
            get => _cursorPosition;
            set => SetProperty(ref _cursorPosition, value);
        }

        public string SelectedBeamSection
        {
            get => _selectedBeamSection;
            set => SetProperty(ref _selectedBeamSection, value);
        }

        public Brush ConnectionIndicatorBrush => new SolidColorBrush(
            IsConnected ? Color.FromRgb(46, 125, 50) : Color.FromRgb(198, 40, 40));

        public EuropeanProfileFamily? ProfileFamilyFilter
        {
            get => _profileFamilyFilter;
            set
            {
                if (SetProperty(ref _profileFamilyFilter, value) && IsConnected && !IsBusy)
                {
                    _ = LoadProfilesAsync();
                }
            }
        }

        public SteelProfileInfo SelectedProfile
        {
            get => _selectedProfile;
            set
            {
                if (SetProperty(ref _selectedProfile, value) && value != null)
                {
                    SelectedBeamSection = value.Name;
                    UpdateSectionComparison();
                }
            }
        }

        // Geometry / beam properties
        public string BeamLength { get; set; } = "6,00 m";
        public string BeamMaterial { get; set; } = "S275";
        public string YoungModulus { get; set; } = "205000,00 MN/m2";
        public string SteelStrength { get; set; } = "275,00 MN/m2";
        public string SupportCondition { get; set; } = "Simply Supported";
        public string DeckOrientation { get; set; } = "Perpendicular";
        public double DeckThicknessMm { get; set; }
        public double ConcreteThicknessMm { get; set; } = 160;
        public double ConcreteDensity { get; set; } = 25;
        public string SlabStiffness { get; set; } = "22914,40 MN/m2";
        public string ConcreteStrength { get; set; } = "20,00 MN/m2";
        public double FlangeWidthM
        {
            get => _flangeWidthM;
            set
            {
                if (SetProperty(ref _flangeWidthM, value) && IsConnected && !IsBusy)
                {
                    RefreshLineLoadsFromRobotCore();
                }
            }
        }

        private double _flangeWidthM = 1.50;
        public double RibSpacingMm { get; set; } = 188;
        public double RibSpanMm { get; set; } = 126;
        public double BottomRibWidthMm { get; set; } = 44;
        public double TopRibWidthMm { get; set; } = 62;
        public double RibDepthMm { get; set; } = 65;

        public double ShearStudDiameterMm
        {
            get => _shearStudDiameterMm;
            set
            {
                if (SetProperty(ref _shearStudDiameterMm, value))
                {
                    _designService.SlabProperties.ShearStudDiameterMm = value;
                }
            }
        }

        public double ShearStudSpacingMm
        {
            get => _shearStudSpacingMm;
            set
            {
                if (SetProperty(ref _shearStudSpacingMm, value))
                {
                    _designService.SlabProperties.ShearStudSpacingMm = value;
                }
            }
        }

        private double _shearStudDiameterMm = 19;
        private double _shearStudSpacingMm = 200;
        private double _lastUtilization;
        private CompositeDesignInput _lastDesignInput;
        private bool _designOnlyInnerSubBeams = true;
        private bool _designAllSelectedBeams;
        private string _beamScopeSummary = "Select floor beams in Robot, then Connect.";

        public bool DesignOnlyInnerSubBeams
        {
            get => _designOnlyInnerSubBeams;
            set
            {
                if (SetProperty(ref _designOnlyInnerSubBeams, value) && SelectedBars.Count > 0)
                {
                    ReclassifySelectedBars();
                }
            }
        }

        /// <summary>
        /// When Robot member type cannot be read, design every selected horizontal bar.
        /// </summary>
        public bool DesignAllSelectedBeams
        {
            get => _designAllSelectedBeams;
            set
            {
                if (SetProperty(ref _designAllSelectedBeams, value) && SelectedBars.Count > 0)
                {
                    ReclassifySelectedBars();
                }
            }
        }

        public string BeamScopeSummary
        {
            get => _beamScopeSummary;
            private set => SetProperty(ref _beamScopeSummary, value);
        }

        // Loads page
        public string SelectedLoadFilter
        {
            get => _selectedLoadFilter;
            set
            {
                if (SetProperty(ref _selectedLoadFilter, value) && IsConnected && !IsBusy)
                {
                    RefreshLineLoadsFromRobotCore();
                }
            }
        }

        private string _selectedLoadFilter = "All";

        public string LoadsSummary
        {
            get => _loadsSummary;
            private set => SetProperty(ref _loadsSummary, value);
        }

        private string _loadsSummary =
            "Line loads are read from Robot. Area loads (kN/m²) are converted with w = q × b using Flange width (m) from Geometry.";

        // Static calculations display options
        public string SelectedAnalysisCase
        {
            get => _selectedAnalysisCase;
            set
            {
                if (SetProperty(ref _selectedAnalysisCase, value) && IsConnected && !IsBusy)
                {
                    _ = RefreshAnalysisResultsAsync();
                }
            }
        }
        public bool ShowReactions { get; set; } = true;
        public bool ShowDisplacements { get; set; } = true;
        public bool IncludeCamber { get; set; }
        public bool ShowInternalForces { get; set; } = true;
        public bool ShowShear { get; set; } = true;
        public bool ShowMoment { get; set; } = true;

        // Design page
        public string Camber { get; set; } = "0,00 m";
        public bool IsComposite { get; set; } = true;
        public string DesignMoment
        {
            get => _designMoment;
            set => SetProperty(ref _designMoment, value);
        }

        public string AppliedMomentDisplay
        {
            get => _appliedMomentDisplay;
            set => SetProperty(ref _appliedMomentDisplay, value);
        }

        public string MomentResistanceDisplay
        {
            get => _momentResistanceDisplay;
            set => SetProperty(ref _momentResistanceDisplay, value);
        }

        public string CostEstimate
        {
            get => _costEstimate;
            set => SetProperty(ref _costEstimate, value);
        }

        public string SteelTensileForce
        {
            get => _steelTensileForce;
            set => SetProperty(ref _steelTensileForce, value);
        }

        public string ConcreteCompression
        {
            get => _concreteCompression;
            set => SetProperty(ref _concreteCompression, value);
        }

        public string SteelCompression
        {
            get => _steelCompression;
            set => SetProperty(ref _steelCompression, value);
        }
        public bool PickBestSection { get; set; } = true;
        public bool DesignComposite { get; set; }
        public bool DesignNonComposite { get; set; }

        public bool SuppressSpanDepthCheck
        {
            get => _suppressSpanDepthCheck;
            set => SetProperty(ref _suppressSpanDepthCheck, value);
        }

        public bool UseCompositeDesign => !DesignNonComposite;
        public string FailureMode
        {
            get => _failureMode;
            set => SetProperty(ref _failureMode, value);
        }

        public string UtilizationRatio
        {
            get => _utilizationRatio;
            set => SetProperty(ref _utilizationRatio, value);
        }
        public bool DesignPassed
        {
            get => _designPassed;
            set => SetProperty(ref _designPassed, value);
        }

        public double DesignProgress
        {
            get => _designProgress;
            set => SetProperty(ref _designProgress, value);
        }

        public string DegreeOfConnectionDisplay
        {
            get => _degreeOfConnectionDisplay;
            set => SetProperty(ref _degreeOfConnectionDisplay, value);
        }

        private bool _designPassed;
        private bool _suppressSpanDepthCheck;
        private double _designProgress;
        private string _degreeOfConnectionDisplay = "η = —";
        private string _designMoment = "—";
        private string _appliedMomentDisplay = "—";
        private string _momentResistanceDisplay = "—";
        private string _costEstimate = "—";
        private string _steelTensileForce = "—";
        private string _concreteCompression = "—";
        private string _steelCompression = "—";
        private string _failureMode = "—";
        private string _utilizationRatio = "—";

        // Report options
        public bool ReportSlab { get; set; } = true;
        public bool ReportSupports { get; set; } = true;
        public bool ReportCases { get; set; }
        public bool ReportLoads { get; set; } = true;
        public bool ReportExtremeValues { get; set; } = true;
        public bool ReportDetailedResults { get; set; } = true;
        public bool ReportSelectedLoadCase { get; set; }
        public string ReportSelectedCase { get; set; } = "Unfactored";
        public bool ReportDesignSettings { get; set; }
        public bool ReportDesignResults { get; set; }
        public bool ReportNodeNumbers { get; set; } = true;
        public bool ReportSection { get; set; } = true;
        public bool ReportDrawingSupports { get; set; }
        public bool ReportDrawingResults { get; set; } = true;
        public bool ReportStuds { get; set; }

        public ObservableCollection<string> DesignFailures { get; } = new ObservableCollection<string> { "Span/Depth Ratio" };

        public RelayCommand<DesignPageId> SelectPageCommand { get; }
        public RelayCommand ConnectCommand { get; }
        public RelayCommand DisconnectCommand { get; }
        public RelayCommand RefreshSelectionCommand { get; }
        public RelayCommand RefreshResultsCommand { get; }
        public RelayCommand LoadProfilesCommand { get; }
        public RelayCommand AssignSectionCommand { get; }
        public RelayCommand DesignSelectedBeamCommand { get; }
        public RelayCommand DesignAllBeamsCommand { get; }
        public RelayCommand OkCommand { get; }
        public RelayCommand CancelCommand { get; }

        private void SelectPage(DesignPageId pageId) => CurrentPage = pageId;

        private static NavigationItem[] CreateNavigation() => new[]
        {
            new NavigationItem { Category = "Data", Title = "Geometry", PageId = DesignPageId.Geometry, Glyph = "▬" },
            new NavigationItem { Category = "Data", Title = "Cases and combinations", PageId = DesignPageId.CasesAndCombinations, Glyph = "123" },
            new NavigationItem { Category = "Data", Title = "Loads", PageId = DesignPageId.Loads, Glyph = "↓" },
            new NavigationItem { Category = "Results", Title = "Static calculations", PageId = DesignPageId.StaticCalculations, Glyph = "⌒" },
            new NavigationItem { Category = "Results", Title = "Extreme results", PageId = DesignPageId.ExtremeResults, Glyph = "◠" },
            new NavigationItem { Category = "Results", Title = "Design", PageId = DesignPageId.Design, Glyph = "I" },
            new NavigationItem { Category = "Results", Title = "Report", PageId = DesignPageId.Report, Glyph = "▤" }
        };

        private void SeedSampleData()
        {
            LoadCaseMappings.Add(new LoadCaseMappingItem { Index = 1, Name = "Construction Dead (CD)", Nature = "Construction Dead", RsaLoadCase = string.Empty });
            LoadCaseMappings.Add(new LoadCaseMappingItem { Index = 2, Name = "Construction Live (CL)", Nature = "Construction Live", RsaLoadCase = string.Empty });
            LoadCaseMappings.Add(new LoadCaseMappingItem { Index = 3, Name = "Dead (D)", Nature = "Dead", RsaLoadCase = string.Empty });
            LoadCaseMappings.Add(new LoadCaseMappingItem { Index = 4, Name = "Live (L)", Nature = "Live", RsaLoadCase = "LL1" });
            LoadCaseMappings.Add(new LoadCaseMappingItem { Index = 5, Name = "Material (M)", Nature = "Material", RsaLoadCase = "DL1" });
            LoadCaseMappings.Add(new LoadCaseMappingItem { Index = 6, Name = "Roof (R)", Nature = "Roof", RsaLoadCase = string.Empty });
            LoadCaseMappings.Add(new LoadCaseMappingItem { Index = 7, Name = "Snow (S)", Nature = "Snow", RsaLoadCase = string.Empty });

            UpdateSectionComparison();
            RefreshPlanBeams();
        }

        private void UpdateSectionComparison()
        {
            SectionComparison.Clear();
            SectionComparison.Add(new SectionComparisonRow { Property = "Name", RsaValue = SelectedBeamSection, CurrentValue = SelectedProfile?.Name ?? SelectedBeamSection });
            SectionComparison.Add(new SectionComparisonRow { Property = "A", RsaValue = "—", CurrentValue = "—" });
            SectionComparison.Add(new SectionComparisonRow { Property = "I", RsaValue = "—", CurrentValue = "—" });
            SectionComparison.Add(new SectionComparisonRow { Property = "Z", RsaValue = "—", CurrentValue = "—" });
        }

        private void RefreshPlanBeams()
        {
            PlanBeams.Clear();

            var bars = SelectedBars.OrderBy(b => b.Number).ToList();
            var count = bars.Count > 0 ? bars.Count : 5;

            for (var i = 0; i < count; i++)
            {
                var z = -4 + i * 2.0;
                var utilColor = UtilizationBrush(_lastUtilization);
                var sectionLabel = bars.Count > 0
                    ? (bars[i].CurrentSectionName ?? $"Bar {bars[i].Number}")
                    : SelectedBeamSection;
                var isPrimary = bars.Count == 0 ? i == 2 : i == 0;
                PlanBeams.Add(new PlanBeamItem
                {
                    SectionName = sectionLabel,
                    X1 = -8, Z1 = z, X2 = 8, Z2 = z,
                    IsSelected = isPrimary,
                    Stroke = new SolidColorBrush(isPrimary ? Color.FromRgb(63, 81, 181) : utilColor),
                    StrokeThickness = isPrimary ? 4 : 1.5
                });
            }
        }

        private static Color UtilizationBrush(double utilization)
        {
            if (utilization <= 0)
            {
                return Color.FromRgb(120, 144, 156);
            }

            if (utilization < 0.25)
            {
                return Color.FromRgb(0, 188, 212);
            }

            if (utilization < 0.50)
            {
                return Color.FromRgb(76, 175, 80);
            }

            if (utilization < 0.75)
            {
                return Color.FromRgb(255, 193, 7);
            }

            if (utilization < 1.0)
            {
                return Color.FromRgb(255, 152, 0);
            }

            return Color.FromRgb(229, 57, 53);
        }

        public void BeginBusy(string message, bool indeterminate)
        {
            BusyMessage = message;
            BusyIsIndeterminate = indeterminate;
            OperationProgress = 0;
            IsBusy = true;
        }

        public void EndBusy()
        {
            IsBusy = false;
            BusyIsIndeterminate = true;
            _operationProgress = 0;
            OnPropertyChanged(nameof(OperationProgress));
            _designProgress = 0;
            OnPropertyChanged(nameof(DesignProgress));
        }

        public void UpdateBusyMessage(string message) => BusyMessage = message;

        public void ReportProgress(double percent)
        {
            var clamped = Math.Max(0, Math.Min(100, percent));
            if (BusyIsIndeterminate)
            {
                BusyIsIndeterminate = false;
            }

            OperationProgress = clamped;
        }

        private async Task ConnectAsync()
        {
            await BusyOperationRunner.RunAsync(
                this,
                "Connecting to Robot Structural Analysis…",
                true,
                progress =>
                {
                    try
                    {
                        _designService.Connect();
                        IsConnected = true;
                        UpdateBusyMessage("Loading cases, selection, and results…");
                        progress(15);
                        SyncRobotLoadCases();
                        progress(35);
                        RefreshSelectionCore();
                        progress(55);
                        LoadProfilesCore();
                        progress(75);
                        RefreshResultsFromRobotCore();
                        RefreshDesignEnvelopesFromRobot();
                        RefreshLineLoadsFromRobotCore();
                        progress(100);
                        StatusMessage = "Connected to Robot Structural Analysis.";
                    }
                    catch (RobotConnectionException ex)
                    {
                        IsConnected = false;
                        StatusMessage = ex.Message;
                        MessageBox.Show(ex.Message, "Connection Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }).ConfigureAwait(true);
        }

        private Task DisconnectAsync()
        {
            return BusyOperationRunner.RunAsync(
                this,
                "Disconnecting…",
                true,
                _ =>
                {
                    _designService.Disconnect();
                    IsConnected = false;
                    SelectedBars.Clear();
                    AvailableProfiles.Clear();
                    StatusMessage = "Disconnected from Robot.";
                });
        }

        private Task RefreshSelectionAsync()
        {
            return BusyOperationRunner.RunAsync(
                this,
                "Reading selection from Robot…",
                true,
                progress =>
                {
                    RefreshSelectionCore();
                    progress(40);
                    if (IsConnected)
                    {
                        UpdateBusyMessage("Loading results from Robot…");
                        RefreshResultsFromRobotCore();
                        RefreshDesignEnvelopesFromRobot();
                        RefreshLineLoadsFromRobotCore();
                    }

                    progress(100);
                });
        }

        private Task RefreshResultsFromRobotAsync() => RefreshAnalysisResultsAsync();

        private void RefreshSelectionCore()
        {
            SelectedBars.Clear();
            foreach (var bar in _designService.RefreshSelection(DesignOnlyInnerSubBeams, DesignAllSelectedBeams))
            {
                SelectedBars.Add(bar);
            }

            if (SelectedBars.Count > 0)
            {
                var primary = GetDesignableBars().FirstOrDefault() ?? SelectedBars[0];
                SelectedBeamSection = primary.CurrentSectionName;
            }

            UpdateBeamScopeSummary();
            RefreshPlanBeams();
            if (IsConnected)
            {
                RefreshLineLoadsFromRobotCore();
            }
        }

        private void RefreshLineLoadsFromRobotCore()
        {
            LineLoads.Clear();

            if (!IsConnected)
            {
                return;
            }

            var bar = GetDesignableBars().FirstOrDefault() ?? SelectedBars.FirstOrDefault();
            if (bar == null)
            {
                LoadsSummary = "Select a beam in Robot to display loads.";
                return;
            }

            try
            {
                var tributaryM = FlangeWidthM > 0 ? FlangeWidthM : 0.0;
                var details = _designService.GetBarLineLoads(
                    bar.Number,
                    SelectedLoadFilter ?? "All",
                    tributaryM);

                if (details.Count == 0)
                {
                    LoadsSummary =
                        $"No loads on bar {bar.Number} for case '{SelectedLoadFilter}'. Check RSA load definitions.";
                    return;
                }

                foreach (var detail in details)
                {
                    LineLoads.Add(ToLineLoadItem(detail));
                }

                LoadsSummary = tributaryM > 0
                    ? $"Bar {bar.Number}: RSA loads. Slab line load w = q × {tributaryM:0.###} m (Flange width)."
                    : $"Bar {bar.Number}: RSA loads. Set Flange width (m) on Geometry to convert kN/m² to kN/m.";
            }
            catch (Exception ex)
            {
                LoadsSummary = "Could not read loads: " + ex.Message;
            }
        }

        private static LineLoadItem ToLineLoadItem(RobotBarLineLoadDetail detail)
        {
            string FormatForce(double value, bool isArea)
            {
                var unit = isArea ? "kN/m²" : "kN/m";
                return $"{FormatNumber(value)} {unit}";
            }

            if (detail.IsAreaLoad)
            {
                var areaText = $"q = {FormatForce(detail.AreaPressureKnM2, true)}";
                var lineText = detail.TributaryWidthM.HasValue
                    ? $"w = {FormatForce(detail.StartForceKnPerM, false)}"
                    : "w = q × b (set Flange width)";
                return new LineLoadItem
                {
                    Index = detail.Index,
                    StartLength = FormatNumber(detail.StartPositionRel),
                    EndLength = FormatNumber(detail.EndPositionRel),
                    StartOffset = FormatLengthM(detail.StartOffsetM),
                    EndOffset = FormatLengthM(detail.EndOffsetM),
                    StartForce = areaText,
                    EndForce = lineText,
                    Source = detail.Source,
                    Category = detail.Category
                };
            }

            return new LineLoadItem
            {
                Index = detail.Index,
                StartLength = FormatNumber(detail.StartPositionRel),
                EndLength = FormatNumber(detail.EndPositionRel),
                StartOffset = FormatLengthM(detail.StartOffsetM),
                EndOffset = FormatLengthM(detail.EndOffsetM),
                StartForce = FormatForce(detail.StartForceKnPerM, false),
                EndForce = FormatForce(detail.EndForceKnPerM, false),
                Source = detail.Source,
                Category = detail.Category
            };
        }

        private static string FormatNumber(double value) =>
            value.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));

        private static string FormatLengthM(double meters) =>
            $"{FormatNumber(meters)} m";

        private void ReclassifySelectedBars()
        {
            var bars = SelectedBars.ToList();
            _designService.BarClassifier.Classify(bars, DesignOnlyInnerSubBeams, DesignAllSelectedBeams);
            SelectedBars.Clear();
            foreach (var bar in bars)
            {
                SelectedBars.Add(bar);
            }

            UpdateBeamScopeSummary();
        }

        private IEnumerable<SelectedBarInfo> GetDesignableBars() =>
            SelectedBars.Where(b => b.IsDesignable);

        private void UpdateBeamScopeSummary()
        {
            var total = SelectedBars.Count;
            if (total == 0)
            {
                BeamScopeSummary = "Select floor beams in Robot, then Connect.";
                return;
            }

            var designable = SelectedBars.Count(b => b.IsDesignable);
            var excluded = total - designable;
            if (designable == 0)
            {
                var roles = SelectedBars
                    .GroupBy(b => b.Role)
                    .Select(g => $"{g.Count()} {DescribeRoleShort(g.Key)}")
                    .ToList();
                BeamScopeSummary =
                    "No composite members in selection. " +
                    string.Join(", ", roles) +
                    ". Enable 'Design all selected beams' on Geometry, or assign NERVUR via Member type → Apply. Check Role column for detected type.";
                return;
            }

            BeamScopeSummary = excluded == 0
                ? $"{designable} inner sub-beam(s) ready for composite design."
                : $"{designable} inner sub-beam(s) for composite design. {excluded} frame/column member(s) stay in RSA.";
        }

        private static string DescribeRoleShort(BarMemberRole role)
        {
            switch (role)
            {
                case BarMemberRole.InnerSubBeam:
                    return "composite";
                case BarMemberRole.FrameBeam:
                    return "frame/girder";
                case BarMemberRole.Column:
                    return "column";
                case BarMemberRole.Other:
                    return "not composite";
                default:
                    return "unknown";
            }
        }

        private Dictionary<int, SelectedBarInfo> BuildBarLookup() =>
            SelectedBars.ToDictionary(b => b.Number, b => b);

        private IEnumerable<BarForceEnvelope> GetDesignEnvelopes()
        {
            var source = _designBarEnvelopes.Count > 0 ? _designBarEnvelopes : _barEnvelopes;
            if (source.Count == 0)
            {
                return source;
            }

            var designable = new HashSet<int>(GetDesignableBars().Select(b => b.Number));
            return source.Where(e => designable.Contains(e.BarNumber));
        }

        private Task RefreshAnalysisResultsAsync()
        {
            return BusyOperationRunner.RunAsync(
                this,
                "Loading results from Robot…",
                true,
                _ =>
                {
                    try
                    {
                        RefreshResultsFromRobotCore();
                        RefreshDesignEnvelopesFromRobot();
                    }
                    catch (RobotResultsException ex)
                    {
                        StatusMessage = ex.Message;
                        MessageBox.Show(ex.Message, "Robot Results", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (Exception ex)
                    {
                        StatusMessage = "Failed to read results from Robot.";
                        MessageBox.Show(ex.Message, "Robot Results", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                });
        }

        private void SyncRobotLoadCases()
        {
            _robotCases.Clear();
            RsaLoadCases.Clear();
            AnalysisCases.Clear();
            ReportLoadCases.Clear();

            RsaLoadCases.Add(string.Empty);
            AnalysisCases.Add("All");

            AnalysisCases.Add(CompositeFloorCombinationDefinition.PluginUlsFilterName);

            foreach (var item in _designService.GetRobotLoadCases())
            {
                _robotCases.Add(item);
                if (item.Kind == RobotCaseKind.LoadCase)
                {
                    RsaLoadCases.Add(item.Name);
                    AnalysisCases.Add(item.Name);
                }

                ReportLoadCases.Add(item.Name);
            }

            PushLoadMappingsToDesignService();
            SelectedAnalysisCase = CompositeFloorCombinationDefinition.PluginUlsFilterName;
        }

        private void PushLoadMappingsToDesignService()
        {
            _designService.SetLoadMappings(BuildCompositeFloorLoadMappings());
        }

        private List<CompositeFloorLoadMapping> BuildCompositeFloorLoadMappings()
        {
            return LoadCaseMappings
                .Select(m => new CompositeFloorLoadMapping
                {
                    Name = m.Name,
                    Nature = m.Nature,
                    RsaLoadCase = m.RsaLoadCase
                })
                .ToList();
        }

        private void RefreshResultsFromRobotCore()
        {
            var snapshot = _designService.PullResultsFromRobot(SelectedAnalysisCase, forStructuralDesign: false);
            ApplyResultsSnapshot(snapshot);
            StatusMessage = BuildResultsStatusMessage(snapshot.BarEnvelopes);
        }

        private void RefreshDesignEnvelopesFromRobot()
        {
            PushLoadMappingsToDesignService();
            _designBarEnvelopes = _designService
                .PullResultsFromRobot(SelectedAnalysisCase, forStructuralDesign: true)
                .BarEnvelopes;
            _pluginCombinationDescription = _designBarEnvelopes.Count > 0
                ? _designBarEnvelopes[0].CaseName
                : null;
        }

        private string BuildResultsStatusMessage(IReadOnlyList<BarForceEnvelope> envelopes)
        {
            var med = GetMaxMomentKnm(envelopes);
            if (med <= 0)
            {
                return $"No My bending in case '{SelectedAnalysisCase}'. Select LL1/DL1 or run analysis, then refresh.";
            }

            return $"Results from Robot ({envelopes.Count} bar(s), max |My|={med:F1} kN·m, case: {SelectedAnalysisCase}).";
        }

        /// <summary>
        /// Syncs RSA bar selection and pulls fresh force envelopes before design.
        /// </summary>
        private void RefreshRobotDataForDesign(Action<double> reportProgress = null)
        {
            reportProgress?.Invoke(5);
            RefreshSelectionCore();
            reportProgress?.Invoke(15);
            RefreshResultsFromRobotCore();
            RefreshDesignEnvelopesFromRobot();
            reportProgress?.Invoke(25);
        }

        private static bool EnsureConnectedForDesign(bool isConnected)
        {
            if (isConnected)
            {
                return true;
            }

            MessageBox.Show(
                "Connect to Robot Structural Analysis before running composite design so forces are read from the current model.",
                "Robot connection required",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return false;
        }

        private void ApplyResultsSnapshot(RobotModelResultsSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            BeamSpanResults.Clear();
            DisplacementExtremes.Clear();
            ForceExtremes.Clear();
            NodalReactions.Clear();

            var barLookup = BuildBarLookup();

            foreach (var envelope in snapshot.BarEnvelopes)
            {
                barLookup.TryGetValue(envelope.BarNumber, out var barInfo);
                BeamSpanResults.Add(new BeamSpanResultItem
                {
                    Role = barInfo?.RoleDescription ?? "—",
                    Designable = barInfo != null && barInfo.IsDesignable ? "Yes" : "No",
                    Span = envelope.SpanLabel,
                    Vmin = RobotResultFormatter.ForceKn(envelope.VminKn),
                    Vmax = RobotResultFormatter.ForceKn(envelope.VmaxKn),
                    Mmin = RobotResultFormatter.MomentKnm(envelope.MminKnm),
                    Mmax = RobotResultFormatter.MomentKnm(envelope.MmaxKnm),
                    DeltaMin = RobotResultFormatter.DeflectionMm(envelope.DeltaMinMm),
                    DeltaMax = RobotResultFormatter.DeflectionMm(envelope.DeltaMaxMm),
                    DeltaMinCamber = RobotResultFormatter.DeflectionMm(envelope.DeltaMinMm),
                    DeltaMaxCamber = RobotResultFormatter.DeflectionMm(envelope.DeltaMaxMm)
                });

                BeamLength = RobotResultFormatter.LengthM(envelope.LengthM);
            }

            _barEnvelopes = snapshot.BarEnvelopes ?? Array.Empty<BarForceEnvelope>();
            _primaryEnvelope = snapshot.PrimaryBar;
            if (_primaryEnvelope != null)
            {
                DisplacementExtremes.Add(new ExtremeResultItem
                {
                    Symbol = "Δ_min",
                    Value = RobotResultFormatter.DeflectionMm(_primaryEnvelope.DeltaMinMm),
                    Position = RobotResultFormatter.PositionM(_primaryEnvelope.DeltaMinPositionM),
                    LoadCase = SelectedAnalysisCase
                });
                DisplacementExtremes.Add(new ExtremeResultItem
                {
                    Symbol = "Δ_max",
                    Value = RobotResultFormatter.DeflectionMm(_primaryEnvelope.DeltaMaxMm),
                    Position = RobotResultFormatter.PositionM(_primaryEnvelope.DeltaMaxPositionM),
                    LoadCase = SelectedAnalysisCase
                });
                ForceExtremes.Add(new ExtremeResultItem
                {
                    Symbol = "V_min",
                    Value = RobotResultFormatter.ForceKn(_primaryEnvelope.VminKn),
                    Position = RobotResultFormatter.PositionM(_primaryEnvelope.VminPositionM),
                    LoadCase = SelectedAnalysisCase
                });
                ForceExtremes.Add(new ExtremeResultItem
                {
                    Symbol = "V_max",
                    Value = RobotResultFormatter.ForceKn(_primaryEnvelope.VmaxKn),
                    Position = RobotResultFormatter.PositionM(_primaryEnvelope.VmaxPositionM),
                    LoadCase = SelectedAnalysisCase
                });
                ForceExtremes.Add(new ExtremeResultItem
                {
                    Symbol = "M_min",
                    Value = RobotResultFormatter.MomentKnm(_primaryEnvelope.MminKnm),
                    Position = RobotResultFormatter.PositionM(_primaryEnvelope.MminPositionM),
                    LoadCase = SelectedAnalysisCase
                });
                ForceExtremes.Add(new ExtremeResultItem
                {
                    Symbol = "M_max",
                    Value = RobotResultFormatter.MomentKnm(_primaryEnvelope.MmaxKnm),
                    Position = RobotResultFormatter.PositionM(_primaryEnvelope.MmaxPositionM),
                    LoadCase = SelectedAnalysisCase
                });
            }

            foreach (var reaction in snapshot.SupportReactions)
            {
                NodalReactions.Add(new NodalReactionItem
                {
                    Node = reaction.NodeNumber,
                    Rz = RobotResultFormatter.ForceKn(reaction.RzKn),
                    Rm = RobotResultFormatter.MomentKnm(reaction.MyKnm)
                });
            }

            SyncRobotForcesPreview();
        }

        private void SyncRobotForcesPreview()
        {
            var med = GetDisplayMomentKnm();
            var ulsMed = _designBarEnvelopes.Count > 0
                ? GetMaxMomentKnm(GetDesignEnvelopes().ToList())
                : 0;
            AppliedMomentDisplay = med > 0
                ? ulsMed > med && ulsMed > 0
                    ? $"{med:F2} kN·m ({SelectedAnalysisCase})  |  ULS MEd≈{ulsMed:F0} kN·m"
                    : $"{med:F2} kN·m ({SelectedAnalysisCase})"
                : ulsMed > 0
                    ? $"ULS MEd≈{ulsMed:F0} kN·m"
                    : "—";
            MomentResistanceDisplay = "—";
            DesignMoment = "—";
            DegreeOfConnectionDisplay = med > 0
                ? "Run design to calculate η and Mn,Rd."
                : "No My moments — select LL1 or a ULS combination.";
        }

        private static double GetMaxMomentKnm(IReadOnlyList<BarForceEnvelope> envelopes)
        {
            if (envelopes == null || envelopes.Count == 0)
            {
                return 0;
            }

            return envelopes.Max(e => Math.Max(Math.Abs(e.MmaxKnm), Math.Abs(e.MminKnm)));
        }

        private double GetDisplayMomentKnm()
        {
            if (_barEnvelopes.Count > 0)
            {
                var designable = new HashSet<int>(GetDesignableBars().Select(b => b.Number));
                var ribs = designable.Count > 0
                    ? _barEnvelopes.Where(e => designable.Contains(e.BarNumber)).ToList()
                    : _barEnvelopes.ToList();
                var fromRibs = GetMaxMomentKnm(ribs);
                if (fromRibs > 0)
                {
                    return fromRibs;
                }
            }

            return ParseAppliedMoment();
        }

        private Task LoadProfilesAsync()
        {
            return BusyOperationRunner.RunAsync(
                this,
                "Loading profile catalog…",
                true,
                _ => LoadProfilesCore());
        }

        private void LoadProfilesCore()
        {
            AvailableProfiles.Clear();
            foreach (var profile in _designService.LoadEuropeanProfiles(ProfileFamilyFilter))
            {
                AvailableProfiles.Add(profile);
            }

            SelectedProfile = AvailableProfiles.FirstOrDefault();
        }

        private bool CanAssignSection() =>
            IsConnected && SelectedProfile != null && GetDesignableBars().Any() && !IsBusy;

        private Task AssignSectionAsync()
        {
            return BusyOperationRunner.RunAsync(
                this,
                $"Assigning {SelectedProfile.Name} in Robot…",
                true,
                _ =>
                {
                    var count = _designService.AssignSelectedProfile(
                        SelectedBars.ToList(),
                        SelectedProfile,
                        BeamMaterial,
                        DesignOnlyInnerSubBeams);
                    StatusMessage = count > 0
                        ? $"Assigned '{SelectedProfile.Name}' to {count} inner sub-beam(s). Frame members unchanged in RSA."
                        : "No inner sub-beams in the current selection to assign.";
                    RefreshSelectionCore();
                });
        }

        private Task DesignSelectedBeamAsync()
        {
            return BusyOperationRunner.RunAsync(
                this,
                "Running composite design…",
                false,
                progress =>
                {
                    try
                    {
                        if (!EnsureConnectedForDesign(IsConnected))
                        {
                            return;
                        }

                        UpdateBusyMessage("Reading selection and forces from Robot…");
                        RefreshRobotDataForDesign(progress);

                        var designable = GetDesignableBars().ToList();
                        if (designable.Count == 0)
                        {
                            MessageBox.Show(
                                "No inner sub-beams in the selection. Frame beams and columns are designed in RSA only.",
                                "Composite design",
                                MessageBoxButton.OK,
                                MessageBoxImage.Information);
                            return;
                        }

                        progress(35);
                        var input = BuildDesignInput();
                        var envelope = GetDesignEnvelopes()
                            .OrderByDescending(e => Math.Max(Math.Abs(e.MmaxKnm), Math.Abs(e.MminKnm)))
                            .FirstOrDefault();
                        if (envelope != null)
                        {
                            input = CompositeFloorDesignService.BuildInputForEnvelope(input, envelope);
                        }

                        if (input.AppliedMomentKnm < 0.01 && input.AppliedShearKn < 0.01 && input.AppliedDeflectionMm < 0.01)
                        {
                            MessageBox.Show(
                                "Robot returned zero design forces for the selected case. Run static analysis in RSA, pick a ULS combination in Analysis case (or map cases on Cases page), then refresh results.",
                                "Composite design",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                            return;
                        }

                        progress(55);
                        var result = _designService.RunDesign(input, ProfileFamilyFilter ?? EuropeanProfileFamily.IPE);
                        _lastDesignInput = input;
                        progress(90);
                        ApplyDesignResult(result);

                        if (PickBestSection && result.Passed)
                        {
                            var matched = AvailableProfiles.FirstOrDefault(
                                p => string.Equals(p.Name, result.ProfileName, StringComparison.OrdinalIgnoreCase));
                            if (matched != null)
                            {
                                SelectedProfile = matched;
                            }
                        }

                        progress(100);
                        var moment = input.AppliedMomentKnm;
                        var shear = input.AppliedShearKn;
                        var spanMm = input.SpanMm;
                        StatusMessage = result.Passed
                            ? $"Design OK — {result.ProfileName} (MEd={moment:F0}, VEd={shear:F0} kN, L={spanMm / 1000.0:F2} m, {result.GoverningCheck} {result.GoverningUtilization:P0}, fresh RSA forces)."
                            : $"Design FAILED — {result.ProfileName}, MEd={moment:F0} kN·m, VEd={shear:F0} kN, {result.GoverningCheck} {result.GoverningUtilization:P0}.";
                    }
                    catch (RobotResultsException ex)
                    {
                        StatusMessage = ex.Message;
                        MessageBox.Show(ex.Message, "Robot Results", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (InvalidOperationException ex)
                    {
                        MessageBox.Show(ex.Message, "Composite design", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (Exception ex)
                    {
                        StatusMessage = "Composite design calculation failed.";
                        MessageBox.Show(ex.Message, "Design Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                });
        }

        private Task DesignAllBeamsAsync()
        {
            return BusyOperationRunner.RunAsync(
                this,
                "Finding best section…",
                false,
                progress =>
                {
                    try
                    {
                        if (!EnsureConnectedForDesign(IsConnected))
                        {
                            return;
                        }

                        if (AvailableProfiles.Count == 0)
                        {
                            LoadProfilesCore();
                        }

                        UpdateBusyMessage("Reading selection and forces from Robot…");
                        RefreshRobotDataForDesign(progress);

                        var template = BuildDesignInput();
                        template.Mode = CompositeDesignMode.PickBestSection;
                        progress(40);

                        var outcomes = _designService.DesignInnerSubBeams(
                            template,
                            SelectedBars.ToList(),
                            _designBarEnvelopes.Count > 0 ? _designBarEnvelopes : _barEnvelopes,
                            BeamMaterial,
                            assignPassingSections: true);

                        progress(90);
                        var designed = outcomes.Where(o => o.WasDesigned).ToList();
                        var passed = designed.Where(o => o.DesignResult?.Passed == true).ToList();
                        PerBarDesignResult summaryOutcome = null;
                        if (designed.Count > 0)
                        {
                            summaryOutcome = passed.Count > 0
                                ? passed.OrderBy(o => o.DesignResult.GoverningUtilization).First()
                                : designed.OrderByDescending(o => o.DesignResult.GoverningUtilization).First();
                            _lastDesignInput = summaryOutcome.DesignInput;
                        }

                        RefreshSelectionCore();
                        RefreshResultsFromRobotCore();
                        RefreshDesignEnvelopesFromRobot();
                        if (summaryOutcome?.DesignResult != null)
                        {
                            ApplyDesignResult(summaryOutcome.DesignResult);
                            var matched = AvailableProfiles.FirstOrDefault(
                                p => string.Equals(
                                    p.Name,
                                    summaryOutcome.DesignResult.ProfileName,
                                    StringComparison.OrdinalIgnoreCase));
                            if (matched != null)
                            {
                                SelectedProfile = matched;
                            }
                        }

                        progress(100);
                        var skipped = outcomes.Count - designed.Count;
                        var designMed = GetMaxMomentKnm(_designBarEnvelopes);
                        var comboNote = !string.IsNullOrWhiteSpace(_pluginCombinationDescription)
                            ? _pluginCombinationDescription
                            : "plugin ULS G+Q";
                        StatusMessage = passed.Count > 0
                            ? $"Designed {passed.Count} inner sub-beam(s) ({comboNote}, MEd≈{designMed:F0} kN·m). {skipped} frame/column member(s) left to RSA."
                            : designed.Count > 0
                                ? $"No passing section for {designed.Count} sub-beam(s). {skipped} member(s) skipped (RSA frame)."
                                : "No inner sub-beams in selection — only frame/column members selected.";
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(ex.Message, "Design Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                });
        }

        private CompositeDesignInput BuildDesignInput()
        {
            var slab = _designService.SlabProperties;
            var fck = (int)DesignValueParser.ParseStrengthMpa(ConcreteStrength, 30);
            slab.ConcreteGrade = $"C{fck}";
            slab.EffectiveSlabWidthMm = FlangeWidthM * 1000.0;
            slab.SlabThicknessMm = ConcreteThicknessMm;
            if (slab.ShearStudDiameterMm <= 0)
            {
                slab.ShearStudDiameterMm = 19;
            }

            if (slab.ShearStudSpacingMm <= 0)
            {
                slab.ShearStudSpacingMm = 200;
            }

            var mode = CompositeDesignMode.DesignComposite;
            if (PickBestSection)
            {
                mode = CompositeDesignMode.PickBestSection;
            }
            else if (DesignNonComposite)
            {
                mode = CompositeDesignMode.DesignNonComposite;
            }

            var moment = ParseAppliedMoment();
            var shear = ParseAppliedShear();
            var deflection = ParseAppliedDeflection();
            var spanMm = ParseSpanLengthMm();

            return new CompositeDesignInput
            {
                ProfileName = SelectedProfile?.Name ?? SelectedBeamSection,
                ProfileFamily = SelectedProfile?.Family,
                Mode = mode,
                SpanMm = spanMm,
                EffectiveSlabWidthMm = FlangeWidthM * 1000.0,
                ConcreteSlabThicknessMm = ConcreteThicknessMm,
                DeckThicknessMm = DeckThicknessMm,
                RibDepthMm = RibDepthMm,
                SteelGrade = BeamMaterial,
                ConcreteGrade = slab.ConcreteGrade,
                ConcreteStrengthMpa = DesignValueParser.ParseStrengthMpa(ConcreteStrength, 30),
                ShearStudDiameterMm = slab.ShearStudDiameterMm,
                ShearStudSpacingMm = slab.ShearStudSpacingMm > 0 ? slab.ShearStudSpacingMm : 200,
                AppliedMomentKnm = moment,
                AppliedShearKn = shear,
                AppliedDeflectionMm = deflection,
                CamberMm = DesignValueParser.ParseLengthToMm(Camber, 0),
                UseCompositeAction = UseCompositeDesign,
                SuppressSpanDepthCheck = SuppressSpanDepthCheck
            };
        }

        private double ParseSpanLengthMm()
        {
            if (_primaryEnvelope != null && _primaryEnvelope.LengthM > 0)
            {
                return _primaryEnvelope.LengthM * 1000.0;
            }

            var designEnvelopes = GetDesignEnvelopes().ToList();
            if (designEnvelopes.Count > 0)
            {
                var maxSpanM = designEnvelopes.Max(e => e.LengthM);
                if (maxSpanM > 0)
                {
                    return maxSpanM * 1000.0;
                }
            }

            if (_barEnvelopes.Count > 0)
            {
                var maxSpanM = _barEnvelopes.Max(e => e.LengthM);
                if (maxSpanM > 0)
                {
                    return maxSpanM * 1000.0;
                }
            }

            return DesignValueParser.ParseLengthToMm(BeamLength);
        }

        private double ParseAppliedMoment()
        {
            if (_barEnvelopes.Count > 0)
            {
                var fromDisplay = GetMaxMomentKnm(_barEnvelopes);
                if (fromDisplay > 0)
                {
                    return fromDisplay;
                }
            }

            var fromDesignable = GetMaxMomentKnm(GetDesignEnvelopes().ToList());
            if (fromDesignable > 0)
            {
                return fromDesignable;
            }

            if (_designBarEnvelopes.Count > 0)
            {
                var fromUls = GetMaxMomentKnm(_designBarEnvelopes);
                if (fromUls > 0)
                {
                    return fromUls;
                }
            }

            if (_primaryEnvelope != null)
            {
                return Math.Max(Math.Abs(_primaryEnvelope.MmaxKnm), Math.Abs(_primaryEnvelope.MminKnm));
            }

            if (BeamSpanResults.Count > 0)
            {
                var mMax = Math.Abs(DesignValueParser.ParseMomentToKnm(BeamSpanResults[0].Mmax));
                var mMin = Math.Abs(DesignValueParser.ParseMomentToKnm(BeamSpanResults[0].Mmin));
                return Math.Max(mMax, mMin);
            }

            return DesignValueParser.ParseMomentToKnm(DesignMoment, 0);
        }

        private double ParseAppliedShear()
        {
            var designEnvelopes = GetDesignEnvelopes().ToList();
            if (designEnvelopes.Count > 0)
            {
                return designEnvelopes.Max(e =>
                    Math.Max(Math.Abs(e.VmaxKn), Math.Abs(e.VminKn)));
            }

            if (_barEnvelopes.Count > 0)
            {
                return _barEnvelopes.Max(e =>
                    Math.Max(Math.Abs(e.VmaxKn), Math.Abs(e.VminKn)));
            }

            if (_primaryEnvelope != null)
            {
                return Math.Max(Math.Abs(_primaryEnvelope.VmaxKn), Math.Abs(_primaryEnvelope.VminKn));
            }

            if (BeamSpanResults.Count > 0)
            {
                var vmax = Math.Abs(DesignValueParser.ParseForceToKn(BeamSpanResults[0].Vmax));
                var vmin = Math.Abs(DesignValueParser.ParseForceToKn(BeamSpanResults[0].Vmin));
                return Math.Max(vmax, vmin);
            }

            return 0;
        }

        private double ParseAppliedDeflection()
        {
            var designEnvelopes = GetDesignEnvelopes().ToList();
            if (designEnvelopes.Count > 0)
            {
                return designEnvelopes.Max(e =>
                    Math.Max(Math.Abs(e.DeltaMaxMm), Math.Abs(e.DeltaMinMm)));
            }

            if (_barEnvelopes.Count > 0)
            {
                return _barEnvelopes.Max(e =>
                    Math.Max(Math.Abs(e.DeltaMaxMm), Math.Abs(e.DeltaMinMm)));
            }

            if (_primaryEnvelope != null)
            {
                return Math.Max(Math.Abs(_primaryEnvelope.DeltaMaxMm), Math.Abs(_primaryEnvelope.DeltaMinMm));
            }

            if (BeamSpanResults.Count > 0)
            {
                var dmax = Math.Abs(DesignValueParser.ParseFirstNumber(BeamSpanResults[0].DeltaMax) ?? 0);
                var dmin = Math.Abs(DesignValueParser.ParseFirstNumber(BeamSpanResults[0].DeltaMin) ?? 0);
                return Math.Max(dmax, dmin);
            }

            return 0;
        }

        private void ApplyDesignResult(CompositeDesignResult result)
        {
            if (result == null)
            {
                return;
            }

            var med = result.AppliedMomentKnm > 0
                ? result.AppliedMomentKnm
                : _lastDesignInput?.AppliedMomentKnm ?? 0;
            if (med < 0.01)
            {
                med = GetMaxMomentKnm(GetDesignEnvelopes().ToList());
            }

            AppliedMomentDisplay = med > 0 ? $"{med:F2} kN·m (design)" : "—";
            MomentResistanceDisplay = $"{result.MomentResistanceKnm:F2} kN·m";
            DesignMoment = $"{result.DesignMoment09Knm:F2} kN·m";
            CostEstimate = $"{result.CostEstimate:F2} €";
            SteelTensileForce = $"{result.SteelTensionKn:F0} kN";
            ConcreteCompression = $"{result.ConcreteCompressionKn:F0} kN";
            SteelCompression = $"{result.SteelCompressionKn:F0} kN";
            UtilizationRatio = $"{result.GoverningUtilization:F2}";
            FailureMode = result.FailureMode;
            DesignPassed = result.Passed;
            DegreeOfConnectionDisplay = $"η = {result.DegreeOfShearConnection:P0}  |  studs/½ span = {result.StudsPerHalfSpan}";

            DesignFailures.Clear();
            foreach (var failure in result.Failures)
            {
                DesignFailures.Add(failure);
            }

            if (DesignFailures.Count == 0 && !result.Passed)
            {
                DesignFailures.Add(result.GoverningCheck);
            }

            SectionComparison.Clear();
            SectionComparison.Add(new SectionComparisonRow
            {
                Property = "Name",
                RsaValue = SelectedBeamSection,
                CurrentValue = result.ProfileName
            });
            SectionComparison.Add(new SectionComparisonRow
            {
                Property = "A",
                RsaValue = "—",
                CurrentValue = $"{result.SectionAreaMm2:F0} mm²"
            });
            SectionComparison.Add(new SectionComparisonRow
            {
                Property = "I",
                RsaValue = "—",
                CurrentValue = $"{result.SectionInertiaMm4:E2} mm⁴"
            });
            SectionComparison.Add(new SectionComparisonRow
            {
                Property = "Z",
                RsaValue = "—",
                CurrentValue = $"{result.SectionModulusMm3:F0} mm³"
            });

            SelectedBeamSection = result.ProfileName;
            _lastUtilization = result.GoverningUtilization;
            RefreshPlanBeams();
            OnPropertyChanged(nameof(DesignPassed));
        }

        public void Dispose() => _designService.Dispose();
    }
}
