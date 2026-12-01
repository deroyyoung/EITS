using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Eits.Core;

namespace Eits.Desktop;

/// <summary>Lab-local help desk queue. Edits the lab's ticket list only; nothing is sent anywhere.</summary>
public partial class TicketWindow : Window
{
    readonly TicketDesk desk;
    int? shownTicket;
    bool rebinding;

    public TicketWindow(LabState lab)
    {
        desk=new(lab);
        InitializeComponent();
        NewPriority.ItemsSource=Priority.ItemsSource=Enum.GetValues<TicketPriority>();
        NewPriority.SelectedItem=TicketPriority.Medium;
        Refresh(null);
    }

    LabTicket? Selected => TicketList.SelectedItem as LabTicket;

    void Refresh(int? select)
    {
        var keep=select??Selected?.Number;
        var queue=desk.Queue.OrderBy(t=>t.IsOpen?0:1).ThenByDescending(t=>t.Priority).ThenBy(t=>t.Number).ToArray();
        rebinding=true; // rebinding clears the selection; don't treat that as the user leaving the ticket
        try
        {
            TicketList.ItemsSource=null;
            TicketList.ItemsSource=queue;
            TicketList.SelectedItem=queue.FirstOrDefault(t=>t.Number==keep)??queue.FirstOrDefault();
        }
        finally { rebinding=false; }
        var open=queue.Count(t=>t.IsOpen);
        QueueStatus.Text=$"{queue.Length} ticket(s) • {open} open • saved with this lab • no real accounts or notifications";
        ShowSelected();
    }

    void TicketChanged(object sender,SelectionChangedEventArgs e){ if(!rebinding)ShowSelected(); }

    void ShowSelected()
    {
        var t=Selected;
        TicketEditor.Visibility=t is null?Visibility.Collapsed:Visibility.Visible;
        // Keep an unsaved resolution draft while the same open ticket stays selected (notes and priority changes refresh the view).
        bool keepDraft=t is {IsOpen:true} && shownTicket==t.Number;
        shownTicket=t?.Number;
        if(t is null)
        {
            TicketHeading.Text="No ticket selected";
            TicketMeta.Text="";
            TicketDescription.Text="Load the sample incident or open a new ticket to start the queue.";
            return;
        }
        TicketHeading.Text=$"#{t.Number}  {t.Title}";
        TicketMeta.Text=$"{LabTicket.Label(t.Status)} • {t.Priority} priority • opened {t.Opened.ToLocalTime().ToString("g",CultureInfo.CurrentCulture)}"+
            (t.Device.Length>0?$" • device {t.Device}":"");
        TicketDescription.Text=t.Description;
        Priority.SelectedItem=t.Priority;
        NotesView.Text=t.Notes.Count==0?"(no notes yet)":string.Join(Environment.NewLine+Environment.NewLine,
            t.Notes.Select(n=>$"{n.Time.ToLocalTime().ToString("g",CultureInfo.CurrentCulture)}  {n.Author}{Environment.NewLine}{n.Text}"));
        if(!keepDraft)ResolutionText.Text=t.Resolution;
        ResolutionText.IsReadOnly=!t.IsOpen;
        StartButton.IsEnabled=t.Status==TicketStatus.New;
        Priority.IsEnabled=PriorityButton.IsEnabled=NoteText.IsEnabled=AddNoteButton.IsEnabled=ResolveButton.IsEnabled=t.IsOpen;
        ReopenButton.IsEnabled=CloseTicketButton.IsEnabled=t.Status==TicketStatus.Resolved;
    }

    void Act(Func<int?> action,string done)
    {
        try { var number=action(); Feedback.Text=done; Refresh(number); }
        catch(InvalidOperationException ex){ Feedback.Text=ex.Message; }
    }
    int Current => Selected?.Number ?? throw new InvalidOperationException("Select a ticket first.");

