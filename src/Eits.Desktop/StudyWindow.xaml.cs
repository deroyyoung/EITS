using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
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

    // Commands sit on their own line in bold monospace, and expected output on its own line in monospace,
    // so a beginner can tell what to type from what to look for.
    void ShowDetails(string body)
    {
        var document=new FlowDocument{PagePadding=new Thickness(0)};
        document.SetResourceReference(FlowDocument.ForegroundProperty,"Text");
        Paragraph? prose=null;
        foreach(var line in StudyText.Lines(body))
        {
            if(line.Kind==StudyLineKind.Text)
            {
                if(prose is null){prose=new Paragraph{Margin=new Thickness(0)};document.Blocks.Add(prose);}
                else prose.Inlines.Add(new LineBreak());
                prose.Inlines.Add(new Run(line.Text));
                continue;
            }
            prose=null;
            var code=new Paragraph(new Run(line.Text)){FontFamily=new FontFamily("Consolas"),Margin=new Thickness(16,4,0,4)};
            if(line.Kind==StudyLineKind.Command)code.FontWeight=FontWeights.Bold;
            else code.SetResourceReference(TextElement.ForegroundProperty,"Accent");
            document.Blocks.Add(code);
        }
        Details.Document=document;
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
