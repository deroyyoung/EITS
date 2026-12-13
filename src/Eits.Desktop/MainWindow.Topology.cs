using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Eits.Core;

namespace Eits.Desktop;

// Topology screen redesign (mockups A01/A02/A04): menu bar, collapsible Devices rail, canvas-only shortcuts,
// Address Plan drawer and the centered grade result. UNTESTED ON WINDOWS.
public partial class MainWindow
{
    readonly List<TextBlock> paletteLabels=[];
    readonly List<Button> paletteChips=[];
    readonly HashSet<Guid> planHighlight=[];
    bool railExpanded=true;
    double sideWidthBeforeDrawer=315;
    const double RailWide=160, RailNarrow=48, DrawerWidth=440;

    // ---- Window-wide shortcuts (menus) ----
    void RegisterShortcuts()
    {
        void Bind(Action action,params (Key Key,ModifierKeys Mods)[] gestures)
        {
            var command=new RoutedCommand();
            CommandBindings.Add(new CommandBinding(command,(_,e)=>{action();e.Handled=true;}));
            foreach(var (key,mods) in gestures)InputBindings.Add(new KeyBinding(command,key,mods));
        }
        Bind(()=>NewClick(this,new RoutedEventArgs()),(Key.N,ModifierKeys.Control));
        Bind(()=>OpenClick(this,new RoutedEventArgs()),(Key.O,ModifierKeys.Control));
        Bind(()=>SaveClick(this,new RoutedEventArgs()),(Key.S,ModifierKeys.Control));
        Bind(()=>GradeClick(this,new RoutedEventArgs()),(Key.G,ModifierKeys.Control));
        Bind(()=>SetRail(!railExpanded),(Key.B,ModifierKeys.Control));
        Bind(()=>SetZoom(Zoom.ScaleX+0.125),(Key.OemPlus,ModifierKeys.Control),(Key.Add,ModifierKeys.Control));
        Bind(()=>SetZoom(Zoom.ScaleX-0.125),(Key.OemMinus,ModifierKeys.Control),(Key.Subtract,ModifierKeys.Control));
        Bind(()=>SetZoom(1),(Key.D0,ModifierKeys.Control),(Key.NumPad0,ModifierKeys.Control));
        Bind(()=>OpenStudy(StudySection.Documentation),(Key.F1,ModifierKeys.None));
    }
    void ExitClick(object sender,RoutedEventArgs e)=>Close();
    void ShortcutsClick(object sender,RoutedEventArgs e)=>
        MessageBox.Show(this,CanvasShortcuts.Summary,"Keyboard shortcuts",MessageBoxButton.OK,MessageBoxImage.Information);

    // ---- Devices rail (left) ----
    void RailToggleClick(object sender,RoutedEventArgs e)=>SetRail(!railExpanded);
    void SetRail(bool expanded)
    {
        railExpanded=expanded;
        DevicesPanelRail.Width=expanded?RailWide:RailNarrow;
        DevicesPanelRail.Padding=expanded?new Thickness(8,10,8,10):new Thickness(4,10,4,10);
        RailTitle.Visibility=RailFooter.Visibility=expanded?Visibility.Visible:Visibility.Collapsed;
        foreach(var label in paletteLabels)label.Visibility=expanded?Visibility.Visible:Visibility.Collapsed;
        foreach(var chip in paletteChips)
        {
            chip.HorizontalContentAlignment=expanded?HorizontalAlignment.Stretch:HorizontalAlignment.Center;
            chip.Padding=expanded?new Thickness(12,6,12,6):new Thickness(4,6,4,6);
        }
        StartHereLabel.Text=expanded?StartHere.Label:StartHere.CollapsedLabel;
        StartHereLabel.SetResourceReference(FontSizeProperty,expanded?"Font13":"Font11");
        StartHereButton.ToolTip=StartHere.Label;
        StartHereButton.Padding=expanded?new Thickness(8,6,8,6):new Thickness(2,4,2,4);
        RailToggleButton.Content=expanded?"«":"»";
        RailToggleButton.ToolTip=expanded?"Collapse the Devices rail (Ctrl+B)":"Expand the Devices rail (Ctrl+B)";
        System.Windows.Automation.AutomationProperties.SetName(RailToggleButton,expanded?"Collapse Devices rail":"Expand Devices rail");
        RailMenuItem.IsChecked=expanded;
        Say(expanded?"Devices rail expanded.":"Devices rail collapsed. Hover an icon for its name; Ctrl+B expands it.");
    }

