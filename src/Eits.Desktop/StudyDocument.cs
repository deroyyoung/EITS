using System.Windows;
using System.Windows.Automation;
using System.Windows.Documents;
using System.Windows.Media;
using Eits.Core;

namespace Eits.Desktop;

/// <summary>
/// Renders help and practice lab text: a line wrapped in backticks is a command (bold monospace on the dark
/// command surface), a line wrapped in double backticks is expected output, and inline `commands` in prose get
/// the same command styling. Shared by Help → Tutorials/Documentation and the Practice lab brief.
/// </summary>
static class StudyDocument
{
    /// <summary>Plain text, such as a custom lab ticket, shown as paragraphs with no command markup.</summary>
    public static FlowDocument Plain(string text,string? lineHeightKey=null)
    {
        var document=new FlowDocument{PagePadding=new Thickness(0)};
        document.SetResourceReference(FlowDocument.ForegroundProperty,"Text");
        document.SetResourceReference(FlowDocument.FontSizeProperty,"FontBase");
        if(lineHeightKey is null)document.LineHeight=double.NaN;
        else document.SetResourceReference(FlowDocument.LineHeightProperty,lineHeightKey);
        foreach(var line in text.Replace("\r\n","\n").Split('\n'))
            document.Blocks.Add(new Paragraph(new Run(line)){Margin=new Thickness(0)});
        return document;
    }

    // Commands sit on their own line in bold monospace on a dark surface, with the command word in capitals
    // and the arguments exactly as written; expected output sits on its own line in monospace. Each tutorial
    // step is its own spaced paragraph and each "Expected:" line is indented under it, so the steps scan.
    public static FlowDocument Build(string body,string? lineHeightKey=null)
    {
        var document=new FlowDocument{PagePadding=new Thickness(0)};
        document.SetResourceReference(FlowDocument.ForegroundProperty,"Text");
        document.SetResourceReference(FlowDocument.FontSizeProperty,"FontBase");
        if(lineHeightKey is null)document.LineHeight=double.NaN;
        else document.SetResourceReference(FlowDocument.LineHeightProperty,lineHeightKey);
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
        return document;
    }

    static Run CommandRun(string command)
    {
        var run=new Run(StudyText.DisplayCommand(command)){FontFamily=new FontFamily("Consolas"),FontWeight=FontWeights.Bold};
        run.SetResourceReference(TextElement.BackgroundProperty,"CommandSurface");
        run.SetResourceReference(TextElement.ForegroundProperty,"CommandText");
        return run;
    }

}
