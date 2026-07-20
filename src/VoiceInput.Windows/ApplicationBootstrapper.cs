using System.Diagnostics;
using System.Drawing;
using System.IO;
using VoiceInput.Core.Configuration;
using VoiceInput.Core.History;
using VoiceInput.Core.Processing;
using VoiceInput.Core.Workflow;
using VoiceInput.Windows.Audio;
using VoiceInput.Windows.Infrastructure;
using VoiceInput.Windows.Models;
using VoiceInput.Windows.Platform;
using VoiceInput.Windows.Recognition;
using VoiceInput.Windows.Views;
using Forms = System.Windows.Forms;

namespace VoiceInput.Windows;

public sealed class ApplicationBootstrapper : IAsyncDisposable
{
    private readonly string _dataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VoiceInput");
    private SingleInstanceGuard? _singleInstance;
    private GlobalKeyboardHook? _keyboardHook;
    private WasapiAudioCapture? _capture;
    private SenseVoiceRecognitionProvider? _recognizer;
    private VoiceInputCoordinator? _coordinator;
    private ForegroundWindowService? _foreground;
    private JsonHistoryStore? _history;
    private JsonConfigurationStore? _configuration;
    private MainWindow? _mainWindow;
    private StatusOverlay? _overlay;
    private Forms.NotifyIcon? _tray;
    private FileLogger? _logger;
    private HotkeyInterpreter? _hotkey;
    private Task? _modelInitialization;
    private CancellationTokenSource? _operationCancellation;
    private CancellationTokenSource? _maximumDurationCancellation;
    private string? _lastText;
    private int _disposed;
    private bool _modelAvailable;

    public async Task<bool> StartAsync()
    {
        _singleInstance = new SingleInstanceGuard("VoiceInput-0D8E804E-23B8-4CED-8510-A28E690B23CB");
        if (!_singleInstance.IsPrimaryInstance)
        {
            System.Windows.MessageBox.Show("Infivoice 已经在运行。", "Infivoice AI Input Method");
            return false;
        }

        Directory.CreateDirectory(_dataDirectory);
        _logger = new FileLogger(Path.Combine(_dataDirectory, "voice-input.log"));
        _configuration = new JsonConfigurationStore(Path.Combine(_dataDirectory, "settings.json"));
        _history = new JsonHistoryStore(Path.Combine(_dataDirectory, "history.json"));
        var settings = await _configuration.LoadAsync();

        _mainWindow = new MainWindow();
        _mainWindow.LoadSettings(settings);
        _mainWindow.SaveRequested += SaveSettingsAsync;
        _mainWindow.DeleteHistoryRequested += DeleteHistoryAsync;
        _mainWindow.ClearHistoryRequested += ClearHistoryAsync;
        _mainWindow.ReinsertRequested += ReinsertAsync;
        await RefreshHistoryAsync();
        _overlay = new StatusOverlay();

        var modelDirectory = Path.Combine(AppContext.BaseDirectory, "Models", "sensevoice-small-int8");
        var modelProvider = new BundledModelProvider(modelDirectory);
        var validation = await modelProvider.ValidateAsync();
        _modelAvailable = validation.IsValid;
        _foreground = new ForegroundWindowService();
        _capture = new WasapiAudioCapture(settings.MicrophoneDeviceId);
        _capture.LevelChanged += OnAudioLevelChanged;
        _recognizer = new SenseVoiceRecognitionProvider(
            Path.Combine(modelDirectory, "model.int8.onnx"),
            Path.Combine(modelDirectory, "tokens.txt"),
            settings.RecognitionLanguage);
        _coordinator = new VoiceInputCoordinator(
            new VoiceInputStateMachine(TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(120)),
            _capture, _recognizer, new DeterministicTextPostProcessor(), new SendInputTextInjector(),
            _history, new TextProcessingOptions(settings.Glossary), settings.HistoryEnabled);
        _hotkey = new HotkeyInterpreter(settings.Hotkey.VirtualKey);

        if (validation.IsValid)
        {
            _modelInitialization = InitializeModelAsync();
        }
        else
        {
            _mainWindow.SetModelError(validation.Errors);
            _modelInitialization = Task.CompletedTask;
        }

        CreateTrayIcon(settings.Hotkey.VirtualKey);
        _keyboardHook = new GlobalKeyboardHook(settings.Hotkey.VirtualKey, settings.Hotkey.SuppressOriginalKey);
        _keyboardHook.KeyChanged += OnGlobalKeyChanged;
        _keyboardHook.Start();
        await _logger.WriteAsync("Started");
        return true;
    }

