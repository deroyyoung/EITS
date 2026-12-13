using System.Windows;
using System.Windows.Controls;
using Eits.Core;

namespace Eits.Desktop;

public partial class DirectoryWindow : Window
{
    readonly LabState lab;
    readonly Device server;
    readonly WindowsServices services;
    enum Folder { Domain, Unit, Groups, Deleted }
    enum ObjectKind { User, Computer, Group, Deleted }
    sealed record Branch(Folder Folder, string Location="");
    sealed record Entry(string Name, string Kind, string Location, ObjectKind Type, Guid DeletedId=default);
    record Field(string Label, Control Input);
    bool updatingTree;

    public DirectoryWindow(LabState lab, Device server)
    {
        this.lab=lab; this.server=server; services=new(lab);
        InitializeComponent();
        Refresh(new(Folder.Domain));
    }

    DirectoryDomain LiveDirectory()
    {
        if(!lab.Devices.Contains(server) || server.Kind!=DeviceKind.Server || !server.Online || server.Server.Directory is null)
            throw new InvalidOperationException("Select an online simulated domain controller.");
        return services.DomainOn(server);
    }

    Branch SelectedBranch => (DirectoryTree.SelectedItem as TreeViewItem)?.Tag as Branch??new(Folder.Domain);
    Entry? SelectedEntry => Objects.SelectedItem as Entry;
    static bool Eq(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    static TreeViewItem Item(string title,Branch key)=>new(){Header=title,Tag=key};

    void Refresh(Branch branch,string? selected=null,ObjectKind? type=null)
    {
        updatingTree=true;
        try
        {
            DirectoryTree.Items.Clear();
            DirectoryDomain? directory=null;
            try {directory=LiveDirectory();}
            catch(InvalidOperationException ex) {Summary.Text=ex.Message;}
            CreateTools.IsEnabled=directory is not null;
            if(directory is null)
            {
                Objects.ItemsSource=null;
                ShowSelection();
                return;
            }
            Summary.Text=$"{directory.Name}   •   {server.Name}   •   Simulated directory only";
            var root=Item(directory.Name,new(Folder.Domain));
            root.IsExpanded=true;
            DirectoryTree.Items.Add(root);
            foreach(var ou in directory.Ous.Order(StringComparer.OrdinalIgnoreCase))
                root.Items.Add(Item(ou,new(Folder.Unit,ou)));
            root.Items.Add(Item("Groups",new(Folder.Groups)));
            root.Items.Add(Item("Deleted Objects",new(Folder.Deleted)));
            var found=branch.Folder==Folder.Domain?root:root.Items.OfType<TreeViewItem>().FirstOrDefault(t=>t.Tag is Branch b && b==branch);
            (found??root).IsSelected=true;
        }
        finally {updatingTree=false;}
        ReadRows(SelectedBranch,selected,type);
    }

    void ReadRows(Branch branch,string? selected=null,ObjectKind? type=null)
    {
        DirectoryDomain directory;
        try{directory=LiveDirectory();}
        catch(InvalidOperationException){Objects.ItemsSource=null;ShowSelection();return;}
        IEnumerable<Entry> entries=[];
        if(branch.Folder is Folder.Domain or Folder.Unit)
        {
            entries=directory.Users.Where(u=>branch.Folder==Folder.Domain||Eq(u.Ou,branch.Location))
                .Select(u=>new Entry(u.Name,"User",u.Ou,ObjectKind.User))
                .Concat(directory.Computers.Where(c=>branch.Folder==Folder.Domain||Eq(c.Ou,branch.Location))
                .Select(c=>new Entry(c.Name,"Computer",c.Ou,ObjectKind.Computer)));
        }
        if(branch.Folder is Folder.Domain or Folder.Groups)
            entries=entries.Concat(directory.Groups.Select(g=>new Entry(g.Name,"Group","Domain",ObjectKind.Group)));
        if(branch.Folder==Folder.Deleted)
            entries=services.GetDeletedAccounts(server).Select(d=>new Entry(d.Name,"Deleted",d.LastKnownOu,ObjectKind.Deleted,d.Id));
        var rows=branch.Folder==Folder.Deleted?entries.ToArray():entries.OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToArray();
        Objects.ItemsSource=rows;
        if(selected is not null)
        {
            var row=rows.FirstOrDefault(x=>Eq(x.Name,selected)&&(type is null||x.Type==type));
            if(row is not null){Objects.SelectedItem=row;Objects.ScrollIntoView(row);}
        }
        ShowSelection();
    }

    void TreeChanged(object sender,RoutedPropertyChangedEventArgs<object> e)
    {if(!updatingTree && Objects is not null)ReadRows(SelectedBranch);}
    void ObjectChanged(object sender,SelectionChangedEventArgs e)
    {if(Attributes is not null)ShowSelection();}

    void ShowSelection()
    {
        if(Attributes is null)return;
        Empty.Visibility=Visibility.Visible;
        UserDetails.Visibility=OtherDetails.Visibility=RestoreTools.Visibility=Visibility.Collapsed;
        DisplayNameField.Clear();DescriptionField.Clear();EmailField.Clear();OfficeField.Clear();
        AccountSummary.Text=Attributes.Text=ObjectTitle.Text=ObjectInfo.Text="";
        Memberships.ItemsSource=null;
        if(SelectedEntry is not {} row)return;
        try
        {
            var directory=LiveDirectory();
            if(row.Type==ObjectKind.User)
            {
                var account=services.GetAccountInfo(server,row.Name);
                DisplayNameField.Text=account.Profile?.DisplayName??"";
                DescriptionField.Text=account.Profile?.Description??"";
                EmailField.Text=account.Profile?.Email??"";
                OfficeField.Text=account.Profile?.Office??"";
                var state=account.Enabled?"Enabled":"Disabled";
                AccountSummary.Text=$"Account: {account.Name}\nOrganizational unit: {account.Ou}\nStatus: {state}";
                ToggleEnabled.Content=account.Enabled?"Disable account":"Enable account";
                Memberships.ItemsSource=account.Groups;
                // Explicit safe projection. Never bind a DirectoryUser or a tombstone with secret fields.
                Attributes.Text=$"Account name: {account.Name}\nObject class: user\nOrganizational unit: {account.Ou}\nStatus: {state}"+
                    $"\nDisplay name: {DisplayNameField.Text}\nDescription: {DescriptionField.Text}\nEmail: {EmailField.Text}\nOffice: {OfficeField.Text}";
                UserDetails.Visibility=Visibility.Visible;
            }
            else
            {
                ObjectTitle.Text=row.Name;
                if(row.Type==ObjectKind.Deleted)
                {
                    var deleted=services.GetDeletedAccounts(server).FirstOrDefault(d=>d.Id==row.DeletedId);
                    if(deleted is null)return;
                    ObjectInfo.Text=$"Type: Deleted user\nLast known OU: {deleted.LastKnownOu}\nDeleted: {deleted.DeletedAt.ToLocalTime():g}\n\n"+
                        "Restore returns the account to its original OU. Restore to lets you pick another existing OU. The simulator checks names, destinations and memberships before restoring.";
                    RestoreTools.Visibility=Visibility.Visible;
                }
                else if(row.Type==ObjectKind.Group)
                {
                    var group=directory.Groups.FirstOrDefault(g=>Eq(g.Name,row.Name));
                    if(group is null)return;
                    ObjectInfo.Text="Type: Group\nMembers:\n"+(group.Users.Count==0?"(none)":string.Join("\n",group.Users.Order(StringComparer.OrdinalIgnoreCase)));
                }
                else ObjectInfo.Text=$"Type: Computer\nOrganizational unit: {row.Location}";
                OtherDetails.Visibility=Visibility.Visible;
            }
            Empty.Visibility=Visibility.Collapsed;
        }
        catch(InvalidOperationException ex){Feedback.Text=ex.Message;}
    }

    void Apply(Action operation,string success,Branch? branch=null,string? name=null,ObjectKind? kind=null)
    {
        try
        {
            LiveDirectory();
            operation();
            Refresh(branch??SelectedBranch,name,kind);
            Feedback.Text=success;
        }
        catch(InvalidOperationException ex)
        {
            Feedback.Text=ex.Message;
            if(!WindowsRights.IsRefusal(ex.Message))return;
            AccessDeniedTitle.Text=WindowsRights.AccessDeniedTitle;
            AccessDeniedDetail.Text=ex.Message;
            AccessDenied.Visibility=Visibility.Visible;
        }
    }
    void AccessDeniedCloseClick(object sender,RoutedEventArgs e)=>AccessDenied.Visibility=Visibility.Collapsed;

    static TextBox TextField(int length)=>new(){MaxLength=length};
    static PasswordBox PasswordField()=>new(){MaxLength=128,Padding=new Thickness(8,6,8,6)};
    static ComboBox Choices(IEnumerable<string> values)
    {
        var control=new ComboBox {ItemsSource=values.ToArray()};
        if(control.Items.Count>0)control.SelectedIndex=0;
        return control;
    }
    string[] OrganizationalUnits()=>LiveDirectory().Ous.Order(StringComparer.OrdinalIgnoreCase).ToArray();

    bool Prompt(string title,string prompt,params Field[] fields)
    {
        var details=new StackPanel{Margin=new Thickness(18)};
        details.Children.Add(new TextBlock{Text=prompt,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)});
        foreach(var field in fields)
        {
            details.Children.Add(new Label{Content=field.Label,Target=field.Input});
            System.Windows.Automation.AutomationProperties.SetName(field.Input,field.Label);
            details.Children.Add(field.Input);
        }
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};
        var apply=new Button{Content="OK",IsDefault=true};
        var cancel=new Button{Content="Cancel",IsCancel=true};
        buttons.Children.Add(apply);buttons.Children.Add(cancel);
        details.Children.Add(buttons);
        var window=new Window{Title=title,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            // Width follows Text Size so labels and fields keep their room; the height fits the content.
            ShowInTaskbar=false,Width=AppTextHost.Size(415*12/14.0),SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,Content=details};
        apply.Click+=(_,_)=>window.DialogResult=true;
        if(fields.Length>0)window.Loaded+=(_,_)=>fields[0].Input.Focus();
        return window.ShowDialog()==true;
    }

    void NewOuClick(object sender,RoutedEventArgs e)
    {
        var input=TextField(64);
        if(!Prompt("New organizational unit","Create a top-level OU in the simulated domain.",new Field("OU name",input)))return;
        var name=input.Text.Trim();
        Apply(()=>services.AddOu(server,name),"Organizational unit created.",new(Folder.Unit,name));
    }
    void NewGroupClick(object sender,RoutedEventArgs e)
    {
        var input=TextField(64);
        if(!Prompt("New group","Create a group in the simulated domain.",new Field("Group name",input)))return;
        var name=input.Text.Trim();
        Apply(()=>services.AddGroup(server,name),"Group created.",new(Folder.Groups),name,ObjectKind.Group);
    }
    void NewUserClick(object sender,RoutedEventArgs e)
    {
        var input=TextField(64);var password=PasswordField();var ou=Choices(OrganizationalUnits());
        if(SelectedBranch is {Folder:Folder.Unit} branch)ou.SelectedItem=branch.Location;
        try
        {
            if(!Prompt("New lab user","Create a simulated user. Use a fictional password.",
                new("Account name",input),new("Organizational unit",ou),new("Lab password",password)))return;
            if(ou.SelectedItem is not string unit){Feedback.Text="Choose an organizational unit.";return;}
            var name=input.Text.Trim();
            Apply(()=>services.AddUser(server,name,unit,password.Password),"Lab user created.",new(Folder.Unit,unit),name,ObjectKind.User);
        }
        finally{password.Clear();}
    }
    void SaveProfileClick(object sender,RoutedEventArgs e)
    {
        if(SelectedEntry is not {Type:ObjectKind.User} row)return;
        var profile=new DirectoryProfile(DisplayNameField.Text.Trim(),DescriptionField.Text.Trim(),EmailField.Text.Trim(),OfficeField.Text.Trim());
        Apply(()=>services.SetAccountProfile(server,row.Name,profile),"Lab profile saved.",name:row.Name,kind:ObjectKind.User);
    }
    void ToggleEnabledClick(object sender,RoutedEventArgs e)
    {
        if(SelectedEntry is not {Type:ObjectKind.User} row)return;
        Apply(()=>{var account=services.GetAccountInfo(server,row.Name);services.SetAccountEnabled(server,row.Name,!account.Enabled);},
            "Lab account updated.",name:row.Name,kind:ObjectKind.User);
    }
    void ResetClick(object sender,RoutedEventArgs e)
    {
        if(SelectedEntry is not {Type:ObjectKind.User} row)return;
        var password=PasswordField();var confirmation=PasswordField();
        try
        {
            if(!Prompt("Reset lab password",$"Set a new fictional password for {row.Name}.",
                new("New lab password",password),new("Confirm lab password",confirmation)))return;
            if(password.Password!=confirmation.Password){Feedback.Text="The passwords do not match.";return;}
            Apply(()=>services.ResetAccountPassword(server,row.Name,password.Password),"Lab password reset.",name:row.Name,kind:ObjectKind.User);
        }
        finally{password.Clear();confirmation.Clear();}
    }
    void AddMembershipClick(object sender,RoutedEventArgs e)
    {
        if(SelectedEntry is not {Type:ObjectKind.User} row)return;
        var account=services.GetAccountInfo(server,row.Name);
        var groups=Choices(LiveDirectory().Groups.Select(g=>g.Name).Except(account.Groups,StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase));
        if(groups.Items.Count==0){Feedback.Text="No other groups are available. Create a group first.";return;}
        if(!Prompt("Add to group",$"Choose a group for {row.Name}.",new Field("Group",groups)) || groups.SelectedItem is not string group)return;
        Apply(()=>services.AddMember(server,group,row.Name),"Group membership updated.",name:row.Name,kind:ObjectKind.User);
    }
    void DeleteClick(object sender,RoutedEventArgs e)
    {
        if(SelectedEntry is not {Type:ObjectKind.User} row)return;
        if(MessageBox.Show(this,$"Move the simulated user {row.Name} to Deleted Objects? This ends the user's lab sessions.",
            "Move to Deleted Objects",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        Apply(()=>services.DeleteAccount(server,row.Name),"Lab user moved to Deleted Objects.",new(Folder.Deleted),row.Name,ObjectKind.Deleted);
    }
    void RestoreClick(object sender,RoutedEventArgs e)=>Restore(false);
    void RestoreToClick(object sender,RoutedEventArgs e)=>Restore(true);
    void Restore(bool alternate)
    {
        if(SelectedEntry is not {Type:ObjectKind.Deleted} row)return;
        string? destination=null;
        if(alternate)
        {
            var selector=Choices(OrganizationalUnits());
            if(!Prompt("Restore to organizational unit",$"Choose a destination for {row.Name}.",new Field("Organizational unit",selector)))return;
            destination=selector.SelectedItem as string;
            if(destination is null){Feedback.Text="Choose an organizational unit.";return;}
        }
        Apply(()=>services.RestoreAccount(server,row.DeletedId,destination),"Lab user restored.",
            new(Folder.Unit,destination??row.Location),row.Name,ObjectKind.User);
    }

    // Runs only against the supplied lab (call with a disposable seed).
    internal void Smoke()
    {
        if(!Title.Contains("Active Directory Users and Computers",StringComparison.Ordinal))
            throw new InvalidOperationException("The directory console is not Active Directory Users and Computers.");
        var account=LiveDirectory().Users.FirstOrDefault()??throw new InvalidOperationException("Smoke requires a seeded user.");
        var users=LiveDirectory().Users.Count;
        var signed=server.SignedIn;
        server.SignedIn="std1";
        try
        {
            Apply(()=>services.AddOu(server,"BlockedOu"),"OU created.");
            if(AccessDenied.Visibility!=Visibility.Visible||AccessDeniedDetail.Text!=WindowsRights.DirectoryRefusal
                ||LiveDirectory().Users.Count!=users||LiveDirectory().Ous.Contains("BlockedOu"))
                throw new InvalidOperationException("A standard user changed Active Directory or hid Access denied.");
            AccessDeniedClose.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(AccessDenied.Visibility!=Visibility.Collapsed)
                throw new InvalidOperationException("Access denied stayed open.");
        }
        finally{server.SignedIn=signed;}
        Refresh(new(Folder.Domain),account.Name,ObjectKind.User);
        if(UserDetails.Visibility!=Visibility.Visible || !Attributes.Text.Contains(account.Name,StringComparison.Ordinal) ||
           (account.Password.Length>0&&Attributes.Text.Contains(account.Password,StringComparison.Ordinal)))
            throw new InvalidOperationException("Account properties were missing or exposed a credential field.");
        services.DeleteAccount(server,account.Name);
        Refresh(new(Folder.Deleted),account.Name,ObjectKind.Deleted);
        if(RestoreTools.Visibility!=Visibility.Visible||!ObjectInfo.Text.Contains(account.Ou,StringComparison.Ordinal))
            throw new InvalidOperationException("Deleted Objects did not expose a safe restore.");
        Restore(false);
        if(UserDetails.Visibility!=Visibility.Visible||!Eq(services.GetAccountInfo(server,account.Name).Ou,account.Ou))
            throw new InvalidOperationException("Restore did not return the account to its original OU.");
    }
}