    void SampleClick(object sender,RoutedEventArgs e)=>Act(()=>desk.OpenSample().Number,"Sample incident opened.");
    void OpenTicketClick(object sender,RoutedEventArgs e)=>Act(()=>
    {
        var t=desk.Open(NewTitle.Text,NewDescription.Text,NewPriority.SelectedItem is TicketPriority p?p:TicketPriority.Medium,NewDevice.Text);
        NewTitle.Clear();NewDevice.Clear();NewDescription.Clear();
        return t.Number;
    },"Ticket opened.");
    void StartClick(object sender,RoutedEventArgs e)=>Act(()=>{var n=Current;desk.Start(n);return n;},"Work started.");
    void PriorityClick(object sender,RoutedEventArgs e)=>Act(()=>
    {
        var n=Current;desk.SetPriority(n,Priority.SelectedItem is TicketPriority p?p:throw new InvalidOperationException("Choose a ticket priority."));
        return n;
    },"Priority updated.");
    void AddNoteClick(object sender,RoutedEventArgs e)=>Act(()=>{var n=Current;desk.AddNote(n,NoteAuthor.Text,NoteText.Text);NoteText.Clear();return n;},"Note added.");
    void ResolveClick(object sender,RoutedEventArgs e)=>Act(()=>{var n=Current;desk.Resolve(n,ResolutionText.Text);return n;},"Ticket resolved.");
    void ReopenClick(object sender,RoutedEventArgs e)=>Act(()=>{var n=Current;desk.Reopen(n,NoteAuthor.Text);return n;},"Ticket reopened.");
    void CloseTicketClick(object sender,RoutedEventArgs e)=>Act(()=>{var n=Current;desk.Close(n);return n;},"Ticket closed.");

    // Inspect resolved template brushes without opening windows or popups during installer smoke.
    void VerifyTicketSurface()
    {
        Readable(Background,TicketHeading.Foreground,"ticket window");
        Readable(TicketSurface.Background,TicketDescription.Foreground,"ticket description");
        Readable(TicketSurface.Background,QueueStatus.Foreground,"queue status");
    }

    static void VerifyPriorityPicker(ComboBox picker,string expected)
    {
        picker.ApplyTemplate();
        if(picker.Template.FindName("PriorityToggle",picker) is not ToggleButton toggle ||
           picker.Template.FindName("SelectionLabel",picker) is not TextBlock selected ||
           picker.Template.FindName("PART_Popup",picker) is not Popup {Child:Border popup} ||
           picker.ItemContainerStyle is not Style optionStyle)
            throw new InvalidOperationException("Ticket priority picker is missing its dark selection or popup template.");
        toggle.ApplyTemplate();
        if(toggle.Template.FindName("SelectionSurface",toggle) is not Border surface)
            throw new InvalidOperationException("Ticket priority picker selection has no surface.");
        selected.GetBindingExpression(TextBlock.TextProperty)?.UpdateTarget();
        if(!selected.Text.Equals(expected,StringComparison.Ordinal))
            throw new InvalidOperationException("Ticket priority picker did not display its selected label.");
        Readable(surface.Background,selected.Foreground,"priority selection");
        if(!Equals(selected.Foreground,picker.FindResource(picker.IsEnabled?"TicketComboText":"TicketComboDisabled")))
            throw new InvalidOperationException("Priority selection did not use the expected enabled or disabled text.");

        var option=new ComboBoxItem {Style=optionStyle,Content=TicketPriority.Critical};
        option.ApplyTemplate();
        if(option.Template.FindName("OptionSurface",option) is not Border optionSurface ||
           option.Template.FindName("OptionLabel",option) is not TextBlock optionLabel)
            throw new InvalidOperationException("Ticket priority option is missing its dark template.");
        optionLabel.GetBindingExpression(TextBlock.TextProperty)?.UpdateTarget();
        if(optionLabel.Text!="Critical")throw new InvalidOperationException("Ticket priority option lost its label.");
        Readable(popup.Background,optionLabel.Foreground,"priority popup");
        Readable(optionSurface.Background,optionLabel.Foreground,"priority option");
        option.IsSelected=true;
        if(!Equals(optionSurface.Background,picker.FindResource("TicketComboSelected")))
            throw new InvalidOperationException("The selected priority option lost its highlight.");
        Readable(optionSurface.Background,optionLabel.Foreground,"selected priority option");
        option.IsEnabled=false;
        if(!Equals(optionLabel.Foreground,picker.FindResource("TicketComboDisabled")))
            throw new InvalidOperationException("The disabled priority option lost its muted text.");
        Readable(optionSurface.Background,optionLabel.Foreground,"disabled selected priority option");
    }