    private async Task InitializeModelAsync()
    {
        var timer = Stopwatch.StartNew();
        try
        {
            await _recognizer!.InitializeAsync();
            await _logger!.WriteAsync("ModelReady", timer.Elapsed);
        }
        catch (Exception exception)
        {
            await _logger!.WriteAsync("ModelLoadFailed", timer.Elapsed, exception.GetType().Name);
            throw;
        }
    }

    private void OnGlobalKeyChanged(object? sender, GlobalKeyEventArgs e)
    {
        _ = System.Windows.Application.Current.Dispatcher.InvokeAsync(
            async () => await HandleKeyAsync(e.VirtualKey, e.IsKeyDown));
    }

    private void OnAudioLevelChanged(object? sender, float level)
    {
        _ = System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
        {
            if (_coordinator?.State == VoiceInputState.Recording) _overlay?.SetLevel(level);
        });
    }

    private async Task HandleKeyAsync(int virtualKey, bool isKeyDown)
    {
        if (_coordinator is null || _hotkey is null) return;
        var action = _hotkey.Handle(virtualKey, isKeyDown, _coordinator.State);
        try
        {
            switch (action)
            {
                case HotkeyAction.BeginRecording:
                    await BeginRecordingAsync();
                    break;
                case HotkeyAction.StopRecording:
                    await StopAndProcessAsync();
                    break;
                case HotkeyAction.Cancel:
                    await CancelAsync();
                    break;
            }
        }
        catch (Exception exception)
        {
            await CancelAsync();
            ShowTemporaryStatus("操作失败，请查看设置", "#E74C3C");
            await _logger!.WriteAsync("OperationFailed", errorCode: exception.GetType().Name);
        }
    }

    private async Task BeginRecordingAsync()
    {
        if (!_modelAvailable || _modelInitialization?.IsFaulted == true)
        {
            ShowTemporaryStatus("模型不可用，请打开设置查看修复提示", "#E74C3C");
            return;
        }
        var target = _foreground!.GetCurrent();
        if (!target.IsValid) return;
        _operationCancellation?.Dispose();
        _operationCancellation = new CancellationTokenSource();
        if (!await _coordinator!.BeginAsync(target, DateTimeOffset.Now, _operationCancellation.Token)) return;
        _overlay!.ShowStatus("正在录音…", "#E74C3C");
        await _logger!.WriteAsync("Recording");

        _maximumDurationCancellation?.Cancel();
        _maximumDurationCancellation?.Dispose();
        _maximumDurationCancellation = new CancellationTokenSource();
        _ = EnforceMaximumDurationAsync(_maximumDurationCancellation.Token);
    }

    private async Task EnforceMaximumDurationAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(120), cancellationToken);
            await System.Windows.Application.Current.Dispatcher.InvokeAsync(StopAndProcessAsync);
        }
        catch (OperationCanceledException) { }
    }

    private async Task StopAndProcessAsync()
    {
        if (_coordinator?.State != VoiceInputState.Recording) return;
        _maximumDurationCancellation?.Cancel();
        _overlay!.ShowStatus(_modelInitialization?.IsCompletedSuccessfully == true ? "正在识别…" : "模型加载中…", "#F5B041");
        var timer = Stopwatch.StartNew();
        try
        {
            var result = await _coordinator.StopAndProcessAsync(
                _foreground!.GetCurrent(), DateTimeOffset.Now, _operationCancellation?.Token ?? default);
            _lastText = result.Text ?? _lastText;
            await RefreshHistoryAsync();
            await _logger!.WriteAsync(result.Status.ToString(), timer.Elapsed, result.ErrorCode);
            ShowResult(result);
        }
        catch (OperationCanceledException)
        {
            await CancelAsync();
        }
    }

    private void ShowResult(VoiceInputOperationResult result)
    {
        var (text, color) = result.Status switch
        {
            VoiceInputOperationStatus.Injected => ("输入完成", "#58D68D"),
            VoiceInputOperationStatus.TooShort => ("录音太短，已取消", "#999999"),
            VoiceInputOperationStatus.NoSpeech => ("未检测到语音", "#E67E22"),
            VoiceInputOperationStatus.TargetChanged => ("窗口已改变，结果仅存入历史", "#E67E22"),
            VoiceInputOperationStatus.InjectionFailed => ("无法输入，结果已保留", "#E74C3C"),
            _ => ("操作已取消", "#999999"),
        };
        ShowTemporaryStatus(text, color);
    }

    private void ShowTemporaryStatus(string text, string color)
    {
        _overlay!.ShowStatus(text, color);
        _ = HideOverlayLaterAsync();
    }

    private async Task HideOverlayLaterAsync()
    {
        await Task.Delay(1600);
        if (_coordinator?.State == VoiceInputState.Idle) _overlay?.HideStatus();
    }

    private async Task CancelAsync()
    {
        _maximumDurationCancellation?.Cancel();
        _operationCancellation?.Cancel();
        if (_coordinator is not null) await _coordinator.CancelAsync();
        _overlay?.HideStatus();
        if (_logger is not null) await _logger.WriteAsync("Cancelled");
    }

    private void CreateTrayIcon(int virtualKey)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("打开设置", null, (_, _) => ShowMainWindow());
        menu.Items.Add("复制上次结果", null, (_, _) => { if (!string.IsNullOrEmpty(_lastText)) System.Windows.Clipboard.SetText(_lastText); });
        menu.Items.Add("重新输入上次结果", null, async (_, _) => { if (!string.IsNullOrEmpty(_lastText)) await ReinsertAsync(_lastText); });
        menu.Items.Add(new Forms.ToolStripSeparator());
        var startup = new Forms.ToolStripMenuItem("开机启动") { Checked = StartupRegistration.IsEnabled(), CheckOnClick = true };
        startup.CheckedChanged += (_, _) => StartupRegistration.SetEnabled(startup.Checked);
        menu.Items.Add(startup);
        menu.Items.Add("退出", null, async (_, _) => { await DisposeAsync(); System.Windows.Application.Current.Shutdown(); });
        _tray = new Forms.NotifyIcon
        {
            Text = $"Infivoice - 按住{GetHotkeyName(virtualKey)}说话",
            Icon = SystemIcons.Application,
            Visible = true,
            ContextMenuStrip = menu,
        };
        _tray.DoubleClick += (_, _) => ShowMainWindow();
    }

    private static string GetHotkeyName(int virtualKey) => virtualKey switch
    {
        0xA5 => "右 Alt",
        0xA3 => "右 Ctrl",
        0x77 => "F8",
        0x78 => "F9",
        _ => $"VK {virtualKey}",
    };

    private void ShowMainWindow()
    {
        _mainWindow!.Show();
        if (_mainWindow.WindowState == System.Windows.WindowState.Minimized) _mainWindow.WindowState = System.Windows.WindowState.Normal;
        _mainWindow.Activate();
    }

    private async Task SaveSettingsAsync(AppSettings settings)
    {
        await _configuration!.SaveAsync(settings);
        _coordinator?.UpdateOptions(new TextProcessingOptions(settings.Glossary), settings.HistoryEnabled);
    }
    private async Task DeleteHistoryAsync(Guid id) { await _history!.DeleteAsync(id); await RefreshHistoryAsync(); }
    private async Task ClearHistoryAsync() { await _history!.ClearAsync(); await RefreshHistoryAsync(); }
    private async Task RefreshHistoryAsync()
    {
        var entries = await _history!.GetRecentAsync();
        _mainWindow?.SetHistory(entries);
        if (_lastText is null && entries.Count > 0) _lastText = entries[0].Text;
    }

    private async Task ReinsertAsync(string text)
    {
        var target = _foreground!.GetCurrent();
        var result = await new SendInputTextInjector().InsertAsync(text, target);
        if (!result.Success) ShowTemporaryStatus("重新输入失败，可改用复制", "#E74C3C");
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _keyboardHook?.Dispose();
        _keyboardHook = null;
        if (_coordinator is not null) await _coordinator.CancelAsync();
        _capture?.Dispose();
        if (_modelInitialization is not null)
        {
            try { await _modelInitialization; } catch { }
        }
        if (_recognizer is not null) await _recognizer.DisposeAsync();
        _tray?.Dispose();
        _tray = null;
        _overlay?.Close();
        _mainWindow?.Close();
        _singleInstance?.Dispose();
        _singleInstance = null;
    }
}
