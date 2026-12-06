using OotMM.Core;
using OotMM.Launcher.Models;
using OotMM.Launcher.Services;
using OotMM.Launcher.Session;

namespace OotMM.Launcher.ViewModels;

public sealed class MainWindowViewModel : ViewModelBase
{
    private readonly UiSettings _settings;
    private ViewModelBase _currentViewModel;
    private RuntimeViewModel? _runtime;
    private SessionCoordinator? _coordinator;
    private double _uiScale;
    private OotMM.Core.Relay.RelayEngine? _relayEngine;
    private CancellationTokenSource? _relayStop;
    private Thread? _relayThread;
    private ushort _relayPort;
    private ushort _relayFailedPort;
    private bool _accentIsViolet;
    private RuntimeViewModel? _lastRuntime;
    private bool _isRuntime;

    public MainWindowViewModel(UiSettings settings, IFilePicker picker)
    {
        _settings = settings;
        _uiScale = Math.Clamp(settings.UiScale, 0.75, 1.5);
        Rules = new SessionRulesViewModel(settings, () => Config?.ShowMultiworld == true, () => _relayEngine);
        Config = new ConfigViewModel(settings, picker, ShowRuntimePreview, StartSession, Rules);
        _currentViewModel = Config;
        ApplyAccent();
    }

    public ConfigViewModel Config { get; }

    public SessionRulesViewModel Rules { get; }

    public ViewModelBase CurrentViewModel
    {
        get => _currentViewModel;
        private set
        {
            if (Set(ref _currentViewModel, value))
            {
                if (value is RuntimeViewModel runtime)
                {
                    Runtime = runtime;
                }

                IsRuntime = value is RuntimeViewModel;
                ApplyAccent();
            }
        }
    }

    public RuntimeViewModel? Runtime
    {
        get => _lastRuntime;
        private set => Set(ref _lastRuntime, value);
    }

    public bool IsRuntime
    {
        get => _isRuntime;
        private set => Set(ref _isRuntime, value);
    }

    public double UiScale
    {
        get => _uiScale;
        set
        {
            var clamped = Math.Clamp(value, 0.75, 1.5);
            if (Set(ref _uiScale, clamped))
            {
                _settings.UiScale = clamped;
                _settings.Save();
            }
        }
    }

    private void StartSession(Seed seed, string seedPath, string ootExe, string mmExe)
    {
        var session = new Core.Session
        {
            SeedPath = seedPath,
            OotExe = ootExe,
            MmExe = mmExe,
            Seed = seed,
            V4Planned = seed.IsMultiworld,
        };

        if (SessionPaths.PrepareSession(session) is { } prepareError)
        {
            Config.ShowStatus(prepareError);
            return;
        }

        StartPreparedSession(session);
    }

    private void StartPreparedSession(Core.Session session, Game? startingGame = null)
    {
        var seed = session.Seed;
        MultiworldSync? multiworld = null;
        ModelSyncCoordinator? modelSync = null;
        if (seed.IsMultiworld)
        {
            var (host, port) = ResolveRelayEndpoint();
            if (_settings.HostRelay)
            {
                StartHostedRelay(port, retryFailed: true);
            }

            multiworld = new MultiworldSync(session, host, port, _settings.PlayerName);
            multiworld.AutoHostWanted += () => StartHostedRelay(port, retryFailed: false);
            modelSync = ModelSyncCoordinator.Create(
                session, _settings, multiworld.SendModelLine, () => multiworld.RemoteSlots);
        }

        _coordinator?.Dispose();
        _coordinator = new SessionCoordinator(session, multiworld, modelSync, startingGame);
        var selectionOwner = _coordinator;
        _coordinator.SaveSelectionReady += (selected, game) =>
        {
            if (_coordinator == selectionOwner)
                StartPreparedSession(selected, game);
        };
        _coordinator.Ended += EndSessionToConfig;
        _coordinator.StateChanged += ApplyAccent;
        _coordinator.StateChanged += Rules.Refresh;

        Rules.BindSession(_coordinator, HostsSession);
        _runtime = RuntimeViewModel.CreateLive(_settings, _coordinator, Rules, SetTheme, SetUiScale, UiScale);

        var started = false;
        var coordinator = _coordinator;
        _runtime.GameHostAttached += () =>
        {
            if (started || coordinator != _coordinator)
            {
                return;
            }

            started = true;
            UiScheduler.Post(() =>
            {
                if (coordinator == _coordinator && coordinator.Start() is { } startError)
                {
                    EndSessionToConfig(startError);
                }
            });
        };

        if (multiworld is not null)
        {
            var (host, port) = ResolveRelayEndpoint();
            _runtime.Log.Add(DateTime.Now.ToString("HH:mm"),
                $"Multiworld: player {seed.PlayerId} → {host}:{port} (protocol v4); "
                + multiworld.ResumeSummary, isRemote: true);
            if (_relayEngine is not null && _relayPort == port)
            {
                _runtime.Log.Add(DateTime.Now.ToString("HH:mm"),
                    $"Hosting the relay on port {port}.", isRemote: true);
            }
        }

        Config.IsActive = false;
        CurrentViewModel = _runtime;
    }

