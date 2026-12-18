using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Eits.Core;
using Microsoft.Win32;

namespace Eits.Desktop;

public partial class MainWindow : Window
{
    LabState lab = new();
    Device? selectedDevice;
    TerminalHistory consoleHistory=new();
    Device? device
    {
        get=>selectedDevice;
        set
        {
            if(ReferenceEquals(selectedDevice,value))return;
            selectedDevice=value;
            ResetConsoleHistory();
        }
    }
    void ResetConsoleHistory()
    {
        consoleHistory=new();
        CommandInput.Clear();
    }
    Link? link;
    Device? cableStart;
    bool cableMode;
    string? path;
    bool requireNewSavePath;
    const string PracticeSaveExists="Choose a new filename: a generated practice copy cannot overwrite an existing file.";
    int savedRevision;
    MouseDrag? drag;
    DeviceKind? paletteDrag;
    IReadOnlyList<PacketStep> replay = [];
    int replayIndex, replayRevision = -1;
    readonly Dictionary<Guid, (Line Visible,Line Hit)> lines = [];
    readonly Dictionary<Guid, Border> cards = [];
    readonly Dictionary<Guid,PcWindow.Session> pcSessions=[];
    readonly ChangeSnapshotStore changeSnapshots=new();
    const double CardW = 132;
    static double CardH => AppTextHost.Choice==AppTextSize.Standard?65:73;
    // Device cards keep their fixed size so saved layouts do not move; their labels grow with Text Size only
    // as far as the card holds them (Large and Extra Large use the Large size) and trim with an ellipsis beyond that.
    static double CardText(double designSize) => AppTextSize.Size(designSize, AppTextHost.Choice==AppTextSize.ExtraLarge?AppTextSize.Large:AppTextHost.Choice);
    sealed record MouseDrag(Device Device,Border Card,Point Down,double X,double Y);
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    static readonly string[] AddressLabels = ["IPv4 address","IPv4 prefix or mask","IPv4 gateway (optional)","IPv6 address","IPv6 prefix","IPv6 gateway (optional)","DNS server (optional)"];
    static readonly string[] Addresses = ["","24","","","64","",""];

    readonly bool smokeMode;

