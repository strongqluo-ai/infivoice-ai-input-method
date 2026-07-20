namespace VoiceInput.Windows;

public partial class App : System.Windows.Application
{
    private ApplicationBootstrapper? _bootstrapper;

    protected override async void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);
        _bootstrapper = new ApplicationBootstrapper();
        try
        {
            if (!await _bootstrapper.StartAsync()) Shutdown();
        }
        catch (Exception exception)
        {
            System.Windows.MessageBox.Show(
                $"Infivoice 启动失败：{exception.Message}", "Infivoice AI Input Method",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            await _bootstrapper.DisposeAsync();
            Shutdown();
        }
    }

    protected override async void OnExit(System.Windows.ExitEventArgs e)
    {
        if (_bootstrapper is not null) await _bootstrapper.DisposeAsync();
        base.OnExit(e);
    }
}