    private void StartHostedRelay(ushort port, bool retryFailed)
    {
        if (!retryFailed && _relayFailedPort == port)
        {
            return;
        }

        if (_relayEngine is { } current && _relayThread is { IsAlive: true })
        {
            if (_relayPort == port)
            {
                current.SubmitRules(_settings.ToRelayRules());
                return;
            }

            _relayStop!.Cancel();
            if (!_relayThread.Join(TimeSpan.FromSeconds(3)))
            {
                var stuckPort = _relayPort;
                UiScheduler.Post(() => _runtime?.Log.Add(DateTime.Now.ToString("HH:mm"),
                    $"The relay on port {stuckPort} did not stop, so port {port} cannot be hosted yet.", isRemote: true));
                return;
            }
        }

        _relayStop?.Dispose();
        _relayFailedPort = 0;

        var storeDir = Path.Combine(AppContext.BaseDirectory, "world_state");
        var engine = new OotMM.Core.Relay.RelayEngine(storeDir, _settings.ToRelayRules());
        var stop = new CancellationTokenSource();
        var thread = new Thread(() =>
        {
            if (engine.Run(port, stop.Token) != 0)
            {
                UiScheduler.Post(() =>
                {
                    if (_relayEngine == engine)
                    {
                        _relayFailedPort = port;
                        _runtime?.Log.Add(DateTime.Now.ToString("HH:mm"),
                            $"The relay could not start on port {port}. Another program may be using it.", isRemote: true);
                        Rules.Refresh();
                    }
                });
            }
        }) { IsBackground = true };
        _relayEngine = engine;
        _relayStop = stop;
        _relayThread = thread;
        _relayPort = port;
        thread.Start();
    }

    private bool HostsSession()
    {
        var (host, port) = ResolveRelayEndpoint();
        return _relayEngine is { Running: true } engine && engine.BoundPort == port
               && host is "127.0.0.1" or "localhost" or "::1";
    }

    private (string Host, ushort Port) ResolveRelayEndpoint()
    {
        if (_settings.HostRelay)
        {
            return ("127.0.0.1", (ushort)Math.Clamp(_settings.RelayPort, 1, 65535));
        }

        var address = _settings.MultiworldAddress.Trim();
        var colon = address.LastIndexOf(':');
        if (colon > 0 && ushort.TryParse(address[(colon + 1)..], out var port) && port > 0)
        {
            return (address[..colon], port);
        }

        return (address.Length > 0 ? address : "127.0.0.1", RelayProtocol.DefaultPort);
    }

    public void OnWindowActivated() => _coordinator?.OnHostActivated();

    private void EndSessionToConfig(string reason)
    {
        if (_coordinator is { } ended)
        {
            Rules.UnbindSession(ended);
        }

        _coordinator?.Dispose();
        _coordinator = null;
        _runtime = null;
        Config.IsActive = true;
        Config.ShowStatus(reason);
        CurrentViewModel = Config;
    }

    private void ShowRuntimePreview()
    {
        _runtime = RuntimeViewModel.CreatePreview(_settings, Rules, BackToConfig, SetTheme, SetUiScale, UiScale);
        Config.IsActive = false;
        CurrentViewModel = _runtime;
    }

    private void BackToConfig()
    {
        _runtime = null;
        Config.IsActive = true;
        CurrentViewModel = Config;
    }

    private void SetTheme(int theme)
    {
        _settings.Theme = theme;
        _settings.Save();
        ApplyAccent();
    }

    private void SetUiScale(double scale) => UiScale = scale;

    public bool AccentIsViolet
    {
        get => _accentIsViolet;
        private set => Set(ref _accentIsViolet, value);
    }

    private void ApplyAccent()
    {
        AccentIsViolet = _settings.Theme == 2
                         || (_settings.Theme == 0
                             && CurrentViewModel is RuntimeViewModel runtime
                             && runtime.ActiveGame == Game.Mm);
    }
}
