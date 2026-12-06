using System.Windows;

namespace Eits.Desktop;

// Help → Show tour again hook. The guided tour itself is a separate patch (branch tofu/first-run-tour-v2),
// which defines its own ShowTourClick: when that patch is applied on top of this one, DELETE THIS FILE.
public partial class MainWindow
{
    void ShowTourClick(object sender,RoutedEventArgs e)=>
        Say("The guided tour is not in this build yet. It arrives with the first-run tour patch.");
}
