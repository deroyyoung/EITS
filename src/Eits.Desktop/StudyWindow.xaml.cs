using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Eits.Core;

namespace Eits.Desktop;

public partial class StudyWindow : Window
{
    readonly StudySection section;

    public StudyWindow(StudySection section)
    {
        this.section=section;
        InitializeComponent();
        Heading.Text=Title=section==StudySection.Tutorials?"EITS Tutorials":"EITS Documentation";
        RefreshTopics();
    }

    void QueryChanged(object sender,TextChangedEventArgs e)
    {
        if(TopicList is not null)RefreshTopics();
    }

    void RefreshTopics()
    {
        var results=StudyCatalog.Search(section,Query.Text);
        TopicList.ItemsSource=results;
        TopicList.SelectedIndex=results.Count==0?-1:0;
        if(results.Count==0)DisplayTopic(null);
    }

    void TopicChanged(object sender,SelectionChangedEventArgs e)
    {
        if(ReferenceFeedback is not null)DisplayTopic(TopicList.SelectedItem as StudyTopic);
    }

    void DisplayTopic(StudyTopic? topic)
    {
        TopicTitle.Text=topic?.Title??"No matching topics";
        Support.Text=topic?.Support??"";
        ShowDetails(topic?.Body??"Try a shorter search, such as DNS or VLAN.");
        ReferenceLabel.Text=topic?.Reference?.Name??"";
        OfficialLink.Visibility=topic?.Reference is not null?Visibility.Visible:Visibility.Collapsed;
        ReferenceFeedback.Text="";
        ReferenceFeedback.Visibility=Visibility.Collapsed;
    }

    string DetailsText => new TextRange(Details.Document.ContentStart,Details.Document.ContentEnd).Text.Trim();

    // Commands sit on their own line in bold monospace on a dark surface, with the command word in capitals
    // and the arguments exactly as written; expected output sits on its own line in monospace. Each tutorial
    // step is its own spaced paragraph and each "Expected:" line is indented under it, so the steps scan.
    void ShowDetails(string body)
    {
        var document=new FlowDocument{PagePadding=new Thickness(0)};
        document.SetResourceReference(FlowDocument.ForegroundProperty,"Text");
        document.SetResourceReference(FlowDocument.FontSizeProperty,"FontBase");
        document.LineHeight=double.NaN;
        var first=true;
        foreach(var line in StudyText.Lines(body))
        {
            if(line.Kind==StudyLineKind.Text)
            {
                if(line.Text.Trim().Length==0){first=false;continue;}
                var step=StudyText.IsStep(line.Text);
                var expected=StudyText.IsExpected(line.Text);
                var prose=new Paragraph{Margin=new Thickness(expected?18:0,first?0:step?12:6,0,0)};
                var text=line.Text.Trim();
                if(expected)
                {
                    prose.Inlines.Add(new Run("Expected:"){FontWeight=FontWeights.SemiBold});
                    text=text["Expected:".Length..];
                }
                foreach(var (span,isCommand) in StudyText.Spans(text))
                    prose.Inlines.Add(isCommand?CommandRun(span):new Run(span));
                document.Blocks.Add(prose);
                first=false;
                continue;
            }
            var code=new Paragraph(new Run(line.Kind==StudyLineKind.Command?StudyText.DisplayCommand(line.Text):line.Text))
                {FontFamily=new FontFamily("Consolas"),Margin=new Thickness(18,8,0,4),Padding=new Thickness(10,6,10,6)};
            if(line.Kind==StudyLineKind.Command)
            {
                code.FontWeight=FontWeights.Bold;
                code.SetResourceReference(Block.BackgroundProperty,"CommandSurface");
                code.SetResourceReference(TextElement.ForegroundProperty,"CommandText");
                AutomationProperties.SetName(code,"Command: "+line.Text);
            }
            else
            {
                code.Margin=new Thickness(18,2,0,4);
                code.SetResourceReference(TextElement.ForegroundProperty,"Accent");
            }
            document.Blocks.Add(code);
            first=false;
        }
        Details.Document=document;
    }

    static Run CommandRun(string command)
    {
        var run=new Run(StudyText.DisplayCommand(command)){FontFamily=new FontFamily("Consolas"),FontWeight=FontWeights.Bold};
        run.SetResourceReference(TextElement.BackgroundProperty,"CommandSurface");
        run.SetResourceReference(TextElement.ForegroundProperty,"CommandText");
        return run;
    }

    void OpenOfficialReference(object sender,RoutedEventArgs e)
    {
        if((TopicList.SelectedItem as StudyTopic)?.Reference is not { } link ||
            !StudyCatalog.IsBundledReference(link.Address))return;
        try
        {
            using var browser=Process.Start(new ProcessStartInfo(link.Address){UseShellExecute=true});
        }
        catch(Exception ex) when(ex is Win32Exception or InvalidOperationException)
        {
            ReferenceFeedback.Text=$"The browser could not open this link. Copy it from here: {link.Address}";
            ReferenceFeedback.Visibility=Visibility.Visible;
        }
    }

    internal void Smoke(string query,string expectedTitle,bool hasReference)
    {
        Query.Text=query;
        if(TopicTitle.Text!=expectedTitle || DetailsText.Length==0 ||
            (OfficialLink.Visibility==Visibility.Visible)!=hasReference)
            throw new InvalidOperationException("Study topic did not display the expected content.");
        Query.Text="no matching study topic";
        if(TopicList.Items.Count!=0 || OfficialLink.Visibility!=Visibility.Collapsed || ReferenceFeedback.Text.Length!=0)
            throw new InvalidOperationException("Study window did not clear the old topic and source link.");
    }
}
