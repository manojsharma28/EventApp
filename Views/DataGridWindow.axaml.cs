using Avalonia.Controls;
using EventApp.ViewModels;

namespace EventApp.Views
{
    public partial class DataGridWindow : Window
    {
        public DataGridWindow()
        {
            InitializeComponent();
            DataContext = new MainWindowViewModel();
        }
    }
}