    public MainWindow(bool isolatedSettings=false)
    {
        smokeMode=isolatedSettings;
        if(isolatedSettings)
        {
            settingsPath=AppSettings.IsolatedSmokePath();
            isolatedSettingsFolder=System.IO.Path.GetDirectoryName(settingsPath);
            Closed+=(_,_)=>CleanupIsolatedSettings();
        }
        var startup=AppSettings.Load(settingsPath);
        AppThemeHost.Apply(startup.Theme);
        AppTextHost.Apply(startup.TextSize);
        InitializeComponent();
        SyncAppearanceChecks();
        SyncTextSizeChecks();
        // CenterScreen centers 1440×900 and does not shrink it, so a smaller work area (or 125%/150%)
        // opens the window partly off-screen and clips the tour. Fit before the HWND is created.
        WindowScreen.Fit(this);
        foreach (var kind in Enum.GetValues<DeviceKind>())
        {
            string label = kind==DeviceKind.Server?"Windows Server":kind.ToString();
            var row=new DockPanel {LastChildFill=true};
            var icon=DeviceIcon(kind,18);
            icon.Margin=new Thickness(0,0,6,0);
            row.Children.Add(icon);
            var name=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
            paletteLabels.Add(name);
            row.Children.Add(name);
            var chip = new Button {
                Content=row, HorizontalContentAlignment=HorizontalAlignment.Stretch,
                Margin=new Thickness(0,0,0,7),ToolTip=$"Click or drag to add a {kind}."
            };
            System.Windows.Automation.AutomationProperties.SetName(chip,label);
            paletteChips.Add(chip);
            Point down = default; bool dragging = false;
            chip.PreviewMouseLeftButtonDown += (_,e)=> {down=e.GetPosition(chip); dragging=false;};
            chip.PreviewMouseMove += (_,e)=> {
                var delta=e.GetPosition(chip)-down;
                if (e.LeftButton==MouseButtonState.Pressed && !dragging && delta.Length>8)
                {
                    dragging=true; paletteDrag=kind;
                    try { DragDrop.DoDragDrop(chip,new DataObject(DataFormats.UnicodeText,"EITS palette"),DragDropEffects.Copy); }
                    finally { paletteDrag=null; }
                }
            };
            chip.Click += (_,_)=> { if (!dragging) AddDevice(kind, VisiblePosition()); dragging=false; };
            Palette.Children.Add(chip);
        }
        var firstRun=AppSettings.Load(settingsPath).ShouldShowTour;
        Replace(Exercises.OpenAtLaunch(firstRun),null);
        Status.Text=firstRun?StartHere.FirstRunStatus:StartHere.ReturningStatus;
        // An isolated smoke run owns a disposable lab; shutdown must never wait for user input.
        Closing += (_,e)=> {if (!smokeMode && !CanReplace()) e.Cancel=true;};
        RegisterShortcuts();
        UpdateToolState();
    }
    protected override void OnSourceInitialized(EventArgs e)
    {
        // Setup may nudge the origin while creating the HWND. Fit again before the window is shown.
        WindowScreen.Fit(this);
        base.OnSourceInitialized(e);
    }
    Brush Theme(string name) => (Brush)FindResource(name);
    Brush Hue(DeviceKind k) => Theme(k switch {
        DeviceKind.Router=>"DeviceRouter", DeviceKind.Switch=>"DeviceSwitch", DeviceKind.Firewall=>"DeviceFirewall",
        DeviceKind.Server=>"DeviceServer", DeviceKind.Computer=>"DeviceComputer", _=>"DevicePrinter"
    });
    void SyncAppearanceChecks()
    {
        var light=AppThemeHost.Preference==AppTheme.Light;
        LightThemeItem.IsChecked=light;
        DarkThemeItem.IsChecked=!light;
    }
    void AppearanceClick(object sender,RoutedEventArgs e)=>ApplyAppearance(ReferenceEquals(sender,LightThemeItem)?AppTheme.Light:AppTheme.Dark,persist:true);
    void ApplyAppearance(string theme,bool persist)
    {
        var normalized=AppTheme.Normalize(theme);
        AppThemeHost.Apply(normalized);
        SyncAppearanceChecks();
        Draw();
        UpdateToolState();
        if(!persist)return;
        Guard(()=>{
            var settings=AppSettings.Load(settingsPath);
            settings.Theme=normalized;
            settings.Save(settingsPath);
        },showDialog:false);
        Say(normalized==AppTheme.Light?"Appearance set to Light.":"Appearance set to Dark.");
    }
    void SyncTextSizeChecks()
    {
        TextStandardItem.IsChecked=AppTextHost.Choice==AppTextSize.Standard;
        TextLargeItem.IsChecked=AppTextHost.Choice==AppTextSize.Large;
        TextExtraLargeItem.IsChecked=AppTextHost.Choice==AppTextSize.ExtraLarge;
    }
    void TextSizeClick(object sender,RoutedEventArgs e)=>ApplyTextSize(
        ReferenceEquals(sender,TextLargeItem)?AppTextSize.Large:ReferenceEquals(sender,TextExtraLargeItem)?AppTextSize.ExtraLarge:AppTextSize.Standard,persist:true);
    void ApplyTextSize(string choice,bool persist)
    {
        var normalized=AppTextSize.Normalize(choice);
        AppTextHost.Apply(normalized);
        SyncTextSizeChecks();
        Draw();
        if(!persist)return;
        Guard(()=>{
            var settings=AppSettings.Load(settingsPath);
            settings.TextSize=normalized;
            settings.Save(settingsPath);
        },showDialog:false);
        Say($"Text size set to {normalized}.");
    }
    Image DeviceIcon(DeviceKind kind,double size) => new()
    {
        Source=(ImageSource)FindResource($"DeviceIcon{kind}"), Width=size, Height=size,
        Stretch=Stretch.Uniform, IsHitTestVisible=false, VerticalAlignment=VerticalAlignment.Center
    };
    static string KindLabel(DeviceKind k) => k switch { DeviceKind.Server=>"SERVER 2022",DeviceKind.Computer=>"WORKSTATION",_=>k.ToString().ToUpperInvariant() };
    void Say(string message)=>Status.Text=message;
    void Guard(Action action,bool showDialog=true)
    {
        try { action(); }
        catch(Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or InvalidDataException or JsonException or UnauthorizedAccessException or System.Security.SecurityException)
        { Say(ex.Message); if(showDialog)MessageBox.Show(this,ex.Message,"Enterprise IT Simulator",MessageBoxButton.OK,MessageBoxImage.Warning); }
    }
    void Replace(LabState next,string? file)
    {
        pcSessions.Clear();
        changeSnapshots.Clear();
        // The lab time runs while the lab is open; only elapsed time is used, never the host's date.
        if(!smokeMode)next.Clock.Timer=TimeProvider.System;
        lab=next; path=file; requireNewSavePath=false; savedRevision=lab.Revision; device=null; link=null; ResetCable();
        Viewport.ScrollToTop(); Viewport.ScrollToLeftEnd(); SetZoom(1);
        GradeOutput.Text=""; TraceOutput.Text=""; replay=[]; replayRevision=-1; ConsoleOutput.Text="Select a device and enter help for the simulated command list.";
        ResetConsoleHistory(); PacketTarget.Clear(); Workbench.SelectedItem=LabTab;
        HideGradeResult(); planHighlight.Clear();
        ResetLabBrief(); Draw();
        Say($"Opened {lab.Name}.");
    }
    /// <summary>Smoke substitutes the unsaved-lab question. Null shows the real Yes/No dialog.</summary>
    Func<bool>? confirmDiscard;
    bool CanReplace()
    {
        var unsaved=lab.Revision!=savedRevision;
        var confirmed=!unsaved||(confirmDiscard??ConfirmDiscard)();
        return StartHere.AllowReplace(unsaved,confirmed);
    }
    bool ConfirmDiscard()
    {
        if(smokeMode)throw new InvalidOperationException("Smoke unexpectedly tried to discard an unsaved lab without an explicit test response.");
        return MessageBox.Show(this,"Discard your unsaved changes? Choose No to keep working or save first.",
            "Unsaved lab",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
    }
    void NewClick(object sender,RoutedEventArgs e) { if (CanReplace()) Replace(new(),null); }
    void FirstStepsClick(object sender,RoutedEventArgs e) { if (CanReplace()) Replace(StartHere.Open(),null); }
    void SalesClick(object sender,RoutedEventArgs e) { if (CanReplace()) Replace(Exercises.Create(Exercises.Office),null); }
    void ConnectivityClick(object sender,RoutedEventArgs e) { if (CanReplace()) Replace(Exercises.Create(Exercises.ClientConnectivity),null); }
    void ServicesClick(object sender,RoutedEventArgs e) { if (CanReplace()) Replace(Exercises.Create(Exercises.ServiceDesk),null); }
    void SalesDriveLabClick(object sender,RoutedEventArgs e) { if(CanReplace()) Replace(Exercises.Create(SalesDriveLab.Id),null); }
    void BranchOutageClick(object sender,RoutedEventArgs e) { if(CanReplace()) Replace(Exercises.Create(BranchOutage.Id),null); }
    void TicketsClick(object sender,RoutedEventArgs e)
    {
        var window=new TicketWindow(lab){Owner=this};
        var workArea=SystemParameters.WorkArea;
        window.Width=Math.Max(window.MinWidth,Math.Min(window.Width,workArea.Width-28));
        window.Height=Math.Max(window.MinHeight,Math.Min(window.Height,workArea.Height-28));
        window.ShowDialog();
        UpdateLog();Titles();
    }
    int hintsRevealed;
    /// <summary>The Practice lab brief as written, before command markup is rendered.</summary>
    string BriefText="";
    void ResetLabBrief()
    {
        HintMode.SelectedIndex=0;hintsRevealed=0;
        var custom=lab.CustomExercise;
        HintMode.Visibility=custom is null?Visibility.Collapsed:Visibility.Visible;
        HintMode.IsEnabled=custom?.Hints.Count>0;
        BriefText=custom is null?Exercises.Brief(lab.Exercise):
            $"{custom.Title}\n\n{custom.Ticket}\n\nPASS CRITERIA\n"+
            string.Join("\n",custom.Goals.Select(g=>"• "+LabBuilder.Describe(lab,g)));
        // Built-in briefs mark commands like the tutorials do; a custom ticket is shown exactly as written.
        Brief.Document=custom is null?StudyDocument.Build(BriefText,"LineReading"):StudyDocument.Plain(BriefText,"LineReading");
        RefreshHints();
    }
    void RefreshHints()
    {
        var h=lab.CustomExercise?.Hints;
        bool guided=HintMode.SelectedIndex==1&&h is {Count:>0};
        RevealHint.Visibility=guided?Visibility.Visible:Visibility.Collapsed;
        RevealHint.IsEnabled=guided&&hintsRevealed<h!.Count;
        RevealedHints.Visibility=guided&&hintsRevealed>0?Visibility.Visible:Visibility.Collapsed;
        RevealedHints.Text=guided?string.Join("\n",h!.Take(hintsRevealed).Select((v,i)=>$"Hint {i+1}: {v}")):"";
    }
    void HintModeChanged(object sender,SelectionChangedEventArgs e)
    {
        if(RevealedHints is null)return;
        hintsRevealed=0;
        RefreshHints();
    }
    void RevealHintClick(object sender,RoutedEventArgs e)
    {
        if(HintMode.SelectedIndex!=1||lab.CustomExercise is not { } c||hintsRevealed>=c.Hints.Count)return;
        hintsRevealed++;RefreshHints();
    }
    void LabBuilderClick(object sender,RoutedEventArgs e)
    {
        var previous=lab.CustomExercise;
        var w=new LabBuilderWindow(lab,path){Owner=this};
        var area=SystemParameters.WorkArea;
        w.Width=Math.Max(w.MinWidth,Math.Min(w.Width,area.Width-28));
        w.Height=Math.Max(w.MinHeight,Math.Min(w.Height,area.Height-28));
        w.ShowDialog();
        if(!ReferenceEquals(previous,lab.CustomExercise)){ResetLabBrief();GradeOutput.Text="";HideGradeResult();Titles();Say("Custom lab applied.");}
    }
    void GeneratePracticeCopyClick(object sender,RoutedEventArgs e)=>Guard(()=>
    {
        if(SeededFaults.CompatibilityProblem(lab) is { } problem)
            throw new InvalidOperationException(problem);
        var dialog=new PracticeCopyWindow{Owner=this};
        if(dialog.ShowDialog()!=true)return;
        OpenGeneratedPracticeCopy(dialog.SeedText,dialog.AllowGuidedHints);
    });
    internal SeededLab? OpenGeneratedPracticeCopy(string seedText,bool allowGuidedHints)
    {
        var generated=SeededFaults.GeneratePracticeCopy(lab,seedText,allowGuidedHints);
        if(!CanReplace())return null;
        // Open as a fresh unsaved copy (path = null) so the original saved file is never overwritten.
        Replace(generated.Learner,null);
        requireNewSavePath=true;
        Say("Opened a fresh unsaved practice copy. The original file was not changed.");
        return generated;
    }
    void DnsVariantClick(object sender,RoutedEventArgs e)
    {
        if(!CanReplace())return;
        // Use a new document; never overwrite the current lab's saved file.
        Replace(Exercises.Create(DnsOutage.Next(lab.Exercise)),null);
    }
    void AddressPlanClick(object sender,RoutedEventArgs e)=>ToggleAddressPlan();
    void AddressPlanMenuClick(object sender,RoutedEventArgs e)=>OpenAddressPlan();

    void StudyDocumentationClick(object sender,RoutedEventArgs e)=>OpenStudy(StudySection.Documentation);
    void StudyTutorialsClick(object sender,RoutedEventArgs e)=>OpenStudy(StudySection.Tutorials);
    void UserGuideClick(object sender,RoutedEventArgs e)
    {
        var window=new UserGuideWindow{Owner=this};
        var area=SystemParameters.WorkArea;
        window.Width=Math.Max(window.MinWidth,Math.Min(window.Width,area.Width-28));
        window.Height=Math.Max(window.MinHeight,Math.Min(window.Height,area.Height-28));
        window.ShowDialog();
    }
    void OpenStudy(StudySection section)
    {
        var window=new StudyWindow(section){Owner=this};
        var area=SystemParameters.WorkArea;
        window.Width=Math.Max(window.MinWidth,Math.Min(window.Width,area.Width-28));
        window.Height=Math.Max(window.MinHeight,Math.Min(window.Height,area.Height-28));
        window.ShowDialog();
    }
    // ---- First-run guided tour (UNTESTED ON WINDOWS) ----
    TourOverlay? tour;
    StudyWindow? besideStudy;
    string settingsPath=AppSettings.DefaultPath();
    string? isolatedSettingsFolder;

    void CleanupIsolatedSettings()
    {
        if(isolatedSettingsFolder is null)return;
        try { if(Directory.Exists(isolatedSettingsFolder))Directory.Delete(isolatedSettingsFolder,true); }
        catch(Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) {}
        isolatedSettingsFolder=null;
    }

    /// <summary>Called once after the window renders. Never runs for --smoke (App.xaml.cs).</summary>
    public void ShowTourIfFirstRun()
    {
        if(AppSettings.Load(settingsPath).ShouldShowTour)StartTour();
    }
    void ShowTourClick(object sender,RoutedEventArgs e)=>StartTour();
    public void StartTour(bool persist=true)
    {
        EnsureTourTargetsVisible();
        tour?.End(TourEnd.Closed);
        var overlay=new TourOverlay(this,name=>FindName(name) as FrameworkElement,FirstRunTour.Steps);
        Grid.SetRowSpan(overlay,RootGrid.RowDefinitions.Count);
        overlay.Ended+=how=>{
            tour=null;
            if(persist)RememberTourDone();
            if(how==TourEnd.LaunchLab)StartBeginnerLab();
            else Say(StartHere.AfterTourClosed);
        };
        tour=overlay;
        RootGrid.Children.Add(overlay);
        overlay.Focus();
    }
    /// <summary>Expand the Devices rail and close the Address Plan drawer so tour targets stay visible.</summary>
    void EnsureTourTargetsVisible()
    {
        if(!railExpanded)SetRail(true);
        if(AddressPlanOpen)CloseAddressPlan();
    }
    void RememberTourDone()=>Guard(()=>{
        var settings=AppSettings.Load(settingsPath);
        settings.TourVersionCompleted=FirstRunTour.Version;
        settings.Save(settingsPath);
    },showDialog:false);
    void StartBeginnerLab()
    {
        if(!CanReplace())return;
        Replace(StartHere.Open(),null);
        besideStudy?.Close();
        // Modeless so the learner can follow the steps while using the lab. Keep it on the owner's monitor.
        var study=new StudyWindow(StudySection.Tutorials){Owner=this};
        WindowScreen.FitBeside(study,this);
        study.Closed+=(_,_)=>{if(besideStudy==study)besideStudy=null;};
        besideStudy=study;
        study.Show();
        Say($"{lab.Name} lab opened. Follow \"{FirstRunTour.LaunchLabTitle}\" in the Tutorials window.");
    }
    void TourPreviewKeyDown(object sender,KeyEventArgs e)
    {
        // Keep shortcuts such as Ctrl+S or access keys from reaching the lab while the tour is up.
        if(tour is null||e.Handled)return;
        if(!tour.IsKeyboardFocusWithin){tour.Focus();e.Handled=true;}
    }
    void SmokeWindowPlacement()
    {
        UpdateLayout();
        var areas=WindowScreen.WorkAreas();
        if(areas.Count==0)throw new InvalidOperationException("Window placement found no visible work area.");
        if(ActualWidth<=0||ActualHeight<=0)throw new InvalidOperationException("Main window has no rendered size.");
        var visible=new PlacementRect(Left,Top,Width,Height);
        if(!WindowPlacement.IsInsideAny(visible,areas))
            throw new InvalidOperationException($"Main window opened outside the visible work area: {visible}.");
        var saved=(Left,Top,Width,Height,MinWidth,MinHeight);
        try
        {
            // A restored rect from a disconnected, larger display. The same fit used at startup must bring it back.
            MinWidth=100;MinHeight=100;
            Width=4000;Height=3000;Left=-5000;Top=-4000;
            WindowScreen.Fit(this);
            var fitted=new PlacementRect(Left,Top,Width,Height);
            if(!WindowPlacement.IsInsideAny(fitted,WindowScreen.WorkAreas()))
                throw new InvalidOperationException($"A restored off-screen window was not brought back onto a work area: {fitted}.");
        }
        finally
        {
            MinWidth=saved.MinWidth;MinHeight=saved.MinHeight;
            Width=saved.Width;Height=saved.Height;Left=saved.Left;Top=saved.Top;
            UpdateLayout();
        }
    }
    void SmokeTour()
    {
        savedRevision=lab.Revision;
        var original=settingsPath;
        settingsPath=AppSettings.IsolatedSmokePath();
        try
        {
            StartTour();
            if(tour is not { } t||!RootGrid.Children.Contains(t))throw new InvalidOperationException("Tour overlay did not open.");
            t.UpdateLayout();
            var host=new PlacementRect(Left,Top,Width,Height);
            if(!WindowPlacement.IsInsideAny(host,WindowScreen.WorkAreas()))
                throw new InvalidOperationException($"Main window is outside the work area while the tour is open: {host}.");
            for(int i=0;i<t.Count;i++)
            {
                if(t.Index!=i)throw new InvalidOperationException($"Tour is on step {t.Index}, expected {i}.");
                var step=FirstRunTour.Steps[i];
                if(step.Target is not null&&(t.CurrentTarget is null||t.Spotlight.IsEmpty))
                    throw new InvalidOperationException($"Tour target {step.Target} (or a menu stand-in) was not found or not visible.");
                // The card must be fully inside the window, never overlap its spotlight, and keep Next on screen.
                var window=new Rect(0,0,t.ActualWidth,t.ActualHeight);
                var card=t.CardBounds;
                if(card.IsEmpty||card.Left<-0.5||card.Top<-0.5||card.Right>window.Right+0.5||card.Bottom>window.Bottom+0.5)
                    throw new InvalidOperationException($"Tour card for step {i} is outside the window: {card} in {window}.");
                var buttonBounds=t.NextButtonBounds;
                if(!t.NextVisibleInCard||buttonBounds.Right>card.Right+0.5||buttonBounds.Bottom>card.Bottom+0.5||buttonBounds.Left<card.Left-0.5||buttonBounds.Top<card.Top-0.5)
                    throw new InvalidOperationException($"Tour Next button for step {i} is clipped: {buttonBounds} in card {card}.");
                if(!t.Spotlight.IsEmpty&&card.IntersectsWith(t.Spotlight)&&t.Spotlight.Width*t.Spotlight.Height<window.Width*window.Height/3)
                    throw new InvalidOperationException($"Tour card for step {i} covers its own target.");
                if(i<t.Count-1){t.Next();t.UpdateLayout();}
            }
            t.Back();
            if(t.Index!=t.Count-2)throw new InvalidOperationException("Tour Back did not return one step.");
            t.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(t),0,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent});
            if(tour is not null||RootGrid.Children.Contains(t))throw new InvalidOperationException("Escape did not close the tour.");
            if(AppSettings.Load(settingsPath).ShouldShowTour)throw new InvalidOperationException("Skipping the tour did not remember it.");
            StartTour();
            while(tour!.Index<tour.Count-1)tour.Next();
            tour.Next();
            if(lab.Exercise!=FirstRunTour.LaunchLabId||besideStudy is null||!besideStudy.IsVisible)
                throw new InvalidOperationException("Finishing the tour did not open the First Steps lab and its tutorial.");
            double studyW=besideStudy.ActualWidth>0?besideStudy.ActualWidth:besideStudy.Width;
            double studyH=besideStudy.ActualHeight>0?besideStudy.ActualHeight:besideStudy.Height;
            var studyBounds=new PlacementRect(besideStudy.Left,besideStudy.Top,studyW,studyH);
            if(!WindowPlacement.IsInsideAny(studyBounds,WindowScreen.WorkAreas()))
                throw new InvalidOperationException($"The tour tutorial window opened outside the visible work area: {studyBounds}.");
        }
        finally
        {
            besideStudy?.Close();
            tour?.End(TourEnd.Closed);
            var folder=System.IO.Path.GetDirectoryName(settingsPath)!;
            if(Directory.Exists(folder))Directory.Delete(folder,true);
            settingsPath=original;
        }
    }
    void RoutingClick(object sender,RoutedEventArgs e) { if (CanReplace()) Replace(Exercises.Create(Exercises.Routing),null); }
    void TransportOsiClick(object sender,RoutedEventArgs e) { if (CanReplace()) Replace(Exercises.Create(TransportOsiLab.Id),null); }
    void OpenClick(object sender,RoutedEventArgs e)=>Guard(()=>{
        if (!CanReplace()) return;
        var dialog=new OpenFileDialog{Filter="EITS lab (*.eits.json)|*.eits.json|JSON (*.json)|*.json",CheckFileExists=true};
        if(dialog.ShowDialog(this)==true) Replace(Persistence.Read(dialog.FileName),dialog.FileName);
    });
    void SaveClick(object sender,RoutedEventArgs e)=>Guard(()=>{
        if(path is null)
        {
            var dialog=new SaveFileDialog{Filter="EITS lab (*.eits.json)|*.eits.json",DefaultExt=".eits.json",AddExtension=true,FileName=lab.Name,OverwritePrompt=!requireNewSavePath,InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)};
            if(dialog.ShowDialog(this)!=true) return;
            PersistLab(dialog.FileName);
        }
        else PersistLab(path);
        Titles(); Say($"Saved {System.IO.Path.GetFileName(path)}.");
    });
    void PersistLab(string file)
    {
        if(requireNewSavePath)Persistence.WriteNew(file,lab,PracticeSaveExists);
        else Persistence.Write(file,lab);
        path=file;
        requireNewSavePath=false;
        savedRevision=lab.Revision;
    }
    static readonly (string ProductVersion,string? SourceCommit) BuildIdentity=ReadBuildIdentity(
        typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    static (string ProductVersion,string? SourceCommit) ReadBuildIdentity(string? informational)
    {
        if(string.IsNullOrWhiteSpace(informational))return ("Unknown",null);
        // The SDK appends the source revision as the final SemVer build-metadata identifier.
        // A source archive can have no stamp; don't mistake arbitrary metadata for a Git object ID.
        var metadata=informational.IndexOf('+');
        if(metadata<1)return (informational,null);
        var separator=Math.Max(metadata,informational.LastIndexOf('.'));
        var stamp=informational[(separator+1)..];
        return (stamp.Length is 40 or 64 && stamp.All(Uri.IsHexDigit))
            ?(informational[..separator],stamp)
            :(informational,null);
    }

    void AboutClick(object sender,RoutedEventArgs e)=>
        MessageBox.Show(this,$"Enterprise IT Simulator\n\nVersion: {BuildIdentity.ProductVersion}\nSource commit: {BuildIdentity.SourceCommit ?? "Not embedded"}",
            "About EITS",MessageBoxButton.OK,MessageBoxImage.Information);

    void Titles()
    {
        ProjectLabel.Text=$"{lab.Name}   •   v{BuildIdentity.ProductVersion}{(lab.Revision!=savedRevision?"   •   Unsaved":"")}";
        CanvasLabel.Text=$"TOPOLOGY     {lab.Devices.Count} DEVICES  /  {lab.Links.Count} CABLES";
        if (cableMode) CanvasLabel.Text=cableStart is null?"CABLE MODE   •   PICK FIRST DEVICE":$"CABLE MODE   •   {cableStart.Name} → PICK SECOND DEVICE";
    }
    void UpdateLog()=>LogList.ItemsSource=lab.Events.AsEnumerable().Reverse().ToArray();
    void Draw()
    {
        // Redrawing replaces the cards; keep keyboard focus on the canvas so V/C/A/Del stay live.
        bool canvasHadFocus=Viewport.IsKeyboardFocusWithin;
        Board.Children.Clear(); lines.Clear(); cards.Clear();
        foreach(var l in lab.Links)
        {
            var active=l.Enabled&&l.PortA.Enabled&&l.PortB.Enabled&&lab.Get(l.A).Online&&lab.Get(l.B).Online;
            var stroke=link==l?Theme("Accent"):active?Theme("LinkUp"):Theme("LinkDown");
            var visible=new Line{Stroke=stroke,StrokeThickness=link==l?3:2,IsHitTestVisible=false};
            if(!active) visible.StrokeDashArray=new DoubleCollection{5,3};
            var hit=new Line{Stroke=Brushes.Transparent,StrokeThickness=15,Cursor=Cursors.Hand,ToolTip=$"{lab.Get(l.A).Name} ↔ {lab.Get(l.B).Name} · {(active?"up":"down")}"};
            hit.MouseLeftButtonDown+=(_,e)=>{ e.Handled=true; ResetCable(); device=null; link=l; InspectorTabs.SelectedItem=ConfigTab; Draw(); };
            lines[l.Id]=(visible,hit); Board.Children.Add(visible); Board.Children.Add(hit); Position(l);
        }
        foreach(var d in lab.Devices)
        {
            var accent=Hue(d.Kind);
            var detail=!d.Online?"Offline":d.Network.IPv4!=""?d.Network.IPv4:d.Network.IPv6!=""?d.Network.IPv6:
                d.IsGateway?"Routed ports":d.Kind==DeviceKind.Switch?"Layer 2":"No IP address";
            var card=new Border {
                Width=CardW,Height=CardH,Background=Theme("Raised"),BorderBrush=device==d||cableStart==d?accent:Theme("Stroke"),
                BorderThickness=new Thickness(device==d||cableStart==d?2:1),CornerRadius=new CornerRadius(8),
                Cursor=cableMode?Cursors.Cross:Cursors.SizeAll,Opacity=d.Online?1:0.60,Focusable=true,
                ToolTip=$"{d.Name} • {KindLabel(d.Kind)}"+(HasWorkspace(d)?" • Double-click to open":"")
            };
            // Keep the saved positions; the larger card has room for three lines even with a replay border.
            var stack=new StackPanel{Margin=new Thickness(7,0,6,0),VerticalAlignment=VerticalAlignment.Center,UseLayoutRounding=true};
            stack.Children.Add(new TextBlock{Text=KindLabel(d.Kind),Foreground=accent,FontSize=CardText(10),FontWeight=FontWeights.SemiBold});
            var row=new DockPanel();
            var icon=DeviceIcon(d.Kind,21);
            icon.Margin=new Thickness(3,0,0,0);
            DockPanel.SetDock(icon,Dock.Right);
            row.Children.Add(icon);
            row.Children.Add(new TextBlock{Text=d.Name,FontSize=CardText(16),FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});
            stack.Children.Add(row);
            stack.Children.Add(new TextBlock{Text=detail,Foreground=Theme("Muted"),FontSize=CardText(10),TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=detail});
            System.Windows.Automation.AutomationProperties.SetName(card,$"{d.Name}, {KindLabel(d.Kind)}, {(d.Online?"online":"offline")}");
            card.Child=stack; cards[d.Id]=card; Board.Children.Add(card); Place(d,card);
            card.MouseLeftButtonDown+=(_,e)=>{
                e.Handled=true;
                if(cableMode){CablePick(d);return;}
                device=d;link=null;PaintReplay();Inspector();
                if(e.ClickCount==2 && HasWorkspace(d)){OpenWorkspace(d);return;}
                var point=e.GetPosition(Board);drag=new(d,card,point,d.X,d.Y);card.Focus();card.CaptureMouse();
            };
            card.MouseMove+=(_,e)=> { if(drag is not { } move || move.Card!=card || e.LeftButton!=MouseButtonState.Pressed) return;
                var offset=e.GetPosition(Board)-move.Down;
                d.X=Math.Clamp(move.X+offset.X,0,3698);d.Y=Math.Clamp(move.Y+offset.Y,0,2600); Place(d,card);
                foreach(var l in lab.Links.Where(x=>x.Has(d.Id))) Position(l);
            };
            card.MouseLeftButtonUp+=(_,e)=>{ if(drag?.Card!=card)return; e.Handled=true; FinishDrag(card); card.ReleaseMouseCapture(); };
            card.LostMouseCapture+=(_,_)=>FinishDrag(card);
            card.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){if(cableMode)CablePick(d);else{device=d;link=null;PaintReplay();Inspector();} e.Handled=true;}};
        }
        Titles(); UpdateLog(); Inspector(); PaintReplay();
        if(AddressPlanOpen)RefreshAddressPlan();
        if(canvasHadFocus&&!Viewport.IsKeyboardFocusWithin)
        {
            if(device is { } selected&&cards.TryGetValue(selected.Id,out var focusCard))focusCard.Focus();
            else Viewport.Focus();
        }
    }
    static bool HasWorkspace(Device d)=>d.Kind is DeviceKind.Router or DeviceKind.Switch or DeviceKind.Computer or DeviceKind.Server or DeviceKind.Firewall;
    void OpenWorkspace(Device target)
    {
        Window window=target.Kind switch
        {
            DeviceKind.Router=>new RouterWindow(lab,target,changeSnapshots),
            DeviceKind.Switch=>new SwitchWindow(lab,target,changeSnapshots),
            DeviceKind.Computer=>new PcWindow(lab,target),
            DeviceKind.Server=>new ServerWindow(lab,target),
            DeviceKind.Firewall=>new FirewallWindow(lab,target),
            _=>throw new InvalidOperationException("This device has no workspace.")
        };
        if(window is ServerWindow desktopServer)
        {
            var workspaceLab=lab;
            desktopServer.SetDirectoryLauncher(()=>new DirectoryWindow(workspaceLab,target));
            desktopServer.SetGroupPolicyLauncher(()=>new GroupPolicyWindow(workspaceLab,target));
        }
        if(target.Online && window is PcWindow pc && pcSessions.TryGetValue(target.Id,out var state))pc.RestoreSession(state);
        window.Owner=this;
        var workArea=SystemParameters.WorkArea;
        window.Width=Math.Max(window.MinWidth,Math.Min(window.Width,workArea.Width-28));
        window.Height=Math.Max(window.MinHeight,Math.Min(window.Height,workArea.Height-28));
        // Workspaces are modal. A minimized modal window keeps this window disabled until it is closed, so minimizing
        // puts the workspace away instead: the PC session below is kept, and double-clicking the device reopens it.
        bool minimized=false;
        window.StateChanged+=(_,_)=>
        {
            if(window.WindowState!=WindowState.Minimized||minimized)return;
            minimized=true;
            window.Dispatcher.BeginInvoke(new Action(window.Close));
        };
        window.ShowDialog();
        if(target.Online && window is PcWindow desktop)pcSessions[target.Id]=desktop.CaptureSession();
        Draw();
        if(minimized)
        {
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            Activate();
            Say(WorkspaceMinimize.Status(target));
        }
        if(cards.TryGetValue(target.Id,out var card))card.Focus();
    }
    void SmokeWorkspaceMinimize()
    {
        var project=Exercises.Create(FirstStepsLab.Id);
        var pc=project.Find("PC01")!;
        Replace(project,null);
        string? transcript=null;
        Exception? failure=null;
        void Minimize()
        {
            var workspace=OwnedWindows.OfType<PcWindow>().SingleOrDefault();
            if(workspace is null){failure=new InvalidOperationException("The PC workspace did not open.");return;}
            try
            {
                // ShowDialog disables the owner with EnableWindow. Window.IsEnabled stays true, so it cannot prove the dialog is modal.
                if(OwnerHwndEnabled())throw new InvalidOperationException("The PC workspace did not open modally.");
                workspace.SmokeRunCommand("hostname");
                transcript=workspace.SmokeTranscript();
                workspace.WindowState=WindowState.Minimized;
            }
            catch(Exception ex){failure=ex;workspace.Close();}
        }
        var minimize=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(Minimize));
        OpenWorkspace(pc);
        if(failure is not null)throw new InvalidOperationException("Minimize smoke failed.",failure);
        if(OwnedWindows.OfType<PcWindow>().Any())throw new InvalidOperationException("Minimizing PC01 left its workspace open.");
        if(!OwnerHwndEnabled())throw new InvalidOperationException("Minimizing PC01 left the topology disabled.");
        if(!Status.Text.Contains("PC01 minimized",StringComparison.Ordinal))throw new InvalidOperationException("Minimizing PC01 did not say how to bring it back.");
        if(!pcSessions.ContainsKey(pc.Id))throw new InvalidOperationException("Minimizing PC01 dropped its desktop session.");
        // Topology clicks work again: selecting a device updates the Inspector.
        device=project.Find("SW01");Draw();
        bool restored=false;
        var reopen=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
            var workspace=OwnedWindows.OfType<PcWindow>().SingleOrDefault();
            if(workspace is null)return;
            try{restored=workspace.SmokeTranscript()==transcript;}
            finally{workspace.Close();}
        }));
        OpenWorkspace(pc);
        if(!restored){reopen.Abort();throw new InvalidOperationException("Reopening PC01 after minimize did not restore its desktop session.");}
        if(minimize.Status!=System.Windows.Threading.DispatcherOperationStatus.Completed)throw new InvalidOperationException("Minimize smoke did not run.");
    }
    // The owner's native window, which ShowDialog disables and re-enables. Not Window.IsEnabled.
    bool OwnerHwndEnabled()
    {
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==IntPtr.Zero)throw new InvalidOperationException("The main window has no HWND.");
        return IsWindowEnabled(handle);
    }
    [DllImport("user32.dll")]
    static extern bool IsWindowEnabled(IntPtr hWnd);
    void FinishDrag(Border card)
    {
        if(drag is not { } move||move.Card!=card) return;
        drag=null;
        if(move.Device.X!=move.X||move.Device.Y!=move.Y){lab.Touch();Titles();PaintReplay();}
    }
    void SelectionEmphasis()
    {
        foreach(var d in lab.Devices)
        {
            var card=cards[d.Id]; card.BorderBrush=device==d||cableStart==d?Hue(d.Kind):planHighlight.Contains(d.Id)?Theme("Accent"):Theme("Stroke");
            card.BorderThickness=new Thickness(device==d||cableStart==d||planHighlight.Contains(d.Id)?2:1);
        }
        foreach(var l in lab.Links)
        {
            var line=lines[l.Id].Visible;
            var active=l.Enabled&&l.PortA.Enabled&&l.PortB.Enabled&&lab.Get(l.A).Online&&lab.Get(l.B).Online;
            line.Stroke=link==l?Theme("Accent"):active?Theme("LinkUp"):Theme("LinkDown");
            line.StrokeThickness=link==l?3:2;
        }
    }
    void PaintReplay(bool bringIntoView=false)
    {
        SelectionEmphasis();
        if(replayRevision!=lab.Revision || replay.Count==0)
        {
            ReplayStep.Text=replay.Count>0?"Lab changed. Send a new ping to replay its current path.":"Send a ping to replay its path.";
            ReplayPrevious.IsEnabled=ReplayNext.IsEnabled=false;
            return;
        }
        var step=replay[replayIndex];
        ReplayStep.Text=$"{replayIndex+1}/{replay.Count} · {step.Stage}: {step.Description}";
        ReplayPrevious.IsEnabled=replayIndex>0;ReplayNext.IsEnabled=replayIndex+1<replay.Count;
        var color=step.Stage==PacketStage.Failed?Theme("PacketFail"):Theme("Accent");
        if(step.CableId is Guid edge && lines.TryGetValue(edge,out var wire))
        { wire.Visible.Stroke=color;wire.Visible.StrokeThickness=4; }
        if(step.DeviceId is Guid id && cards.TryGetValue(id,out var card))
        { card.BorderBrush=color;card.BorderThickness=new Thickness(3);if(bringIntoView)card.BringIntoView(); }
    }
    void ReplayPreviousClick(object sender,RoutedEventArgs e)
    { if(replayIndex>0&&replayRevision==lab.Revision){replayIndex--; PaintReplay(true);} }
    void ReplayNextClick(object sender,RoutedEventArgs e)
    { if(replayIndex+1<replay.Count&&replayRevision==lab.Revision){replayIndex++; PaintReplay(true);} }
    static void Place(Device d,Border card){Canvas.SetLeft(card,d.X);Canvas.SetTop(card,d.Y);}
    void Position(Link l)
    {
        var a=lab.Get(l.A); var b=lab.Get(l.B); var p=lines[l.Id];
        foreach (var v in new[]{p.Visible,p.Hit}) {v.X1=a.X+CardW/2;v.Y1=a.Y+CardH/2;v.X2=b.X+CardW/2;v.Y2=b.Y+CardH/2;}
    }
    Point VisiblePosition()
    {
        var origin=new Point(Viewport.HorizontalOffset/Zoom.ScaleX+22,Viewport.VerticalOffset/Zoom.ScaleY+25);
        for(int i=0;i<128;i++)
        {
            var p=new Point(origin.X+(i%4)*142,origin.Y+(i/4)*75);
            if(!lab.Devices.Any(d=>Math.Abs(d.X-p.X)<CardW&&Math.Abs(d.Y-p.Y)<CardH)) return p;
        }
        return origin;
    }
    void AddDevice(DeviceKind kind,Point position)
    {
        if(lab.Devices.Count>=128){Say("This lab already has the 128-device maximum.");return;}
        ResetCable(); link=null;device=lab.Add(kind,Math.Clamp(position.X,0,3698),Math.Clamp(position.Y,0,2600));
        InspectorTabs.SelectedItem=ConfigTab;Draw();Say($"Added {device.Name}.");
    }
    void BoardDragOver(object sender,DragEventArgs e) {e.Effects=paletteDrag.HasValue?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;}
    void BoardDrop(object sender,DragEventArgs e)
    {
        if(paletteDrag is DeviceKind kind)
        { var point=e.GetPosition(Board);AddDevice(kind,new Point(point.X-CardW/2,point.Y-CardH/2));e.Handled=true; }
    }
    void BoardClick(object sender,MouseButtonEventArgs e){ device=null;link=null;ResetCable();Draw();Viewport.Focus(); }
    void ResetCable(){cableMode=false;cableStart=null;CableModeLabel.Text="Connect cable";UpdateToolState();}
    void CableModeClick(object sender,RoutedEventArgs e)
    {
        if(cableMode) ResetCable();
        else {cableMode=true;cableStart=null; CableModeLabel.Text="Cancel cable";link=null;UpdateToolState();}
        Draw();
    }
    void CablePick(Device d)
    {
        if (cableStart is null) { cableStart=d;Draw();return; }
        Guard(()=>{
            if(lab.Links.Count>=512) throw new InvalidOperationException("This lab already has the 512-cable maximum.");
            link=lab.Connect(cableStart,d);device=null;ResetCable();InspectorTabs.SelectedItem=ConfigTab;Draw();Say("Cable connected.");
        });
    }
    void DeleteClick(object sender,RoutedEventArgs e)
    {
        if(link is { } l) {lab.Links.Remove(l);lab.Log("Topology","Removed selected cable.");}
        else if(device is { } d)
        {
            if (MessageBox.Show(this,$"Remove {d.Name}, its cables, and any associated lab mailboxes?","Delete device",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            lab.Links.RemoveAll(x=>x.Has(d.Id));lab.Devices.Remove(d);pcSessions.Remove(d.Id);changeSnapshots.Remove(d.Id);
            foreach(var node in lab.Devices){node.Server.Scope?.Leases.Remove(d.Id);node.Server.Directory?.Computers.RemoveAll(c=>c.Id==d.Id);node.Server.Mail?.Mailboxes.RemoveAll(b=>b.PcId==d.Id);}
            lab.Log("Topology",$"Removed {d.Name} and its cables.");
        }
        else {Say("Select a device or cable to delete.");return;}
        device=null;link=null;ResetCable();Draw();
    }
    void SetZoom(double value){Zoom.ScaleX=Zoom.ScaleY=Math.Clamp(value,0.5,1.75);ZoomLabel.Text=$"{Zoom.ScaleX:P0}";}
    void ZoomInClick(object sender,RoutedEventArgs e)=>SetZoom(Zoom.ScaleX+0.125);
    void ZoomOutClick(object sender,RoutedEventArgs e)=>SetZoom(Zoom.ScaleX-0.125);
    void ResetZoomClick(object sender,RoutedEventArgs e)=>SetZoom(1);
    void GradeClick(object sender,RoutedEventArgs e)
    {
        var report=GradeReport.Of(lab);Workbench.SelectedItem=LabTab;
        GradeOutput.Text=report.PaneText;
        ShowGradeResult(report);
        UpdateLog();Titles();Say("Grade updated.");
    }
    void PacketKey(object sender,KeyEventArgs e){if(e.Key==Key.Enter){PacketClick(sender,e);e.Handled=true;}}
    void PacketClick(object sender,RoutedEventArgs e)
    {
        if(device is not {} d){Say("Select a source device first.");return;}
        if(string.IsNullOrWhiteSpace(PacketTarget.Text)){Say("Enter the destination address or device name.");return;}
        var p=new NetworkEngine(lab).Send(d,PacketTarget.Text.Trim(),learnArp:true);
        TraceOutput.Text=p+Environment.NewLine+string.Join(Environment.NewLine,p.Trace);Workbench.SelectedItem=PacketsTab;
        lab.Log(d.Name,p.ToString());replay=p.Steps;replayIndex=0;replayRevision=lab.Revision;PaintReplay(true);UpdateLog();Titles();Say(p.ToString());
    }
    void CommandKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter){RunCommandClick(sender,e);e.Handled=true;}
        else if(HandleHistoryKey(e.Key,Keyboard.Modifiers))e.Handled=true;
    }
    bool HandleHistoryKey(Key key,ModifierKeys modifiers)
    {
        if(modifiers!=ModifierKeys.None)return false;
        switch(key)
        {
            case Key.Up:CommandInput.Text=consoleHistory.Previous(CommandInput.Text);break;
            case Key.Down:CommandInput.Text=consoleHistory.Next(CommandInput.Text);break;
            case Key.Escape when CommandInput.Text.Length>0:
                CommandInput.Clear();consoleHistory.ResetNavigation();break;
            default:return false;
        }
        CommandInput.CaretIndex=CommandInput.Text.Length;
        return true;
    }
    void RunCommandClick(object sender,RoutedEventArgs e)
    {
        var command=CommandInput.Text.Trim();CommandInput.Clear();
        if(command.Length==0)return;
        consoleHistory.Record(command);
        var output=new LabShell(lab).Run(device,command);
        PrintConsole($"> {(LabShell.IsSecret(command)?"[credential command hidden]":command)}\n{output}");
        Draw();CommandInput.Focus(); Say(output.Split('\n')[0]);
    }
    void PrintConsole(string output)
    {
        if(ConsoleOutput.Text.Length>35000)ConsoleOutput.Text=ConsoleOutput.Text[^18000..];
        ConsoleOutput.AppendText(Environment.NewLine+output+Environment.NewLine);ConsoleOutput.ScrollToEnd();
    }
    void HelpClick(object sender,RoutedEventArgs e)=>PrintConsole(LabShell.Help);
    void ClearClick(object sender,RoutedEventArgs e)=>ConsoleOutput.Clear();

    void Label(StackPanel panel,string text,bool header=false)
    {
        var label=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,header?11:4,0,3)};
        if(header)label.Style=(Style)FindResource("Caption");
        panel.Children.Add(label);
    }
    void ActionButton(StackPanel panel,string title,Action action)
    {
        var b=new Button{Content=title,Margin=new Thickness(0,8,0,4),HorizontalContentAlignment=HorizontalAlignment.Left};
        b.Click+=(_,_)=>Guard(action);panel.Children.Add(b);
    }
    Func<string> Field(StackPanel panel,string label,string initial="",bool secret=false)
    {
        Label(panel,label,true);
        if(secret)
        {
            var box=new PasswordBox{MaxLength=128};System.Windows.Automation.AutomationProperties.SetName(box,label);panel.Children.Add(box);
            return ()=>box.Password;
        }
        var tb=new TextBox{Text=initial,MaxLength=256};System.Windows.Automation.AutomationProperties.SetName(tb,label);panel.Children.Add(tb);
        return ()=>tb.Text.Trim();
    }
    static void Need(bool ok,string error){if(!ok)throw new InvalidOperationException(error);}
    Func<Addressing> AddressEditor(StackPanel panel,Addressing existing)
    {
        string[] values=[existing.IPv4,existing.Prefix4.ToString(Invariant),existing.Gateway4,existing.IPv6,existing.Prefix6.ToString(Invariant),existing.Gateway6,existing.Dns];
        var fields=AddressLabels.Select((label,i)=>Field(panel,label,values[i])).ToArray();
        return ()=>{
            var v=fields.Select(f=>f()).ToArray();
            bool Family(string t,AddressFamily family)=>t.Length==0||IpMath.Parse(t,out var ip)&&ip.AddressFamily==family;
            Need(Family(v[0],AddressFamily.InterNetwork)&&Family(v[2],AddressFamily.InterNetwork),"Enter valid IPv4 addresses.");
            Need(Family(v[3],AddressFamily.InterNetworkV6)&&Family(v[5],AddressFamily.InterNetworkV6),"Enter valid IPv6 addresses.");
            Need(v[6]==""||IpMath.Parse(v[6],out _),"Enter a valid DNS server IP.");
            Need(IpMath.TryIPv4Prefix(v[1],out int a),"Enter an IPv4 prefix (0–32) or contiguous dotted-decimal mask.");
            Need(int.TryParse(v[4],out int b)&&b is >=0 and <=128,"IPv6 prefix must be 0–128.");
            return new Addressing{IPv4=v[0],Prefix4=a,Gateway4=v[2],IPv6=v[3],Prefix6=b,Gateway6=v[5],Dns=v[6]};
        };
    }
    void Inspector()
    {
        ConfigPane.Children.Clear();ToolsPane.Children.Clear();
        if(link is { } selected)
        {
            var a=lab.Get(selected.A);var b=lab.Get(selected.B);
            SelectionTitle.Text="Ethernet cable";SelectionDetail.Text=$"{a.Name} ↔ {b.Name}";
            var enabled=new CheckBox{Content="Cable connected",IsChecked=selected.Enabled}; ConfigPane.Children.Add(enabled);
            var left=PortEditor(a,selected.PortA);var right=PortEditor(b,selected.PortB);
            ActionButton(ConfigPane,"Apply cable & ports",()=>{
                var x=left();var y=right();
                CableSettings.Apply(lab,selected,enabled.IsChecked==true,x,y);
                lab.Log("Topology",$"Updated cable {a.Name} ↔ {b.Name}.");Draw();Say("Cable settings saved.");
            });
            Label(ToolsPane,"Select a server or endpoint for role and client tools.");
            return;
        }
        if(device is not {} d){SelectionTitle.Text="Nothing selected";SelectionDetail.Text="Select a device or cable on the canvas.";Label(ConfigPane,"Device and port settings show here.");Label(ToolsPane,"Server and workstation tools show here.");return;}
        SelectionTitle.Text=d.Name;SelectionDetail.Text=$"{KindLabel(d.Kind)}  •  {(d.Online?"Online":"Offline")}"+(d.Domain!=""?$"  •  {d.Domain}":"");
        var name=Field(ConfigPane,"Device name",d.Name);
        var online=new CheckBox{Content="Power on",IsChecked=d.Online};ConfigPane.Children.Add(online);
        Func<Addressing>? address=null;
        if(d.IsGateway) Label(ConfigPane,"Set interface addresses on each cable. Static routes use next hops on a directly connected subnet.");
        else if(d.Kind==DeviceKind.Switch) Label(ConfigPane,"Set VLANs on each cable port. Leave tagged VLANs blank for access mode.");
        else address=AddressEditor(ConfigPane,d.Network);
        ActionButton(ConfigPane,"Apply device configuration",()=>{
            var updated=name();
            Need(updated.Length is >0 and <=64&&updated.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_'),"Use a device name up to 64 letters, numbers, hyphens or underscores.");
            Need(lab.Find(updated) is null || lab.Find(updated)==d,"A device already has that name.");
            var assigned=address?.Invoke();
            if(assigned is not null)d.Network=assigned;
            if(d.Name!=updated)
                foreach(var domain in lab.Devices.Select(n=>n.Server.Directory).OfType<DirectoryDomain>())
                    for(var i=0;i<domain.Computers.Count;i++)if(domain.Computers[i].Id==d.Id)domain.Computers[i]=domain.Computers[i] with {Name=updated};
            d.Name=updated;d.Online=online.IsChecked==true;
            if(!d.Online)WorkstationAccounts.SignOut(d);
            lab.Log(d.Name,"Updated device configuration.");Draw();Say("Device settings saved.");
        });
        if(d.Kind==DeviceKind.Router) ActionButton(ConfigPane,"Open router workspace",()=>OpenWorkspace(d));
        if(d.Kind==DeviceKind.Switch) ActionButton(ConfigPane,"Open switch workspace",()=>OpenWorkspace(d));
        if(d.Kind==DeviceKind.Computer) ActionButton(ConfigPane,"Open PC desktop",()=>OpenWorkspace(d));
        if(d.Kind==DeviceKind.Server) ActionButton(ConfigPane,"Open server workspace",()=>OpenWorkspace(d));
        if(d.Kind==DeviceKind.Firewall) ActionButton(ConfigPane,"Open firewall workspace",()=>OpenWorkspace(d));
        if(d.IsGateway) GatewayEditor(d);
        AdminTools(d);
    }
    Func<PortEdit> PortEditor(Device owner,Port port)
    {
        Label(ConfigPane,owner.Name.ToUpperInvariant()+" PORT",true);
        var enabled=new CheckBox{Content="Port enabled",IsChecked=port.Enabled};ConfigPane.Children.Add(enabled);
        Func<string>? access=null,tagged=null;
        if(owner.Kind==DeviceKind.Switch)
        {
            access=Field(ConfigPane,"Access VLAN",port.AccessVlan.ToString(Invariant));
            tagged=Field(ConfigPane,"Tagged VLANs, comma-separated",string.Join(",",port.TaggedVlans));
        }
        var ip=owner.IsGateway?AddressEditor(ConfigPane,port.Network):null;
        return ()=>{
            int vlan=1;var tags=new List<int>();
            if(access is not null && tagged is not null)
            {
                Need(int.TryParse(access(),out vlan)&&vlan is >=1 and <=4094,"Access VLAN must be 1–4094.");
                foreach(var t in tagged().Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
                {
                    Need(int.TryParse(t,out var parsed)&&parsed is >=1 and <=4094,"Tagged VLANs must be comma-separated IDs from 1 to 4094.");
                    if(!tags.Contains(parsed)) tags.Add(parsed);
                }
            }
            return new PortEdit(enabled.IsChecked==true,vlan,tags,ip?.Invoke()??port.Network);
        };
    }
    void GatewayEditor(Device d)
    {
        Label(ConfigPane,"STATIC ROUTES",true);
        var i=0;
        foreach(var route in d.Routes.ToArray())
        {
            var index=i++;ActionButton(ConfigPane,$"Remove {route.Network} via {route.NextHop}",()=>{d.Routes.RemoveAt(index);lab.Log(d.Name,"Removed static route.");Draw();});
        }
        var cidr=Field(ConfigPane,"Destination prefix","");var hop=Field(ConfigPane,"Next-hop IP","");
        ActionButton(ConfigPane,"Add static route",()=>{
            var destination=cidr();var next=hop();
            Need(IpMath.Cidr(destination,out var network,out var bits)&&IpMath.Parse(next,out var nextIp)&&network.AddressFamily==nextIp.AddressFamily,"Enter a valid prefix and a next hop in the same address family.");
            var canonical=$"{IpMath.FirstAddress(network,bits)}/{bits}";
            d.Routes.RemoveAll(r=>r.Network==canonical);d.Routes.Add(new(canonical,next));lab.Log(d.Name,$"Added route {canonical} via {next}.");Draw();
        });
        if(d.Kind!=DeviceKind.Firewall)return;
        Label(ConfigPane,"FIREWALL • FIRST MATCH, DEFAULT DENY",true);
        foreach(var rule in d.Rules.ToArray())
            ActionButton(ConfigPane,$"Remove {(rule.Allow?"Allow":"Deny")} {rule.Protocol?.ToString()??"Any"}\n{rule.Source} → {rule.Destination}",()=>{d.Rules.Remove(rule);lab.Log(d.Name,"Removed firewall rule.");Draw();});
        var from=Field(ConfigPane,"Source CIDR or *","*");var to=Field(ConfigPane,"Destination CIDR or *","*");
        var protocol=Field(ConfigPane,"Protocol (*, Icmp, Dns, Dhcp, Directory, Smb, Http, Smtp, Pop3)","Icmp");
        var allow=new CheckBox{Content="Allow matching packets",IsChecked=true};ConfigPane.Children.Add(allow);
        ActionButton(ConfigPane,"Append rule",()=>{
            var s=from();var t=to();var p=protocol();Traffic? traffic=null;
            Need((s=="*"||IpMath.Cidr(s,out _,out _))&&(t=="*"||IpMath.Cidr(t,out _,out _)),"Use * or a valid CIDR prefix.");
            if(p!="*"){Need(Enum.TryParse<Traffic>(p,true,out var requested)&&Enum.IsDefined(requested),"Unknown protocol.");traffic=requested;}
            d.Rules.Add(new(s,t,traffic,allow.IsChecked==true));lab.Log(d.Name,"Appended firewall rule.");Draw();
        });
    }

    void AdminTools(Device d)
    {
        var svc=new WindowsServices(lab);
        void Change(string title,string[] labels,string[] initial,Action<string[]> action,int secret=-1)
        {
            var expandable=new Expander{Header=title,Foreground=Theme("Text"),Margin=new Thickness(0,7,0,3)};
            var box=new StackPanel{Margin=new Thickness(4,2,0,4)};expandable.Content=box;ToolsPane.Children.Add(expandable);
            var f=labels.Select((n,i)=>Field(box,n,initial.Length>i?initial[i]:"",i==secret)).ToArray();
            ActionButton(box,"Apply",()=>{action(f.Select(x=>x()).ToArray());Draw();Say($"{title}: done.");});
        }
        void Builtin(string title,string command)
        {ActionButton(ToolsPane,title,()=>{Workbench.SelectedItem=ConsoleTab;PrintConsole($"> {command}\n{new LabShell(lab).Run(d,command)}");UpdateLog();Titles();});}
        if(d.Kind==DeviceKind.Server)
        {
            Label(ToolsPane,$"Roles: {(d.Server.Directory is null?"No AD DS":d.Server.Directory.Name)} · DNS {(d.Server.DnsEnabled?"on":"off")} · DHCP {(d.Server.Scope is null?"off":"on")} · {d.Server.Shares.Count} share(s)");
            if(d.Server.Directory is null)Change("Promote to domain controller",["Domain DNS name"],["corp.test"],x=>svc.CreateDomain(d,x[0]));
            else
            {
                var a=d.Server.Directory;
                Label(ToolsPane,$"{a.Ous.Count} OUs · {a.Users.Count} users · {a.Groups.Count} groups · {a.Computers.Count} computers",true);
                Change("Create organizational unit",["OU"],[],x=>svc.AddOu(d,x[0]));
                Change("Create lab user",["Username","OU","Invented lab password"],["","Users"],x=>svc.AddUser(d,x[0],x[1],x[2]),2);
                Change("Create security group",["Group"],[],x=>svc.AddGroup(d,x[0]));
                Change("Add group member",["Group","User"],[],x=>svc.AddMember(d,x[0],x[1]));
                Change("Create and link Group Policy",["Policy name","OU","Setting key","Setting value"],[],x=>svc.SetPolicy(d,x[0],x[1],x[2],x[3]));
            }
            if(!d.Server.DnsEnabled)ActionButton(ToolsPane,"Enable DNS",()=>{svc.DnsEnable(d);Draw();});
            Change("Add DNS A / AAAA record",["DNS name","Address"],[],x=>svc.DnsAdd(d,x[0],x[1]));
            Change("Configure IPv4 DHCP scope",["Start IP","End IP","Prefix","Gateway (optional)","DNS (optional)"],["","","24","",d.Network.IPv4],x=>{
                Need(IpMath.TryIPv4Prefix(x[2],out var bits),"Enter an IPv4 prefix or contiguous dotted-decimal mask.");svc.SetScope(d,x[0],x[1],bits,x[3],x[4]);});
            var home=d.Server.WebHome;
            Change("Publish HTTP home page",["Page title (1–80 characters)","Plain text (1–256 characters)"],
                [home?.Title??"Lab portal",home?.Body??"Welcome to this simulated server."],
                x=>new WebSimulation(lab).Configure(d,new(x[0],x[1])));
            if(home is not null)
            {
                var web=new WebSimulation(lab);
                if(d.Server.WebImage is { } attached)
                    Label(ToolsPane,$"Web image: {attached.Width} × {attached.Height} · {WebSimulation.ImagePath}");
                ActionButton(ToolsPane,d.Server.WebImage is null?"Import PNG for home page":"Replace home page PNG",()=>{
                    var dialog=new OpenFileDialog{Filter="PNG image (*.png)|*.png",CheckFileExists=true,Multiselect=false};
                    if(dialog.ShowDialog(this)!=true)return;
                    var pixels=WebImageImporter.FromFile(dialog.FileName);
                    web.ConfigureImage(d,pixels);Draw();Say("Added a simulated HTTP image.");
                });
                if(d.Server.WebImage is not null)
                    ActionButton(ToolsPane,"Remove home page image",()=>{web.ConfigureImage(d,null);Draw();Say("Web image removed.");});
                ActionButton(ToolsPane,"Stop simulated HTTP",()=>{
                    if(d.Server.WebImage is not null &&
                       MessageBox.Show(this,"Stop HTTP and remove the published home page and image?","Stop simulated HTTP",
                           MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                    web.Configure(d,null);Draw();Say("Simulated HTTP stopped.");
                });
            }
            var mail=new MailSimulation(lab);
            if(d.Server.Mail is not { } mailRole)
                Change("Set up simulated mail",["Lab mail domain (.test)"],["corp.test"],x=>mail.Configure(d,x[0],true));
            else
            {
                Label(ToolsPane,$"Mail: {mailRole.Domain} · {(mailRole.Enabled?"running":"stopped")} · {mailRole.Mailboxes.Count} assigned mailbox(es)");
                foreach(var box in mailRole.Mailboxes)
                    Label(ToolsPane,$"{box.User}@{mailRole.Domain} → {lab.Get(box.PcId).Name}");
                ActionButton(ToolsPane,mailRole.Enabled?"Stop simulated mail":"Start simulated mail",
                    ()=>{mail.Configure(d,mailRole.Domain,!mailRole.Enabled);Draw();});
                Change("Assign a lab mailbox to a PC",["PC device name","Mailbox name (before @)"],["PC01","alice"],x=>
                    mail.AddMailbox(d,lab.Find(x[0])??throw new InvalidOperationException("PC not found."),x[1]));
            }
            Change("Create file share",["Share name"],[],x=>svc.Share(d,x[0]));
            Change("Set share or NTFS permission",["Share name","Layer: Share or NTFS","User, group, or Everyone","Right: Read or Write","Effect: Allow or Deny"],["","Share","","Read","Allow"],x=>{
                Need(x[1].Equals("Share",StringComparison.OrdinalIgnoreCase)||x[1].Equals("NTFS",StringComparison.OrdinalIgnoreCase),"Use Share or NTFS.");
                Need(Enum.TryParse<Access>(x[3],true,out var right)&&Enum.IsDefined(right),"Use Read or Write.");
                Need(x[4].Equals("Allow",StringComparison.OrdinalIgnoreCase)||x[4].Equals("Deny",StringComparison.OrdinalIgnoreCase),"Use Allow or Deny.");
                svc.SetAcl(d,x[0],x[1].Equals("NTFS",StringComparison.OrdinalIgnoreCase),x[2],right,x[4].Equals("Allow",StringComparison.OrdinalIgnoreCase));
            });
            Builtin("Show DNS records","Get-DnsServerResourceRecord");
            Builtin("Show DHCP scope","Get-DhcpServerv4Scope");
            Builtin("Show shares","Get-SmbShare");
        }
        if(d.Kind is DeviceKind.Computer or DeviceKind.Printer || d.Kind==DeviceKind.Server&&d.Server.Directory is null)
        {
            if(d.Kind!=DeviceKind.Server)ActionButton(ToolsPane,"Renew IPv4 DHCP lease",()=>{var ip=svc.Renew(d);Draw();Say($"Lease received: {ip}.");});
            if(d.Kind!=DeviceKind.Printer)
            {
                Label(ToolsPane,d.SignedIn==""?"No user signed in.":$"Signed in as {d.SignedIn}.");
                Change("Join simulated domain",["Domain","Computer OU"],["corp.test","Computers"],x=>svc.Join(d,x[0],x[1]));
                Change("Sign in with lab account",["Username","Invented lab password"],[],x=>svc.SignIn(d,x[0],x[1]),1);
                if(d.SignedIn!="")ActionButton(ToolsPane,"Sign out",()=>{WorkstationAccounts.SignOut(d);Draw();});
                Builtin("Show applied policy","gpresult /r");
                Change("Check file share access",["Server device name","Share name","Right: Read or Write"],["SRV01","Sales","Read"],x=>{
                    var server=lab.Find(x[0])??throw new InvalidOperationException("Server not found.");
                    Need(Enum.TryParse<Access>(x[2],true,out var right)&&Enum.IsDefined(right),"Use Read or Write.");
                    var ok=svc.AccessShare(d,server,x[1],right);PrintConsole(ok?"Access granted.":"Access denied.");Workbench.SelectedItem=ConsoleTab;
                });
            }
        }
        if(d.Kind is DeviceKind.Switch or DeviceKind.Router or DeviceKind.Firewall)Label(ToolsPane,"Use Configure for device settings or select an Ethernet cable to configure its ports.");
    }
    internal static void SmokeDarkChoice(ComboBox combo)
    {
        combo.Measure(new Size(300,100));
        combo.ApplyTemplate();
        if(combo.Foreground is not SolidColorBrush label || label.Color!=((SolidColorBrush)combo.FindResource("Text")).Color ||
           combo.Template.FindName("ChoicePopup",combo) is not Border {Background:SolidColorBrush popup} ||
           popup.Color!=((SolidColorBrush)combo.FindResource("Raised")).Color)
            throw new InvalidOperationException("A dropdown did not use the theme field and popup colors.");
    }

    internal static void SmokeWorkspaceContrast(Window window,params string[] comboNames)
    {
        if(window.Background is not SolidColorBrush background ||
           background.Color!=((SolidColorBrush)window.FindResource("WorkspaceBlue")).Color)
            throw new InvalidOperationException("Workspace did not use its WorkspaceBlue background: "+window.Title);
        foreach(var name in comboNames)SmokeDarkChoice((ComboBox)window.FindName(name));
    }

    void SmokeServerPaletteCaption()
    {
        UpdateLayout();
        var caption=paletteLabels.Single(l=>l.Text=="Windows Server");
        if(DevicesPanelRail.Width!=RailWide || caption.Parent is not DockPanel row ||
           caption.TextWrapping!=TextWrapping.Wrap || caption.ActualWidth<=0 || caption.ActualHeight<=0)
            throw new InvalidOperationException("The Windows Server caption must wrap in the expanded Devices rail.");
        var bounds=caption.TransformToAncestor(row).TransformBounds(new Rect(caption.RenderSize));
        var text=new FormattedText(caption.Text,CultureInfo.CurrentUICulture,caption.FlowDirection,
            new Typeface(caption.FontFamily,caption.FontStyle,caption.FontWeight,caption.FontStretch),
            caption.FontSize,caption.Foreground,VisualTreeHelper.GetDpi(caption).PixelsPerDip);
        if(bounds.Right>row.ActualWidth+0.5 ||
           (text.Width>caption.ActualWidth+0.5 && caption.ActualHeight<text.Height*1.5))
            throw new InvalidOperationException("The Windows Server caption was clipped in the Devices rail.");
    }

    void SmokeReadableCardsAndGuide()
    {
        var testLab=new LabState();
        var pc=testLab.Add(DeviceKind.Computer,40,40);
        pc.Network.IPv4="255.255.255.254";
        var original=lab;
        try
        {
            Replace(testLab,null);
            var card=cards[pc.Id];
            // Replay uses the thickest border, which leaves the least room for labels.
            card.BorderThickness=new Thickness(3);
            UpdateLayout();
            var stack=(StackPanel)card.Child;
            var labels=stack.Children.OfType<TextBlock>().ToArray();
            if(labels.Length!=2||labels[0].Text!="WORKSTATION"||labels[1].Text!=pc.Network.IPv4)
                throw new InvalidOperationException("The topology card lost its device kind or IPv4 address.");
            foreach(var label in labels)
            {
                var text=new FormattedText(label.Text,CultureInfo.CurrentUICulture,label.FlowDirection,
                    new Typeface(label.FontFamily,label.FontStyle,label.FontWeight,label.FontStretch),
                    label.FontSize,label.Foreground,VisualTreeHelper.GetDpi(label).PixelsPerDip);
                var bounds=label.TransformToAncestor(card).TransformBounds(new Rect(label.RenderSize));
                if(text.Width>label.ActualWidth+0.5||text.Height>label.ActualHeight+0.5||
                   bounds.Top<card.BorderThickness.Top-0.5||bounds.Bottom>card.ActualHeight-card.BorderThickness.Bottom+0.5)
                    throw new InvalidOperationException($"Topology card clipped '{label.Text}' at {AppTextHost.Choice}: text={text.Width}x{text.Height}, label={label.ActualWidth}x{label.ActualHeight}, bounds={bounds}, card={card.ActualWidth}x{card.ActualHeight}.");
            }
        }
        finally { Replace(original,null); }

        var guide=new UserGuideWindow{Owner=this,Width=520,Height=360};
        try { guide.Show(); guide.SmokeContentsLayout(); }
        finally { guide.Close(); }
    }

    void SmokeKeyboardFocusPalettes()
    {
        var original=AppThemeHost.Preference;
        var standard=new Button{Content="Standard action",MinWidth=180};
        var primary=new Button{Content="Primary action",Style=(Style)Application.Current.FindResource("Primary")};
        var input=new TextBox{Text="Editable"};
        var panel=new StackPanel{Margin=new Thickness(12)};
        panel.Children.Add(standard);panel.Children.Add(primary);panel.Children.Add(input);
        var window=new Window{Owner=this,Content=panel,Title="Keyboard focus smoke",SizeToContent=SizeToContent.WidthAndHeight,ShowInTaskbar=false};
        try
        {
            window.Show();window.UpdateLayout();
            foreach(var highContrast in new[]{false,true})
            {
                AppThemeHost.Apply(AppTheme.Light,highContrast);
                window.UpdateLayout();
                if(highContrast && ((SolidColorBrush)window.FindResource("Text")).Color!=SystemColors.WindowTextColor)
                    throw new InvalidOperationException("High Contrast did not apply the actual system text brush.");
                ExpectRing(standard,"Accent",focus:true);
                if(!standard.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)))
                    throw new InvalidOperationException("Tab navigation could not reach the primary action.");
                ExpectRing(primary,"Text",focus:false);
                if(!primary.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)) || !input.IsKeyboardFocused ||
                   input.BorderThickness!=new Thickness(2) || input.BorderBrush is not SolidColorBrush border ||
                   border.Color!=((SolidColorBrush)input.FindResource("Accent")).Color)
                    throw new InvalidOperationException("The editable field did not visibly follow keyboard focus.");
            }
        }
        finally { window.Close();AppThemeHost.Apply(original); }

        static void ExpectRing(Button button,string key,bool focus)
        {
            if(focus)Keyboard.Focus(button);
            button.ApplyTemplate();
            if(!button.IsKeyboardFocused || button.Template.FindName("FocusRing",button) is not Border ring ||
               !ring.IsVisible || ring.BorderThickness!=new Thickness(2) ||
               ring.BorderBrush is not SolidColorBrush brush || brush.Color!=((SolidColorBrush)button.FindResource(key)).Color)
                throw new InvalidOperationException($"Missing visible keyboard focus ring: {key}.");
        }
    }

    void SmokeTextSize()
    {
        try
        {
            var before=AppSettings.Load(settingsPath);
            if(before.TextSize!=AppTextSize.Standard||TextStandardItem.IsChecked!=true||FontSize!=AppTextSize.Body(AppTextSize.Standard))
                throw new InvalidOperationException("Text size did not start on Standard.");
            SmokeServerPaletteCaption();
            void SelectVisibleSize(MenuItem item)
            {
                AppearanceMenu.IsSubmenuOpen=true;
                Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.ContextIdle);
                if(AppearanceMenu.Template.FindName("PART_Popup",AppearanceMenu) is not System.Windows.Controls.Primitives.Popup {IsOpen:true}
                    ||!item.IsVisible||!item.IsEnabled)
                    throw new InvalidOperationException($"Text size option is not available in Appearance: {item.Header}.");
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                AppearanceMenu.IsSubmenuOpen=false;
            }
            SelectVisibleSize(TextLargeItem);
            if(AppSettings.Load(settingsPath).TextSize!=AppTextSize.Large||!TextLargeItem.IsChecked||FontSize!=AppTextSize.Body(AppTextSize.Large))
                throw new InvalidOperationException("Large text size did not apply from Appearance.");
            SmokeServerPaletteCaption();
            SmokeReadableCardsAndGuide();
            SelectVisibleSize(TextExtraLargeItem);
            SmokeServerPaletteCaption();
            SmokeReadableCardsAndGuide();
            var large=AppSettings.Load(settingsPath);
            if(large.TextSize!=AppTextSize.ExtraLarge||large.Theme!=before.Theme||TextExtraLargeItem.IsChecked!=true||TextStandardItem.IsChecked)
                throw new InvalidOperationException("Extra Large text was not saved separately from the theme.");
            if(FontSize!=AppTextSize.Body(AppTextSize.ExtraLarge)||(double)FindResource("Font22")!=AppTextSize.Size(22,AppTextSize.ExtraLarge))
                throw new InvalidOperationException("Extra Large text did not reach the main window.");
            var study=new StudyWindow(StudySection.Tutorials){Owner=this};
            try
            {
                study.Show();
                if(study.FontSize!=AppTextSize.Body(AppTextSize.ExtraLarge))
                    throw new InvalidOperationException("A new window did not take the Extra Large text size.");
            }
            finally{study.Close();}
        }
        finally
        {
            AppearanceMenu.IsSubmenuOpen=false;
            ApplyTextSize(AppTextSize.Standard,persist:true);
        }
    }

    void SmokeAppearance()
    {
        try
        {
            var before=AppSettings.Load(settingsPath);
            if(before.Theme!=AppTheme.Dark||!DarkThemeItem.IsChecked||LightThemeItem.IsChecked||!before.ShouldShowTour)
                throw new InvalidOperationException("Appearance did not start on Dark with the tour still pending.");
            AppearanceClick(LightThemeItem,new RoutedEventArgs());
            var light=AppSettings.Load(settingsPath);
            if(light.Theme!=AppTheme.Light||!LightThemeItem.IsChecked||DarkThemeItem.IsChecked||!light.ShouldShowTour)
                throw new InvalidOperationException("Light appearance was not saved beside the tour setting.");
            if(Background is not SolidColorBrush windowBg || FindResource("Bg") is not SolidColorBrush bg || windowBg.Color!=bg.Color)
                throw new InvalidOperationException("Light appearance did not reach the main window background.");
            if(FindResource("Text") is not SolidColorBrush text)
                throw new InvalidOperationException("Light text brush was missing.");
            var ratio=ColorContrast.Ratio(text.Color.R,text.Color.G,text.Color.B,bg.Color.R,bg.Color.G,bg.Color.B);
            if(ratio<ColorContrast.MinimumText)
                throw new InvalidOperationException($"Light text contrast is {ratio:0.00}:1.");
            var pc=lab.Devices.First(d=>d.Kind==DeviceKind.Computer);
            var label=((StackPanel)cards[pc.Id].Child).Children.OfType<TextBlock>().Single(t=>t.Text==KindLabel(pc.Kind));
            if(label.Foreground is not SolidColorBrush kind || kind.Color!=((SolidColorBrush)FindResource("DeviceComputer")).Color)
                throw new InvalidOperationException("A device label did not use the light theme color.");
            if(lines.Values.First().Visible.Stroke is not SolidColorBrush cable || cable.Color!=((SolidColorBrush)FindResource("LinkUp")).Color)
                throw new InvalidOperationException("A cable did not use the light theme color.");
            AppearanceClick(DarkThemeItem,new RoutedEventArgs());
            var dark=AppSettings.Load(settingsPath);
            if(dark.Theme!=AppTheme.Dark||!DarkThemeItem.IsChecked||LightThemeItem.IsChecked||!dark.ShouldShowTour)
                throw new InvalidOperationException("Switching back to Dark did not save.");
        }
        finally
        {
            ApplyAppearance(AppTheme.Dark,persist:true);
        }
    }

    public void Smoke()
    {
        SmokeBuildIdentity();
        SmokeWindowPlacement();
        var startup=Exercises.Create(Exercises.StartupLab);
        if(lab.Devices.Count!=startup.Devices.Count||cards.Count!=startup.Devices.Count||lines.Count!=startup.Links.Count)throw new InvalidOperationException("Startup topology did not render.");
        if(Palette.Children.Count!=Enum.GetValues<DeviceKind>().Length ||
           Palette.Children.OfType<Button>().Any(b=>b.Content is not DockPanel row || row.Children[0] is not Image {Source: DrawingImage}) ||
           cards.Values.Any(c=>c.Child is not StackPanel stack || stack.Children.OfType<DockPanel>().SingleOrDefault() is not { } row || row.Children[0] is not Image {Source: DrawingImage}))
            throw new InvalidOperationException("Device icons did not load in both the palette and canvas.");
        Guard(()=>WebImageImporter.FromPng([0]),showDialog:false);
        if(!Status.Text.Contains("valid PNG file",StringComparison.Ordinal))
            throw new InvalidOperationException("A malformed PNG did not report an import error.");
        Guard(()=>Persistence.Decode("{\"SchemaVersion\":9}"),showDialog:false);
        if(!Status.Text.Contains("newer version of EITS (lab schema 9)",StringComparison.Ordinal) ||
           !Status.Text.Contains("the file was not changed",StringComparison.Ordinal))
            throw new InvalidOperationException("A future lab did not report the version and safe refusal.");
        SmokeAppearance();
        SmokeKeyboardFocusPalettes();
        SmokeTextSize();
        var demo=Exercises.Create(Exercises.Office,true);Replace(demo,null);
        device=lab.Find("PC01");
        Workbench.SelectedItem=ConsoleTab;
        void RunSmokeCommand(string line){CommandInput.Text=line;RunCommandClick(this,new RoutedEventArgs());}
        RunSmokeCommand("ipconfig");
        RunSmokeCommand("signin placeholder history-secret-sentinel");
        RunSmokeCommand("help");
        CommandInput.Text="unfinished draft";
        if(HandleHistoryKey(Key.Up,ModifierKeys.Shift) ||
           !HandleHistoryKey(Key.Up,ModifierKeys.None) || CommandInput.Text!="help" ||
           !HandleHistoryKey(Key.Up,ModifierKeys.None) || CommandInput.Text!="ipconfig" ||
           !HandleHistoryKey(Key.Down,ModifierKeys.None) || CommandInput.Text!="help" ||
           !HandleHistoryKey(Key.Down,ModifierKeys.None) || CommandInput.Text!="unfinished draft" ||
           ConsoleOutput.Text.Contains("history-secret-sentinel",StringComparison.Ordinal))
            throw new InvalidOperationException("Topology console history did not recall commands safely and restore the draft.");
        device=lab.Find("SRV01");
        if(!HandleHistoryKey(Key.Up,ModifierKeys.None) || CommandInput.Text.Length!=0)
            throw new InvalidOperationException("Topology console history crossed device selection.");
        RunSmokeCommand("help");
        Replace(demo,null);
        if(!HandleHistoryKey(Key.Up,ModifierKeys.None) || CommandInput.Text.Length!=0)
            throw new InvalidOperationException("Topology console history crossed lab replacement.");
        device=lab.Find("PC01");PacketTarget.Text="SRV01";PacketClick(this,new RoutedEventArgs());
        if(!TraceOutput.Text.StartsWith("PASS",StringComparison.Ordinal)||!ReplayNext.IsEnabled)throw new InvalidOperationException("Packet UI did not report connectivity and replay.");
        while(ReplayNext.IsEnabled)ReplayNextClick(this,new RoutedEventArgs());
        if(!ReplayStep.Text.Contains("Delivered",StringComparison.Ordinal))throw new InvalidOperationException("Replay did not show successful delivery.");
        GradeClick(this,new RoutedEventArgs());
        if(!GradeOutput.Text.StartsWith("6 / 6",StringComparison.Ordinal))throw new InvalidOperationException("Grade UI failed.");
        savedRevision=lab.Revision;
        SmokeConnectivityLab();
        var routing=Exercises.Create(Exercises.Routing,true);
        var workspace=new RouterWindow(routing,routing.Find("RTR01")!);
        try { workspace.Smoke(); }
        finally { workspace.Close(); }
        var clientLab=Exercises.Create(Exercises.ClientConnectivity);
        var pc=clientLab.Find("PC01")!;
        var desktop=new PcWindow(clientLab,pc);
        try
        {
            desktop.Smoke();
            var server=clientLab.Find("SRV01")!;
            new WebSimulation(clientLab).Configure(server,new("Lab portal","Hello from SRV01."));
            desktop.SmokeBrowser("http://10.77.30.10");
            pc.Network.Dns=server.Network.IPv4;
            new WindowsServices(clientLab).DnsAdd(server,"portal.corp.test",server.Network.IPv4);
            desktop.SmokeBrowser("http://portal.corp.test");
            var web=new WebSimulation(clientLab);
            web.ConfigureImage(server,WebImageImporter.FromPng(Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAYAAAD0In+KAAAADklEQVR4nGP4z8DwHwQBEPgD/U6VwW8AAAAASUVORK5CYII=")));
            desktop.SmokeWebImage("http://portal.corp.test");
            web.ConfigureImage(server,null);
            desktop.SmokeBrowser("http://portal.corp.test");
            var peer=clientLab.Add(DeviceKind.Computer,250,80);
            clientLab.Connect(peer,clientLab.Find("SW01")!);
            peer.Network.IPv4="10.77.30.21";
            var mail=new MailSimulation(clientLab);
            mail.Configure(server,"corp.test",true);
            mail.AddMailbox(server,pc,"alice");mail.AddMailbox(server,peer,"bob");
            var peerDesktop=new PcWindow(clientLab,peer);
            try{desktop.SmokeMail(peerDesktop,server.Network.IPv4);}
            finally{peerDesktop.Close();}
        }
        finally { desktop.Close(); }
        var offline=clientLab.Add(DeviceKind.Computer,0,0); offline.Online=false;
        var offlineDesktop=new PcWindow(clientLab,offline);
        try { offlineDesktop.SmokePoweredOff(); }
        finally { offlineDesktop.Close(); }
        SmokeDnsRights();
        savedRevision=lab.Revision;
        SmokeServiceDeskLab();
        SmokeServerWorkspace();
        SmokeServerWrongPassword();
        SmokeServerElevation();
        SmokeSwitchWorkspace();
        SmokeWorkspaceMinimize();
        SmokeFirewallWorkspace();
        SmokeSalesDriveLab();
        SmokeAddressPlan();
        SmokeTopologySlice();
        savedRevision=lab.Revision;
        BranchOutageItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        GradeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(lab.Exercise!=BranchOutage.Id || cards.Count!=9 || lines.Count!=9 ||
           !BriefText.Contains("INC-1042",StringComparison.Ordinal) ||
           !GradeOutput.Text.StartsWith("2 / 6 objectives met",StringComparison.Ordinal))
            throw new InvalidOperationException("Branch outage did not open or show its expected initial grade.");
        savedRevision=lab.Revision;
        SmokeTransportOsiLab();
        savedRevision=lab.Revision;
        var authorLab=new LabState();
        var source=authorLab.Add(DeviceKind.Computer,0,0);source.Network.IPv4="10.12.1.10";
        var destination=authorLab.Add(DeviceKind.Server,200,0);destination.Network.IPv4="10.12.1.20";
        authorLab.Connect(source,destination);
        var discard=new LabBuilderWindow(authorLab,null){Owner=this};
        try { discard.SmokeDiscard(); }
        finally { if(discard.IsLoaded) discard.Close(); }
        if(authorLab.CustomExercise is not null)
            throw new InvalidOperationException("Esc in Lab Builder applied a draft.");
        var author=new LabBuilderWindow(authorLab,null){Owner=this};
        try
        {
            SmokeWorkspaceContrast(author,"Type","Source","Target");
            author.Smoke();
        }
        finally{author.Close();}
        authorLab.Links.Single().Enabled=false;
        var lesson=authorLab.CustomExercise! with {Hints=["Check the link light.","Check the cable state."]};
        var previousLab=lab;
        Replace(LabBuilder.LearnerCopy(authorLab,lesson,true),null);
        if(HintMode.SelectedIndex!=0 || RevealHint.Visibility!=Visibility.Collapsed || RevealedHints.Text.Length!=0)
            throw new InvalidOperationException("A guided lab did not open in No Hints mode.");
        HintMode.SelectedIndex=1;
        RevealHint.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(RevealedHints.Text!="Hint 1: Check the link light.")
            throw new InvalidOperationException("Guided mode did not reveal exactly one hint.");
        HintMode.SelectedIndex=0;
        if(RevealedHints.Text.Length!=0 || RevealedHints.Visibility!=Visibility.Collapsed)
            throw new InvalidOperationException("Switching to No Hints did not clear revealed hints.");
        Replace(LabBuilder.LearnerCopy(authorLab,lesson,false),null);
        if(HintMode.IsEnabled || RevealHint.Visibility!=Visibility.Collapsed)
            throw new InvalidOperationException("A hint-free starter exposed guided controls.");
        SmokeGeneratePracticeCopy();
        Replace(previousLab,null);
        DnsVariantButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        GradeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(lab.Exercise!=DnsOutage.First || path!=null || !BriefText.Contains("INC-1058",StringComparison.Ordinal) ||
           !GradeOutput.Text.StartsWith("2 / 4 objectives met",StringComparison.Ordinal))
            throw new InvalidOperationException("DNS variant did not open as a fresh lab or show the expected grade.");
        DnsVariantButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        GradeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(lab.Exercise!=DnsOutage.Alternate || path!=null || BriefText!=DnsOutage.Brief ||
           !GradeOutput.Text.StartsWith("2 / 4 objectives met",StringComparison.Ordinal))
            throw new InvalidOperationException("DNS replay did not open the alternate starter with the same ticket and grade.");
        var documentation=new StudyWindow(StudySection.Documentation);
        try { documentation.Smoke("CIDR default gateway","IPv4 subnets and CIDR",true); }
        finally { documentation.Close(); }
        var tutorials=new StudyWindow(StudySection.Tutorials);
        try
        {
            tutorials.Smoke("save reopen","Save a lab and reopen it",false);
            tutorials.Smoke("OSPF NAT tracert","Small-office routing: repair a link and verify static NAT",false);
        }
        finally { tutorials.Close(); }
        if(UserGuideMenuItem.Parent!=HelpMenu || HelpMenu.Items.IndexOf(UserGuideMenuItem)<0)
            throw new InvalidOperationException("Help → User Guide is missing.");
        var guide=new UserGuideWindow();
        try { guide.Smoke(); }
        finally { guide.Close(); }
        var ticketLab=Exercises.Create(Exercises.ServiceDesk);
        var tickets=new TicketWindow(ticketLab);
        try { tickets.Smoke(); }
        finally { tickets.Close(); }
        if(ticketLab.Tickets is not {Count:2}||Persistence.Decode(Persistence.Encode(ticketLab)).Tickets is not {Count:2})
            throw new InvalidOperationException("Tickets did not save with the lab.");
        SmokeTour();
        SmokeStartHere();
    }
    void SmokeBuildIdentity()
    {
        const string commit="0123456789abcdef0123456789abcdef01234567";
        if(!HelpMenu.Items.Contains(AboutMenuItem) ||
           !ProjectLabel.Text.Contains($"   •   v{BuildIdentity.ProductVersion}",StringComparison.Ordinal) ||
           ReadBuildIdentity("1.2.3-beta.1+"+commit)!=("1.2.3-beta.1",commit) ||
           ReadBuildIdentity("1.2.3+preview.local."+commit)!=("1.2.3+preview.local",commit) ||
           ReadBuildIdentity("1.2.3")!=("1.2.3",null) ||
           ReadBuildIdentity("1.2.3+local")!=("1.2.3+local",null) ||
           ReadBuildIdentity(null)!=("Unknown",null))
            throw new InvalidOperationException("Help → About or its build identity is incorrect.");
    }

    (GridLength Canvas,GridLength Workbench)? regularWorkspaceRows;

    void WorkspaceSizeChanged(object sender,SizeChangedEventArgs e)
    {
        // Keep room for the canvas beneath the wrapped toolbar on a short display.
        // The workbench tabs and their scroll areas remain usable, and taller
        // windows regain the learner's previous splitter allocation.
        if(WorkbenchRow is null || CanvasRow is null || !e.HeightChanged) return;
        if(e.NewSize.Height<500)
        {
            if(regularWorkspaceRows.HasValue) return;
            regularWorkspaceRows=(CanvasRow.Height,WorkbenchRow.Height);
            CanvasRow.Height=new GridLength(1,GridUnitType.Star);
            WorkbenchRow.MinHeight=86;
            WorkbenchRow.Height=new GridLength(0.26,GridUnitType.Star);
        }
        else if(regularWorkspaceRows is { } previous)
        {
            CanvasRow.Height=previous.Canvas;
            WorkbenchRow.MinHeight=120;
            WorkbenchRow.Height=previous.Workbench;
            regularWorkspaceRows=null;
        }
    }

    void SmokeNarrowCanvasToolbar()
    {
        var saved=(Width,Height,MinWidth,MinHeight,WindowState);
        try
        {
            WindowState=WindowState.Normal;
            MinWidth=Math.Min(MinWidth,730);
            Width=730;
            MinHeight=Math.Min(MinHeight,470);
            Height=470;
            UpdateLayout();
            if(Viewport.ActualHeight<100)
                throw new InvalidOperationException($"Canvas viewport is only {Viewport.ActualHeight:0} DIP on a short window.");

            var hostBounds=new Rect(0,0,CanvasHost.ActualWidth,CanvasHost.ActualHeight);
            var buttons=new[]{SelectToolButton,CableModeButton,DeleteButton,AddressPlanButton,TraceButton};
            foreach(var button in buttons)
            {
                var bounds=button.TransformToAncestor(CanvasHost).TransformBounds(new Rect(button.RenderSize));
                if(bounds.IsEmpty||bounds.Width<=0||bounds.Height<=0||
                   bounds.Left<-0.5||bounds.Top<-0.5||bounds.Right>hostBounds.Right+0.5||
                   bounds.Bottom>hostBounds.Bottom+0.5||bounds.Bottom>Viewport.TranslatePoint(new Point(),CanvasHost).Y+0.5)
                    throw new InvalidOperationException($"Canvas toolbar clipped {button.Name} at a narrow width: {bounds} in {hostBounds}.");
            }
            if(TraceButton.TranslatePoint(new Point(),CanvasToolbar).Y<=SelectToolButton.TranslatePoint(new Point(),CanvasToolbar).Y)
                throw new InvalidOperationException("The canvas toolbar did not wrap at a narrow width.");

            // The VM’s short 150% desktop was wider than the four-row toolbar stress case above.
            Width=850;
            UpdateLayout();
            if(Viewport.ActualHeight<128)
                throw new InvalidOperationException($"Canvas viewport is only {Viewport.ActualHeight:0} DIP at the wider short layout.");
        }
        finally
        {
            Width=saved.Width;Height=saved.Height;MinWidth=saved.MinWidth;MinHeight=saved.MinHeight;WindowState=saved.WindowState;
            UpdateLayout();
        }
    }
    void SmokeStartHere()
    {
        if(GradeButton.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("Grade is not visible above the canvas.");
        if(!CanvasToolbar.IsAncestorOf(AddressPlanButton)||AddressPlanButton.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("Address Plan is not on the canvas toolbar.");
        SmokeNarrowCanvasToolbar();
        if(Board.ContextMenu?.Items.OfType<MenuItem>().Any(i=>i.Header is string header&&header.Contains("Address Plan",StringComparison.Ordinal))!=true)
            throw new InvalidOperationException("Address Plan is not on the canvas menu.");
        if(!HelpMenu.Items.Contains(StartHereMenuItem)||!DevicesPanelRail.IsAncestorOf(StartHereButton))
            throw new InvalidOperationException("Start Here is missing from Help or the Devices rail.");
        savedRevision=lab.Revision;
        confirmDiscard=()=>throw new InvalidOperationException("Start Here asked to discard a saved lab.");
        try
        {
            StartHereMenuItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }
        finally{confirmDiscard=null;}
        if(lab.Exercise!=StartHere.LabId||lab.Name!="First Steps"||lab.Devices.Count!=2||lab.Find("PC01") is null||lab.Find("SW01") is null)
            throw new InvalidOperationException("Help → Start Here did not open a fresh First Steps lab.");
        var kept=lab;
        lab.Touch();
        int asks=0;
        confirmDiscard=()=>{asks++;return false;};
        try
        {
            StartHereMenuItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            FirstStepsLabItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            StartHereButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        finally{confirmDiscard=null;}
        if(asks!=3||!ReferenceEquals(lab,kept))
            throw new InvalidOperationException("Choosing No did not keep the unsaved lab for every Start Here entry.");
        savedRevision=lab.Revision;
        SetRail(false);
        if(StartHereButton.Visibility!=Visibility.Visible||!StartHereButton.IsEnabled||StartHereLabel.Text!=StartHere.CollapsedLabel
           ||StartHereButton.ToolTip as string!=StartHere.Label)
            throw new InvalidOperationException("The collapsed Devices rail did not keep a readable Start Here button.");
        StartHereButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(ReferenceEquals(lab,kept)||lab.Exercise!=StartHere.LabId||lab.Revision!=savedRevision)
            throw new InvalidOperationException("The Devices rail Start Here button did not open First Steps.");
        SetRail(true);
    }

    void SmokeAddressPlan()
    {
        var revision=lab.Revision;
        var expected=AddressPlan.Build(lab);
        if(expected.Subnets.Count==0)
            throw new InvalidOperationException("Address Plan smoke requires a configured IPv4 lab.");

        bool inspected=false;
        Exception? failure=null;
        var inspect=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
            var window=OwnedWindows.OfType<AddressPlanWindow>().SingleOrDefault(w=>w.IsVisible);
            if(window is null)return;
            try
            {
                if(window.FindName("SubnetList") is not ListBox list || list.Items.Count!=expected.Subnets.Count ||
                   list.Items[0] is not PlannedSubnet subnet || subnet.Network!=expected.Subnets[0].Network)
                    throw new InvalidOperationException("Address Plan did not display the lab's IPv4 subnets.");
                inspected=true;
            }
            catch(Exception ex){failure=ex;}
            finally{window.Close();}
        }));
        AddressPlanButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!AddressPlanOpen||InspectorPanel.Visibility==Visibility.Visible||DrawerSubnetList.Items.Count!=expected.Subnets.Count||
           DrawerSubnetList.Items[0] is not PlannedSubnet docked||docked.Network!=expected.Subnets[0].Network)
            throw new InvalidOperationException("The Address Plan drawer did not open over the Inspector with the lab's subnets.");
        DrawerSubnetList.SelectedIndex=0;
        if(planHighlight.Count!=expected.Subnets[0].DeviceIds.Count)
            throw new InvalidOperationException("Selecting a subnet did not highlight its devices.");
        PopOutAddressPlanButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(AddressPlanOpen||InspectorPanel.Visibility!=Visibility.Visible||planHighlight.Count!=0)
            throw new InvalidOperationException("Pop out did not close the Address Plan drawer.");
        if(!inspected)
        {
            inspect.Abort();
            throw new InvalidOperationException("Address Plan did not pass its window launch smoke.",failure);
        }
        if(lab.Revision!=revision)
            throw new InvalidOperationException("Opening Address Plan changed the lab.");
    }

    void SmokeSalesDriveLab()
    {
        savedRevision=lab.Revision;
        SalesDriveLabItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        GradeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(lab.Exercise!=SalesDriveLab.Id || !GradeOutput.Text.StartsWith("0 / 5 objectives met",StringComparison.Ordinal))
            throw new InvalidOperationException("The mapped drive exercise did not load a clean starter.");
        void Inspect<T>(string target,string label,Action<T> check) where T:Window
        {
            device=lab.Find(target);
            Draw();
            var open=ConfigPane.Children.OfType<Button>().Single(b=>Equals(b.Content,label));
            bool inspected=false;
            Exception? failure=null;
            var inspect=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
                var window=OwnedWindows.OfType<T>().SingleOrDefault();
                if(window is null)return;
                try{check(window);inspected=true;}
                catch(Exception ex){failure=ex;}
                finally{window.Close();}
            }));
            open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(!inspected)
            {
                inspect.Abort();
                throw new InvalidOperationException($"{target} did not pass the Sales drive workspace smoke.",failure);
            }
        }
        Inspect<ServerWindow>("SRV01","Open server workspace",w=>w.SmokeSalesShare());
        Inspect<PcWindow>("PC01","Open PC desktop",w=>w.SmokeSalesDrive());
        GradeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!GradeOutput.Text.StartsWith("5 / 5 objectives met",StringComparison.Ordinal))
            throw new InvalidOperationException("The completed Sales mapped drive exercise did not earn all five checks.");
    }

    void SmokeFirewallWorkspace()
    {
        Replace(Exercises.Create(Exercises.ServiceDesk),null);
        var firewall=lab.Find("FW01")!;
        device=firewall;
        Draw();
        var open=ConfigPane.Children.OfType<Button>().Single(b=>Equals(b.Content,"Open firewall workspace"));
        if(!HasWorkspace(firewall))throw new InvalidOperationException("Firewall card cannot open a workspace.");
        bool inspected=false;
        Exception? failure=null;
        var inspect=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
            var workspace=OwnedWindows.OfType<FirewallWindow>().SingleOrDefault();
            if(workspace is null)return;
            try{workspace.Smoke();inspected=true;}
            catch(Exception ex){failure=ex;}
            finally{workspace.Close();}
        }));
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!inspected)
        {
            inspect.Abort();
            throw new InvalidOperationException("Firewall workspace did not pass the inspector launch smoke.",failure);
        }
    }

    void SmokeServerWorkspace()
    {
        var project=new LabState();
        var server=project.Add(DeviceKind.Server,100,100);
        server.Network.IPv4="10.77.30.10";
        Replace(project,null);
        device=server;
        Draw();
        var open=ConfigPane.Children.OfType<Button>().Single(b=>Equals(b.Content,"Open server workspace"));
        if(!HasWorkspace(server))throw new InvalidOperationException("Server card is not enabled for workspace double-click.");
        bool inspected=false;
        Exception? failure=null;
        var inspect=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
            var workspace=OwnedWindows.OfType<ServerWindow>().SingleOrDefault();
            if(workspace is null)return;
            try{workspace.Smoke();workspace.SmokeManagementLinks();inspected=true;}
            catch(Exception ex){failure=ex;}
            finally{workspace.Close();}
        }));
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!inspected)
        {
            inspect.Abort();
            throw new InvalidOperationException("Server workspace did not pass the inspector launch smoke.",failure);
        }
        if(server.Server.Scope is null || !server.Server.Records.Any(r=>r.Name=="workspace.corp.test"))
            throw new InvalidOperationException("Server workspace did not update the same lab as the inspector.");
    }

    void SmokeServerWrongPassword()
    {
        var project=new LabState();
        var dc=project.Add(DeviceKind.Server,100,100);dc.Network.IPv4="10.77.30.10";
        var svc=new WindowsServices(project);
        svc.CreateDomain(dc,"corp.test");
        svc.AddUser(dc,"admin1","Users","Admin-123!");
        svc.SignInConsole(dc,@"CORP\admin1","Admin-123!");
        var desktop=new ServerWindow(project,dc);
        try { desktop.SmokeWrongPasswordKeepsSession(@"CORP\admin1"); }
        finally { desktop.Close(); }
    }
    void SmokeServerElevation()
    {
        var project=new LabState();
        var dc=project.Add(DeviceKind.Server,100,100);dc.Network.IPv4="10.77.30.10";
        var svc=new WindowsServices(project);
        svc.CreateDomain(dc,"corp.test");
        svc.AddUser(dc,"admin1","Users","Admin-123!");
        svc.AddUser(dc,"std1","Users","Standard-1!");
        svc.AddGroup(dc,WindowsRights.DomainAdmins);
        svc.AddMember(dc,WindowsRights.DomainAdmins,"admin1");
        var desktop=new ServerWindow(project,dc);
        try { desktop.SmokeElevationPerSession(@"CORP\admin1","Admin-123!",@"CORP\std1","Standard-1!"); }
        finally { desktop.Close(); }
    }
    void SmokeSwitchWorkspace()
    {
        var project=new LabState();
        var sw=project.Add(DeviceKind.Switch,200,100);
        var a=project.Add(DeviceKind.Computer,100,200);a.Network.IPv4="10.77.40.10";
        var b=project.Add(DeviceKind.Computer,300,200);b.Network.IPv4="10.77.40.11";
        var uplink=project.Add(DeviceKind.Switch,200,0);
        project.Connect(a,sw).At(sw.Id).AccessVlan=10;
        project.Connect(b,sw).At(sw.Id).AccessVlan=10;
        project.Connect(sw,uplink).At(sw.Id).TaggedVlans=[10,20];
        Replace(project,null);
        device=sw;
        Draw();
        var open=ConfigPane.Children.OfType<Button>().Single(x=>Equals(x.Content,"Open switch workspace"));
        if(!HasWorkspace(sw))throw new InvalidOperationException("Switch card is not enabled for workspace double-click.");
        var engine=new NetworkEngine(project);
        if(!engine.Send(a,b.Network.IPv4).Success)throw new InvalidOperationException("Switch smoke lab did not start connected.");
        bool inspected=false;
        Exception? failure=null;
        var inspect=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
            var workspace=OwnedWindows.OfType<SwitchWindow>().SingleOrDefault();
            if(workspace is null)return;
            try{workspace.Smoke();inspected=true;}
            catch(Exception ex){failure=ex;}
            finally{workspace.Close();}
        }));
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!inspected)
        {
            inspect.Abort();
            throw new InvalidOperationException("Switch workspace did not pass the inspector launch smoke.",failure);
        }
        // The workspace shut Gi1/0/2 down, so the shared simulator must now fail until the port is re-enabled.
        if(engine.Send(a,b.Network.IPv4).Success)throw new InvalidOperationException("Switch workspace did not change the same lab the simulator uses.");
        project.Links.Single(l=>l.Has(b.Id)).At(sw.Id).Enabled=true;
        if(!engine.Send(a,b.Network.IPv4).Success)throw new InvalidOperationException("Switch workspace left the access VLAN changed after the CLI restored it.");
    }

    void SmokeDnsRights()
    {
        var rights=new LabState();
        var dc=rights.Add(DeviceKind.Server,0,0);dc.Network.IPv4="10.1.0.10";
        var pc=rights.Add(DeviceKind.Computer,80,0);pc.Network.IPv4="10.1.0.20";pc.Network.Dns="";
        var svc=new WindowsServices(rights);
        svc.CreateDomain(dc,"corp.test");
        svc.AddUser(dc,"admin1","Users","Admin-123!");svc.AddUser(dc,"dns1","Users","Dnsadm-1!");svc.AddUser(dc,"std1","Users","Standard-1!");
        svc.AddGroup(dc,WindowsRights.DomainAdmins);svc.AddGroup(dc,WindowsRights.DnsAdmins);
        svc.AddMember(dc,WindowsRights.DomainAdmins,"admin1");svc.AddMember(dc,WindowsRights.DnsAdmins,"dns1");
        pc.Domain="corp.test";
        var desktop=new PcWindow(rights,pc);
        try { desktop.SmokeDnsRights("admin1","std1","dns1",dc.Network.IPv4); }
        finally { desktop.Close(); }
    }
    void SmokeServiceDeskLab()
    {
        static void Click(Control control)=>control.RaiseEvent(new RoutedEventArgs(control is MenuItem?MenuItem.ClickEvent:Button.ClickEvent));
        void ExpectGrade(int count)
        {
            Click(GradeButton);
            if(Workbench.SelectedItem!=LabTab || !GradeOutput.Text.StartsWith($"{count} / 6 objectives met\n",StringComparison.Ordinal))
                throw new InvalidOperationException($"Services lab expected {count} / 6, got: {GradeOutput.Text}");
        }
        Click(ServicesLabItem);
        if(lab.Exercise!=Exercises.ServiceDesk || Workbench.SelectedItem!=LabTab ||
           !BriefText.StartsWith("SERVICES 01",StringComparison.Ordinal) || cards.Count!=5 || lines.Count!=4)
            throw new InvalidOperationException("Services toolbar button did not render the expected lab.");
        ExpectGrade(1);
        // Load known-good changes, leave the actual email delivery to the desktop UI.
        var solved=Exercises.Create(Exercises.ServiceDesk,true);
        solved.Find("SRV01")!.Server.Mail!.Mailboxes.Single(b=>b.User=="bob").Inbox.Clear();
        Replace(solved,null);
        ExpectGrade(5);
        var alice=new PcWindow(lab,lab.Find("PC01")!);
        var bob=new PcWindow(lab,lab.Find("PC02")!);
        try{alice.SmokeMail(bob,Exercises.ServiceDeskHost,Exercises.ServiceDeskMailSubject);}
        finally{bob.Close();alice.Close();}
        ExpectGrade(6);
    }

    void SmokeConnectivityLab()
    {
        static void Click(Control control) => control.RaiseEvent(new RoutedEventArgs(control is MenuItem?MenuItem.ClickEvent:Button.ClickEvent));
        void ExpectGrade(int passed)
        {
            Click(GradeButton);
            if (Workbench.SelectedItem != LabTab ||
                !GradeOutput.Text.StartsWith($"{passed} / 3 objectives met\n",StringComparison.Ordinal))
                throw new InvalidOperationException($"DNS/DHCP lab expected {passed} / 3, got: {GradeOutput.Text}");
        }
        void Command(string target,string command,string expectedOutput)
        {
            device = lab.Find(target) ?? throw new InvalidOperationException($"DNS/DHCP lab is missing {target}.");
            link = null;
            Draw();
            Workbench.SelectedItem = ConsoleTab;
            CommandInput.Text = command;
            Click(RunCommandButton);
            if (!Status.Text.TrimEnd().Equals(expectedOutput,StringComparison.Ordinal))
                throw new InvalidOperationException($"DNS/DHCP lab command did not return {expectedOutput}: {Status.Text}");
        }

        Click(ConnectivityLabItem);
        if (lab.Exercise != Exercises.ClientConnectivity || Workbench.SelectedItem != LabTab ||
            !BriefText.StartsWith("CONNECTIVITY 01",StringComparison.Ordinal) || cards.Count != 4 || lines.Count != 3)
            throw new InvalidOperationException("The DNS/DHCP toolbar button did not open and render the expected lab.");

        ExpectGrade(0);
        Command("PC01","ipconfig /renew","DHCP lease: 10.77.30.100");
        ExpectGrade(2);
        Command("SRV01","dhcp scope 10.77.30.100 10.77.30.119 24 - 10.77.30.10","DHCP scope enabled.");
        ExpectGrade(1);
        Command("PC01","ipconfig /renew","DHCP lease: 10.77.30.100");
        Command("PC01","nslookup print.corp.test","print.corp.test → 10.77.30.20");
        ExpectGrade(3);
    }

    void SmokeTransportOsiLab()
    {
        TransportOsiLabItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        GradeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(lab.Exercise!=TransportOsiLab.Id || cards.Count!=4 || lines.Count!=3 ||
           !GradeOutput.Text.StartsWith("2 / 4 objectives met",StringComparison.Ordinal))
            throw new InvalidOperationException("Transport & OSI did not open with the expected starter grade.");

        string Probe(string target,string line)
        {
            device=lab.Find(target) ?? throw new InvalidOperationException($"Missing device: {target}.");
            link=null;
            Draw();
            Workbench.SelectedItem=ConsoleTab;
            ConsoleOutput.Clear();
            CommandInput.Text=line;
            RunCommandButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return ConsoleOutput.Text;
        }
        void Expect(string output,string expected)
        {
            if(!output.Contains(expected,StringComparison.Ordinal))
                throw new InvalidOperationException($"Transport & OSI console did not show '{expected}': {output}");
        }
        var server=TransportOsiLab.ServerIp;
        Expect(Probe("PC01",$"TNC {server} -port 53 -udp"),"PASS  [Delivered]");
        Expect(Probe("PC01",$"TNC {server} -port 80"),"FAIL  [TimedOut]");
        var layers=Probe("PC01",$"OSI {server} tcp 80");
        Expect(layers,"L4 Transport");
        Expect(layers,"Not independently modeled by this diagnostic.");
        Expect(Probe("SRV01","NETSTAT -ANO"),":53");
        var router=new RouterConsole(lab,lab.Find("RTR01")!);
        foreach(var line in new[]{"enable","configure terminal","ip access-list extended LAN_IN",
            $"permit tcp 10.77.50.0 0.0.0.255 host {server} eq www",
            $"permit tcp 10.77.50.0 0.0.0.255 host {server} eq smtp","end"})
        {
            var result=router.Execute(line);
            if(!result.Succeeded)throw new InvalidOperationException($"Transport & OSI router command '{line}' failed: {result.Text}");
        }
        Expect(Probe("PC01",$"TNC {server} -port 80"),"PASS  [Established]");
        Expect(Probe("PC01",$"TNC {server} -port 25"),"FAIL  [Refused]");
    }

    void SmokeGeneratePracticeCopy()
    {
        // Dialog smoke: focus, contrast, invalid seed refusal, valid seed parsing.
        var dialog=new PracticeCopyWindow{Owner=this};
        try
        {
            SmokeWorkspaceContrast(dialog);
            dialog.Smoke();
        }
        finally { if(dialog.IsLoaded)dialog.Close(); }

        // Incompatible topologies give clear messages and leave the current lab untouched.
        var incompatible=new LabState{Name="Incompatible domain lab"};
        var dc=incompatible.Add(DeviceKind.Server,80,80);dc.Network.IPv4="10.40.0.10";
        var pc=incompatible.Add(DeviceKind.Computer,260,80);pc.Network.IPv4="10.40.0.20";
        var svc=new WindowsServices(incompatible);
        svc.CreateDomain(dc,"corp.test");
        dc.Server.Directory!.Computers.Add(new DirectoryComputer(pc.Id,pc.Name,"Computers"));
        pc.Domain="corp.test";
        LabBuilder.Apply(incompatible,new CustomLab("Domain only","Verify membership.",[new(GoalKind.DomainMembership,pc.Id,dc.Id)],[]));
        Replace(incompatible,null);
        if(SeededFaults.CompatibilityProblem(lab)!="No fault template fits this topology and its goals.")
            throw new InvalidOperationException("Incompatible healthy topology did not return a clear message.");

        // Build a healthy Lab Builder lab, save it to disk, and open it with path != null.
        var sourceLab=new LabState{Name="Practice source"};
        var a=sourceLab.Add(DeviceKind.Computer,60,120);a.Network=new(){IPv4="10.55.1.10",Prefix4=24,Gateway4="10.55.1.1"};
        var r=sourceLab.Add(DeviceKind.Router,220,120);
        var b=sourceLab.Add(DeviceKind.Server,380,120);b.Network=new(){IPv4="10.55.2.10",Prefix4=24,Gateway4="10.55.2.1"};
        sourceLab.Connect(a,r).At(r.Id).Network=new(){IPv4="10.55.1.1",Prefix4=24};
        sourceLab.Connect(r,b).At(r.Id).Network=new(){IPv4="10.55.2.1",Prefix4=24};
        LabBuilder.Apply(sourceLab,new CustomLab("Branch link","Keep PC01 reaching SRV01.",[new(GoalKind.ReachIPv4,a.Id,b.Id)],["Author hint that must never appear."]));

        var tempFile=System.IO.Path.Combine(System.IO.Path.GetTempPath(),$"eits-practice-source-{Guid.NewGuid():N}.eits.json");
        var copyFile=System.IO.Path.Combine(System.IO.Path.GetTempPath(),$"eits-practice-learner-{Guid.NewGuid():N}.eits.json");
        try
        {
            Persistence.Write(tempFile,sourceLab);
            var originalBytes=System.IO.File.ReadAllBytes(tempFile);
            Replace(Persistence.Read(tempFile),tempFile);

            // Generate in No Hints mode: opens a fresh unsaved copy, leaves source file untouched, hides fix and hints.
            var first=OpenGeneratedPracticeCopy("5",allowGuidedHints:false)
                ?? throw new InvalidOperationException("Generate Practice Copy returned null unexpectedly.");
            if(path is not null)
                throw new InvalidOperationException("Generated practice copy kept the original file path instead of opening unsaved.");
            if(!System.IO.File.ReadAllBytes(tempFile).SequenceEqual(originalBytes))
                throw new InvalidOperationException("Generate Practice Copy modified the original saved file.");
            if(Workbench.SelectedItem!=LabTab || HintMode.SelectedIndex!=0 || HintMode.IsEnabled || RevealHint.Visibility!=Visibility.Collapsed)
                throw new InvalidOperationException("No Hints practice copy did not stay in No Hints mode.");
            if(!BriefText.Contains("Generated ticket.",StringComparison.Ordinal) ||
               BriefText.Contains(first.Key.Summary,StringComparison.Ordinal) ||
               BriefText.Contains(first.Key.Repair,StringComparison.Ordinal) ||
               BriefText.Contains(first.Key.Template,StringComparison.Ordinal) ||
               BriefText.Contains("Author hint",StringComparison.Ordinal) ||
               Status.Text.Contains(first.Key.Repair,StringComparison.Ordinal))
                throw new InvalidOperationException("Generated practice copy leaked fix details in No Hints mode.");
            if(Exercises.Grade(lab).All(g=>g.Pass))
                throw new InvalidOperationException("Generated practice copy did not start with a failing goal.");

            bool refused=false;
            try { PersistLab(tempFile); }
            catch(InvalidOperationException ex) when(ex.Message==PracticeSaveExists) { refused=true; }
            if(!refused || path is not null || !System.IO.File.ReadAllBytes(tempFile).SequenceEqual(originalBytes))
                throw new InvalidOperationException("The first practice save did not protect the original file.");
            PersistLab(copyFile);
            if(path!=copyFile || Exercises.Grade(Persistence.Read(copyFile)).All(g=>g.Pass))
                throw new InvalidOperationException("The first practice save did not create a separate broken lab.");

            // Repairing the generated fault restores all goals.
            SeededFaults.Repair(lab,first.Key);
            if(!Exercises.Grade(lab).All(g=>g.Pass))
                throw new InvalidOperationException("Generated practice copy was not repairable with its key.");
            PersistLab(copyFile);
            if(!Exercises.Grade(Persistence.Read(copyFile)).All(g=>g.Pass))
                throw new InvalidOperationException("Resaving the new practice file did not save the repair.");

            // Reopen the untouched source file and verify the same seed reproduces the same fault cleanly.
            Replace(Persistence.Read(tempFile),tempFile);
            var second=OpenGeneratedPracticeCopy("5",allowGuidedHints:true)
                ?? throw new InvalidOperationException("Second Generate Practice Copy returned null.");
            if(first.Key!=second.Key || HintMode.SelectedIndex!=0 || !HintMode.IsEnabled || RevealHint.Visibility!=Visibility.Collapsed)
                throw new InvalidOperationException("Same seed did not reproduce the same fault or failed to open in No Hints first.");
            if(!System.IO.File.ReadAllBytes(tempFile).SequenceEqual(originalBytes))
                throw new InvalidOperationException("Second Generate Practice Copy modified the original saved file.");
        }
        finally
        {
            if(System.IO.File.Exists(tempFile))System.IO.File.Delete(tempFile);
            if(System.IO.File.Exists(copyFile))System.IO.File.Delete(copyFile);
        }
    }
}