    static void Readable(Brush? background,Brush? foreground,string surface)
    {
        static double Linear(byte v)
        {
            double s=v/255d;
            return s<=0.04045?s/12.92:Math.Pow((s+0.055)/1.055,2.4);
        }
        static double Luminance(Color c)=>0.2126*Linear(c.R)+0.7152*Linear(c.G)+0.0722*Linear(c.B);
        if(background is not SolidColorBrush {Color:{A:255} bg} ||
           foreground is not SolidColorBrush {Color:{A:255} fg} ||
           Luminance(bg)>0.15 || (Luminance(fg)+0.05)/(Luminance(bg)+0.05)<4.5)
            throw new InvalidOperationException($"Unreadable ticket theme on {surface}.");
    }

    // Uses the same WPF button events as the visible window.
    internal void Smoke()
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        VerifyTicketSurface();
        VerifyPriorityPicker(NewPriority,"Medium");
        if(TicketList.Items.Count!=0||TicketEditor.Visibility!=Visibility.Collapsed)
            throw new InvalidOperationException("A new lab did not start with an empty ticket queue.");
        Click(SampleButton);
        if(Selected is not {Number:TicketDesk.FirstNumber,Status:TicketStatus.New,Priority:TicketPriority.High} sample||
           !TicketHeading.Text.Contains(TicketDesk.SampleTitle,StringComparison.Ordinal)||!StartButton.IsEnabled||CloseTicketButton.IsEnabled)
            throw new InvalidOperationException("Ticket window did not open and select the sample incident.");
        VerifyPriorityPicker(Priority,"High");
        NoteText.Text="Checked addressing on the affected PC.";Click(AddNoteButton);
        if(sample.Status!=TicketStatus.InProgress||!NotesView.Text.Contains("Checked addressing on the affected PC.",StringComparison.Ordinal)||NoteText.Text.Length!=0)
            throw new InvalidOperationException("Ticket note did not save and start work.");
        ResolutionText.Text="Draft kept";NoteText.Text="Second check.";Click(AddNoteButton);
        if(ResolutionText.Text!="Draft kept")throw new InvalidOperationException("Adding a note discarded the resolution draft.");
        Priority.SelectedItem=TicketPriority.Critical;Click(PriorityButton);
        if(ResolutionText.Text!="Draft kept")throw new InvalidOperationException("Changing priority discarded the resolution draft.");
        if(sample.Priority!=TicketPriority.Critical||!TicketMeta.Text.Contains("Critical priority",StringComparison.Ordinal))
            throw new InvalidOperationException("Ticket priority did not update.");
        ResolutionText.Text="";Click(ResolveButton);
        if(sample.Status!=TicketStatus.InProgress||!Feedback.Text.StartsWith("Enter a resolution summary",StringComparison.Ordinal))
            throw new InvalidOperationException("Ticket resolved without a summary.");
        ResolutionText.Text="Allowed DNS through the firewall.";Click(ResolveButton);
        if(sample.Status!=TicketStatus.Resolved||!CloseTicketButton.IsEnabled||AddNoteButton.IsEnabled||!ResolutionText.IsReadOnly)
            throw new InvalidOperationException("Ticket did not resolve and lock editing.");
        VerifyPriorityPicker(Priority,"Critical");
        Click(CloseTicketButton);
        if(sample.Status!=TicketStatus.Closed||ReopenButton.IsEnabled||!QueueStatus.Text.StartsWith("1 ticket(s) • 0 open",StringComparison.Ordinal))
            throw new InvalidOperationException("Ticket did not close.");
        NewTitle.Text="Printer offline";NewDescription.Text="The lab printer shows offline.";NewPriority.SelectedItem=TicketPriority.Low;
        Click(OpenTicketButton);
        if(Selected is not {Number:1002,Status:TicketStatus.New,Priority:TicketPriority.Low}||NewTitle.Text.Length!=0||TicketList.Items.Count!=2||
           TicketList.Items[0] is not LabTicket {Number:1002})
            throw new InvalidOperationException("New ticket did not open at the top of the queue.");
    }
}
