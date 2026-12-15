using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using MaterialDesignThemes.Wpf;

namespace UpdateControl
{
    /// <summary>
    /// Interaction logic for UpdateController.xaml
    /// </summary>
    public partial class UpdateController : Window
    {
        private readonly bool _isAdmin;

        public UpdateController()
        {
            InitializeComponent();
            StatusSnackbar.MessageQueue = new SnackbarMessageQueue(TimeSpan.FromSeconds(3));
            _isAdmin = UpdateService.IsRunningAsAdministrator();
            if (!_isAdmin)
            {
                Disable.IsEnabled = false;
                Enable.IsEnabled = false;
                AdminWarningPanel.Visibility = Visibility.Visible;
                Notify("Run as Administrator to enable controls");
            }
            UpdateServiceStateLabel();
        }

        public void UpdateServiceStateLabel()
        {
            var updateService = new UpdateService();
            var status = updateService.GetDetailedStatus(StaticConfigurationManager.GetValue("UpdateServiceName"));
            ServiceStatusLabel.Text = status.Detail;
            if (status.State == UpdateService.StartupState.Disabled ||
                status.State == UpdateService.StartupState.Error ||
                status.State == UpdateService.StartupState.Refused)
            {
                ServiceStatusIcon.Kind = PackIconKind.Alert;
                ServiceStatusIcon.Foreground = ConvertFromHexToBrush("#AD1457");
            }
            else
            {
                ServiceStatusIcon.Kind = PackIconKind.CheckboxMarkedCircle;
                ServiceStatusIcon.Foreground = ConvertFromHexToBrush("#00BCD4");
            }
        }

        private void SetBusy(bool busy)
        {
            Disable.IsEnabled = !busy && _isAdmin;
            Enable.IsEnabled = !busy && _isAdmin;
            Status.IsEnabled = !busy;
            StatusValueButton.IsEnabled = !busy;
            if (busy)
                ServiceStatusLabel.Text = "Working...";
        }

        private void Notify(string message)
        {
            StatusSnackbar.MessageQueue?.Enqueue(message);
        }

        private void GitHubButton_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo(StaticConfigurationManager.GetValue("GithubPage")) { UseShellExecute = true });
        }

        private void LinkedinButton_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo(StaticConfigurationManager.GetValue("LinkedinProfilePage")) { UseShellExecute = true });
        }

        private void WindowsUpdateSettings_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo("ms-settings:windowsupdate") { UseShellExecute = true });
        }

        private void RestartAsAdmin_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var exePath = Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrEmpty(exePath))
                {
                    Notify("Unable to locate executable path.");
                    return;
                }

                Process.Start(new ProcessStartInfo(exePath)
                {
                    UseShellExecute = true,
                    Verb = "runas"
                });
                Application.Current.Shutdown();
            }
            catch (Win32Exception)
            {
                Notify("Elevation canceled by user.");
            }
        }

        private void RefreshStatus_Click(object sender, RoutedEventArgs e)
        {
            UpdateServiceStateLabel();
            Notify("Status refreshed");
        }

        private async void Disable_Click(object sender, RoutedEventArgs e)
        {
            SetBusy(true);
            try
            {
                await Task.Run(() => new UpdateService().DisableUpdates());
                UpdateServiceStateLabel();
                Notify("Windows updates disabled & paused");
            }
            catch (Exception ex)
            {
                UpdateServiceStateLabel();
                Notify($"Failed: {ex.Message}");
            }
            finally
            {
                SetBusy(false);
            }
        }

        private async void Enable_Click(object sender, RoutedEventArgs e)
        {
            SetBusy(true);
            try
            {
                await Task.Run(() => new UpdateService().EnableUpdates());
                UpdateServiceStateLabel();
                Notify("Windows updates re-enabled");
            }
            catch (Exception ex)
            {
                UpdateServiceStateLabel();
                Notify($"Failed: {ex.Message}");
            }
            finally
            {
                SetBusy(false);
            }
        }

        public SolidColorBrush ConvertFromHexToBrush(string hexCode)
        {
            return (SolidColorBrush)new BrushConverter().ConvertFromString(hexCode);
        }
    }
}