    // ---- Canvas tools and canvas-only shortcuts ----
    void UpdateToolState()
    {
        void Active(Button b,bool on)
        {
            b.Background=on?(System.Windows.Media.Brush)FindResource("ControlSelected"):System.Windows.Media.Brushes.Transparent;
            b.BorderBrush=on?Theme("Accent"):System.Windows.Media.Brushes.Transparent;
        }
        Active(SelectToolButton,!cableMode);
        Active(CableModeButton,cableMode);
        Active(AddressPlanButton,AddressPlanOpen);
    }
    void SelectToolClick(object sender,RoutedEventArgs e)
    {
        if(cableMode){ResetCable();Draw();}
        Say("Select: click a device to inspect it, drag to move it.");
    }
    void TraceClick(object sender,RoutedEventArgs e)
    {
        Workbench.SelectedItem=PacketsTab;
        PacketTarget.Focus();
        Say(device is null?"Select a source device, then enter a destination and Send ping.":$"Trace from {device.Name}: enter a destination and press Enter.");
    }
    void CanvasKeyDown(object sender,KeyEventArgs e)
    {
        var key=e.Key==Key.System?e.SystemKey:e.Key;
        if(HandleCanvasKey(key,Keyboard.Modifiers,Viewport.IsKeyboardFocusWithin))e.Handled=true;
    }
    /// <summary>Runs a canvas shortcut. Returns false (and does nothing) unless the canvas has focus and no modifier is held.</summary>
    bool HandleCanvasKey(Key key,ModifierKeys modifiers,bool canvasFocused)
    {
        switch(CanvasShortcuts.Resolve(key.ToString(),canvasFocused,modifiers!=ModifierKeys.None))
        {
            case CanvasCommand.Select:SelectToolClick(this,new RoutedEventArgs());return true;
            case CanvasCommand.ConnectCable:CableModeClick(this,new RoutedEventArgs());return true;
            case CanvasCommand.AddressPlan:ToggleAddressPlan();return true;
            case CanvasCommand.DeleteSelection:DeleteClick(this,new RoutedEventArgs());return true;
            case CanvasCommand.Cancel:
                if(cableMode){ResetCable();Draw();return true;}
                if(GradeResultCard.Visibility==Visibility.Visible){HideGradeResult();return true;}
                if(AddressPlanOpen){CloseAddressPlan();return true;}
                return false;
            default:return false;
        }
    }
    void BoardContextMenuOpening(object sender,ContextMenuEventArgs e)
    {
        // Right-click menu belongs to empty canvas only, not to devices or cables.
        if(!ReferenceEquals(e.OriginalSource,Board)){e.Handled=true;return;}
        Viewport.Focus();
    }
    void FitClick(object sender,RoutedEventArgs e)
    {
        if(lab.Devices.Count==0){SetZoom(1);Viewport.ScrollToTop();Viewport.ScrollToLeftEnd();return;}
        double left=lab.Devices.Min(d=>d.X)-40, top=lab.Devices.Min(d=>d.Y)-70;
        double right=lab.Devices.Max(d=>d.X)+CardW+40, bottom=lab.Devices.Max(d=>d.Y)+CardH+40;
        double width=Viewport.ViewportWidth>0?Viewport.ViewportWidth:Viewport.ActualWidth;
        double height=Viewport.ViewportHeight>0?Viewport.ViewportHeight:Viewport.ActualHeight;
        if(width<=0||height<=0)return;
        SetZoom(Math.Min(width/(right-left),height/(bottom-top)));
        Viewport.UpdateLayout();
        Viewport.ScrollToHorizontalOffset(Math.Max(0,left*Zoom.ScaleX));
        Viewport.ScrollToVerticalOffset(Math.Max(0,top*Zoom.ScaleY));
    }

