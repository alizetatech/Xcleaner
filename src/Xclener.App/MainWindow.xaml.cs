using System.Windows;
using System.Windows.Controls;
using Xclener.App.ViewModels;

namespace Xclener.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }

    private void AiApiKeyBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm && sender is PasswordBox pb)
        {
            vm.AiAgents.ApiKey = pb.Password;
        }
    }
}
