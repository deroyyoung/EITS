namespace Eits.Core;

/// <summary>Session-only history. Never stores credential commands or unparseable input.</summary>
public sealed class TerminalHistory
{
    const int MaxEntries=50;
    readonly List<string> entries=[];
    int cursor;
    string draft="";

    public void Record(string command)
    {
        command=command.Trim();
        if(command.Length>0 && !LabShell.IsSecret(command) &&
           (entries.Count==0 || entries[^1]!=command))
        {
            entries.Add(command);
            if(entries.Count>MaxEntries)entries.RemoveAt(0);
        }
        ResetNavigation();
    }

    public void ResetNavigation()
    {
        cursor=entries.Count;
        draft="";
    }

    public string Previous(string current)
    {
        if(cursor==0)return entries.Count==0?current:entries[0];
        if(cursor==entries.Count)draft=LabShell.IsSecret(current)?"":current;
        return entries[--cursor];
    }

    public string Next(string current)
    {
        if(cursor==entries.Count)return current;
        return ++cursor==entries.Count?draft:entries[cursor];
    }
}
