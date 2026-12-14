using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Talos.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(UIElement.PreviewMouseRightButtonDownEvent, new MouseButtonEventHandler(SelectRightClickedRow), true);
    }
    private static void SelectRightClickedRow(object sender, MouseButtonEventArgs e)
    {
        var current = e.OriginalSource as DependencyObject;
        while (current is not null && current is not DataGridRow) current = VisualTreeHelper.GetParent(current);
        if (current is DataGridRow row) row.IsSelected = true;
    }
}