    // ---- Address Plan drawer ----
    bool AddressPlanOpen=>AddressPlanDrawer.Visibility==Visibility.Visible;
    void ToggleAddressPlan(){if(AddressPlanOpen)CloseAddressPlan();else OpenAddressPlan();}
    void OpenAddressPlan()
    {
        if(!AddressPlanOpen)
        {
            sideWidthBeforeDrawer=SideColumn.ActualWidth>0?SideColumn.ActualWidth:SideColumn.Width.Value;
            SideColumn.Width=new GridLength(Math.Max(sideWidthBeforeDrawer,DrawerWidth));
        }
        RefreshAddressPlan();
        InspectorPanel.Visibility=Visibility.Collapsed;
        AddressPlanDrawer.Visibility=Visibility.Visible;
        UpdateToolState();
        Say("Address Plan open. Esc or A (on the canvas) closes it; Pop out opens it in its own window.");
    }
    void CloseAddressPlan()
    {
        if(!AddressPlanOpen)return;
        bool drawerHadFocus=AddressPlanDrawer.IsKeyboardFocusWithin;
        AddressPlanDrawer.Visibility=Visibility.Collapsed;
        InspectorPanel.Visibility=Visibility.Visible;
        SideColumn.Width=new GridLength(sideWidthBeforeDrawer);
        DrawerSubnetList.SelectedIndex=-1;
        planHighlight.Clear();SelectionEmphasis();
        UpdateToolState();
        if(drawerHadFocus)Viewport.Focus();
    }
    void RefreshAddressPlan()
    {
        var report=AddressPlan.Build(lab);
        string? selected=(DrawerSubnetList.SelectedItem as PlannedSubnet)?.Network;
        DrawerSubnetList.ItemsSource=report.Subnets;
        DrawerSubnetsTab.Header=$"Subnets ({report.Subnets.Count})";
        DrawerWarningsTab.Header=$"Warnings ({report.Warnings.Count})";
        DrawerWarnings.ItemsSource=report.Warnings.Count==0?new[]{"No potential configuration conflicts found."}:report.Warnings;
        if(selected is not null)DrawerSubnetList.SelectedItem=report.Subnets.FirstOrDefault(s=>s.Network==selected);
    }
    void DrawerSubnetSelected(object sender,SelectionChangedEventArgs e)
    {
        planHighlight.Clear();
        if(DrawerSubnetList.SelectedItem is PlannedSubnet subnet)foreach(var id in subnet.DeviceIds)planHighlight.Add(id);
        if(cards.Count>0)SelectionEmphasis();
    }
    void DrawerKeyDown(object sender,KeyEventArgs e){if(e.Key==Key.Escape){CloseAddressPlan();e.Handled=true;}}
    void CloseAddressPlanClick(object sender,RoutedEventArgs e)=>CloseAddressPlan();
    void PopOutAddressPlanClick(object sender,RoutedEventArgs e)
    {
        CloseAddressPlan();
        new AddressPlanWindow(AddressPlan.Build(lab)){Owner=this}.ShowDialog();
    }

    // ---- Centered grade result ----
    void ShowGradeResult(GradeReport report)
    {
        GradeScore.Text=report.Score;
        GradeHeadline.Text=report.Headline;
        GradeSubtitle.Text=report.HasGrade?$"{lab.Name} · graded {DateTime.Now:t}":"Free build: open a practice lab from the Labs menu.";
        GradeItems.ItemsSource=report.Items;
        GradeRing.Stroke=report.AllPassed?Theme("Accent"):Theme("Stroke");
        GradeResultCard.BorderBrush=report.AllPassed?Theme("Accent"):Theme("Stroke");
        GradeResultCard.Visibility=Visibility.Visible;
        System.Windows.Automation.AutomationProperties.SetName(GradeResultCard,$"Grade result: {report.Headline}, {report.Score}");
        CloseGradeButton.Focus();
    }
    void HideGradeResult()
    {
        bool hadFocus=GradeResultCard.IsKeyboardFocusWithin;
        GradeResultCard.Visibility=Visibility.Collapsed;
        if(hadFocus)Viewport.Focus();
    }
    void CloseGradeClick(object sender,RoutedEventArgs e)=>HideGradeResult();
    void GradeDetailsClick(object sender,RoutedEventArgs e){HideGradeResult();Workbench.SelectedItem=LabTab;}
    void GradeCardKeyDown(object sender,KeyEventArgs e){if(e.Key==Key.Escape){HideGradeResult();e.Handled=true;}}

