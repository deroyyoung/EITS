using System.IO;
using System.Windows;
using System.Windows.Controls;
using Eits.Core;
using Microsoft.Win32;
namespace Eits.Desktop;

public partial class LabBuilderWindow : Window
{
    readonly LabState lab;
    readonly string? sourcePath;
    readonly List<LabGoal> goals;
    record Choice(Guid Id,string Name){public override string ToString()=>Name;}
    public LabBuilderWindow(LabState lab,string? sourcePath)
    {
        this.lab=lab;this.sourcePath=sourcePath;
        goals=lab.CustomExercise?.Goals.ToList()??[];
        InitializeComponent();
        LabTitle.Text=lab.CustomExercise?.Title??lab.Name;
        Ticket.Text=lab.CustomExercise?.Ticket??"";
        Hints.Text=string.Join(Environment.NewLine,lab.CustomExercise?.Hints??[]);
        var choices=lab.Devices.Where(d=>d.Kind!=DeviceKind.Switch).Select(d=>new Choice(d.Id,d.Name)).ToArray();
        Source.ItemsSource=Target.ItemsSource=choices;
        Source.SelectedIndex=0;Target.SelectedIndex=choices.Length>1?1:-1;Type.SelectedIndex=0;
        RefreshGoals();
    }
    void RefreshGoals()=>Goals.ItemsSource=goals.Select(g=>LabBuilder.Describe(lab,g)).ToArray();
    CustomLab Definition()=>new(LabTitle.Text.Trim(),Ticket.Text.Trim(),[..goals],
        Hints.Text.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).ToList());
    void Try(Action a)
    {
        try{a();}
        catch(Exception e) when(e is InvalidOperationException or IOException or ArgumentException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {Feedback.Text=e.Message;}
    }
    void AddGoalClick(object sender,RoutedEventArgs e)=>Try(()=>{
        if(Source.SelectedItem is not Choice a||Target.SelectedItem is not Choice b||Type.SelectedIndex<0)
            throw new InvalidOperationException("Choose a goal type and two devices.");
        var g=new LabGoal((GoalKind)Type.SelectedIndex,a.Id,b.Id);
        LabBuilder.Check(lab,new("Goal", "Validate this option.",[g],[]));
        if(goals.Count==LabBuilder.MaxGoals||goals.Contains(g))throw new InvalidOperationException("Choose a new goal. A lab can have up to 12.");
        goals.Add(g);RefreshGoals();Feedback.Text="";
    });
    void RemoveClick(object sender,RoutedEventArgs e)
    {
        if(Goals.SelectedIndex<0)return;
        goals.RemoveAt(Goals.SelectedIndex);RefreshGoals();Feedback.Text="";
    }
    void PreviewClick(object sender,RoutedEventArgs e)=>Try(()=>{
        var c=Definition();LabBuilder.Check(lab,c);
        Feedback.Text=string.Join(Environment.NewLine,LabBuilder.Grade(lab,c).Select(g=>$"{(g.Pass?"PASS":"TODO")}  {g.Label}"));
    });
    void ApplyClick(object sender,RoutedEventArgs e)=>Try(()=>{
        LabBuilder.Apply(lab,Definition());
        Feedback.Text="Applied. Use Save in the main window to keep the authoring lab.";
    });
    void ExportGuidedClick(object sender,RoutedEventArgs e)=>Export(true);
    void ExportNoHintsClick(object sender,RoutedEventArgs e)=>Export(false);
    void Export(bool guided)=>Try(()=>{
        var starter=LabBuilder.LearnerCopy(lab,Definition(),guided);
        var save=new SaveFileDialog{Filter="EITS lab (*.eits.json)|*.eits.json",DefaultExt=".eits.json",
            AddExtension=true,FileName="Learner starter.eits.json",OverwritePrompt=true};
        if(save.ShowDialog(this)!=true)return;
        if(sourcePath is not null&&Path.GetFullPath(sourcePath).Equals(Path.GetFullPath(save.FileName),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Save the learner starter as a separate file from the authoring lab.");
        Persistence.Write(save.FileName,starter);
        Feedback.Text=guided?"Starter exported. It includes the optional Guided mode.":"Starter exported. Hint text is not in the file.";
    });

    internal void Smoke()
    {
        static void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        LabTitle.Text="Custom connectivity";
        Ticket.Text="Restore reachability inside the lab.";
        Click(AddGoal);Click(Preview);
        if(!Feedback.Text.StartsWith("PASS",StringComparison.Ordinal))
            throw new InvalidOperationException("Author preview did not grade its new goal.");
        Click(SaveDraft);
        if(lab.CustomExercise?.Goals.Count!=1)throw new InvalidOperationException("Authoring UI did not apply its goal.");
    }
}
