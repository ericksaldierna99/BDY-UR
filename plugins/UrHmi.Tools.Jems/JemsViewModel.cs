using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.Jems;

public sealed partial class JemsViewModel : ObservableObject, IDisposable
{
    private readonly IJemsAuthClient _auth;
    private readonly string _configPath;
    private readonly SynchronizationContext? _ui;
    private int _disposed;
    private bool _ready;

    public JemsViewModel(
        IToolHost host,
        JemsConfiguration? configuration = null,
        IJemsAuthClient? authClient = null,
        string? configDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ui = SynchronizationContext.Current;
        var loaded = configuration ?? JemsConfigStore.LoadOrCreate(configDirectory);
        _configPath = JemsConfigStore.ResolvePath(configDirectory);
        _auth = authClient ?? NullJemsAuthClient.Instance;
        _user = loaded.User;
        _password = loaded.Password;
        _ready = true;
    }

    [ObservableProperty]
    private string _user = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _loginToken = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    private bool _isBusy;

    public void Dispose() => Interlocked.Exchange(ref _disposed, 1);

    [RelayCommand(CanExecute = nameof(CanSignIn))]
    private async Task SignInAsync()
    {
        IsBusy = true;
        try
        {
            Persist();
            var token = await _auth.SignInAsync(User, Password).ConfigureAwait(false);
            Post(() => LoginToken = token ?? string.Empty);
        }
        catch (Exception)
        {
            Post(() => LoginToken = string.Empty);
        }
        finally
        {
            Post(() => IsBusy = false);
        }
    }

    private bool CanSignIn() => !IsBusy;

    partial void OnUserChanged(string value)
    {
        if (_ready)
        {
            Persist();
        }
    }

    partial void OnPasswordChanged(string value)
    {
        if (_ready)
        {
            Persist();
        }
    }

    private void Persist()
    {
        JemsConfigStore.Save(new JemsConfiguration(User ?? string.Empty, Password ?? string.Empty), _configPath);
    }

    private void Post(Action action)
    {
        if (_ui is null)
        {
            action();
            return;
        }

        _ui.Post(_ => action(), null);
    }
}