    // ---- Smoke for this slice (runs inside MainWindow.Smoke) ----
    void SmokeTopologySlice()
    {
        var revision=lab.Revision;
        HideGradeResult();CloseAddressPlan();if(cableMode){ResetCable();Draw();}
        static void Fail(string message)=>throw new InvalidOperationException("Topology redesign: "+message);
        foreach(var item in new MenuItem[]{FileMenu,EditMenu,LabsMenu,ViewMenu,HelpMenu})
            if(!item.HasItems)Fail($"{item.Header} menu is empty.");
        if(LabsMenu.Items.OfType<MenuItem>().Count(i=>i.Name.EndsWith("LabItem",StringComparison.Ordinal)||i==BranchOutageItem)<6)
            Fail("Labs menu is missing practice labs.");
        if(Grid.GetColumn(DevicesPanelRail)!=0||!Palette.IsDescendantOf(DevicesPanelRail))Fail("Devices rail is not on the left.");

        SetRail(false);
        if(DevicesPanelRail.Width!=RailNarrow||paletteLabels.Any(l=>l.Visibility==Visibility.Visible)||RailMenuItem.IsChecked)
            Fail("Devices rail did not collapse to icons.");
        RailToggleButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(DevicesPanelRail.Width!=RailWide||paletteLabels.Any(l=>l.Visibility!=Visibility.Visible)||!RailMenuItem.IsChecked)
            Fail("Devices rail did not expand again.");

        // Shortcuts are inert without canvas focus or with a modifier, so fields and Ctrl+C/Ctrl+A keep working.
        if(HandleCanvasKey(Key.C,ModifierKeys.None,canvasFocused:false)||cableMode)Fail("C fired without canvas focus.");
        if(HandleCanvasKey(Key.A,ModifierKeys.Control,canvasFocused:true)||AddressPlanOpen)Fail("Ctrl+A opened the Address Plan.");
        if(!HandleCanvasKey(Key.C,ModifierKeys.None,canvasFocused:true)||!cableMode||CableModeLabel.Text!="Cancel cable")Fail("C did not start cable mode.");
        if(!HandleCanvasKey(Key.V,ModifierKeys.None,canvasFocused:true)||cableMode)Fail("V did not return to Select.");
        if(!HandleCanvasKey(Key.A,ModifierKeys.None,canvasFocused:true)||!AddressPlanOpen)Fail("A did not open the Address Plan drawer.");
        if(!HandleCanvasKey(Key.Escape,ModifierKeys.None,canvasFocused:true)||AddressPlanOpen)Fail("Esc did not close the Address Plan drawer.");
        AddressPlanMenuItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        if(!AddressPlanOpen)Fail("Labs → Address Plan did not open the drawer.");
        CloseAddressPlanButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(AddressPlanOpen||InspectorPanel.Visibility!=Visibility.Visible)Fail("Closing the drawer did not restore the Inspector.");

        GradeClick(this,new RoutedEventArgs());
        var report=GradeReport.Of(lab);
        if(GradeResultCard.Visibility!=Visibility.Visible||GradeScore.Text!=report.Score||GradeHeadline.Text!=report.Headline||
           GradeItems.Items.Count!=report.Total||GradeOutput.Text!=report.PaneText||Workbench.SelectedItem!=LabTab)
            Fail("Grade did not show the centered result card and the Practice lab text.");
        if(GradeResultCard.HorizontalAlignment!=HorizontalAlignment.Center||GradeResultCard.VerticalAlignment!=VerticalAlignment.Center)
            Fail("Grade result is not centered.");
        if(GradeResultCard.Parent!=RootGrid||Grid.GetRowSpan(GradeResultCard)!=RootGrid.RowDefinitions.Count||!double.IsNaN(GradeResultCard.Width)||GradeResultCard.MaxWidth>420)
            Fail("Grade result is not centered in the main window or cannot shrink to fit.");
        var previousWidth=Width;var previousHeight=Height;
        try
        {
            Width=MinWidth;Height=MinHeight;SetRail(true);OpenAddressPlan();
            GradeClick(this,new RoutedEventArgs());
            UpdateLayout();
            var window=new Rect(0,0,RootGrid.ActualWidth,RootGrid.ActualHeight);
            var card=GradeResultCard.TransformToAncestor(RootGrid).TransformBounds(new Rect(0,0,GradeResultCard.ActualWidth,GradeResultCard.ActualHeight));
            if(GradeResultCard.Visibility!=Visibility.Visible||card.IsEmpty||card.Left<-0.5||card.Top<-0.5||card.Right>window.Right+0.5||card.Bottom>window.Bottom+0.5)
                Fail($"Grade card is clipped with the Address Plan drawer open at minimum size: {card} in {window}.");
        }
        finally
        {
            Width=previousWidth;Height=previousHeight;
            CloseAddressPlan();
            UpdateLayout();
        }
        Replace(lab,path);
        if(GradeResultCard.Visibility==Visibility.Visible)Fail("Grade result stayed visible after the lab was replaced.");
        GradeMenuItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        if(!HandleCanvasKey(Key.Escape,ModifierKeys.None,canvasFocused:true)||GradeResultCard.Visibility==Visibility.Visible)
            Fail("Esc did not dismiss the grade result.");
        GradeMenuItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        CloseGradeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(GradeResultCard.Visibility==Visibility.Visible)Fail("Close did not dismiss the grade result.");
        FitClick(this,new RoutedEventArgs());
        SetZoom(1);
        if(lab.Revision!=revision)Fail("Menus, rail, drawer, grade card or Fit changed the lab.");
    }
}
