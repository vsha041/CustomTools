using System.Windows;

namespace NetClipboard.Views;

public partial class DescriptionWindow : Window
{
    public DescriptionWindow(string? description)
    {
        InitializeComponent();
        DescriptionBox.Text = description ?? string.Empty;
        Loaded += (_, _) =>
        {
            DescriptionBox.Focus();
            DescriptionBox.SelectAll();
        };
    }

    public string Description => DescriptionBox.Text;

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
}
