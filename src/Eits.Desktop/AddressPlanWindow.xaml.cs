using System.Windows;
using Eits.Core;

namespace Eits.Desktop;

public partial class AddressPlanWindow : Window
{
    public AddressPlanWindow(AddressPlanReport report)
    {
        InitializeComponent();
        DataContext=report;
        if(report.Subnets.Count==0)
            Title="Address Plan • No configured IPv4 subnets";
        WarningTab.Header=$"Warnings ({report.Warnings.Count})";
        Warnings.ItemsSource=report.Warnings.Count==0 ? new[]{"No potential configuration conflicts found."} : report.Warnings;
    }
}
