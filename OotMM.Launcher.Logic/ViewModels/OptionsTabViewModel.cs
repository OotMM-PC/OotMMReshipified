namespace OotMM.Launcher.ViewModels;

public sealed class OptionsTabViewModel : ViewModelBase
{
    private readonly Action<int> _onThemeChanged;
    private readonly Action<double> _onUiScaleChanged;
    private readonly Action<bool>? _onDevModeChanged;
    private int _themeIndex;
    private double _uiScale;
    private bool _devMode;
    private bool _cheatGatePending;
    private bool _holdToZTarget;
    private bool _remoteItemPrompts = true;
    private bool _fairySpotPads;
    private bool _potRolling = true;
    private bool _steadyDeityBeams = true;
    private bool _stopTransformSlide = true;
    private bool _entranceMap = true;
    private string _entranceMapNote = "";
    private bool _hintButton;
    private int _currentAreaIndex = (int)OotMM.Core.CurrentAreaMode.Doors;
    private string _hintsNote = "";

    public OptionsTabViewModel(
        int themeIndex, double uiScale, Action<int> onThemeChanged, Action<double> onUiScaleChanged,
        bool devMode = false, Action<bool>? onDevModeChanged = null)
    {
        _themeIndex = themeIndex;
        _uiScale = uiScale;
        _devMode = devMode;
        _onThemeChanged = onThemeChanged;
        _onUiScaleChanged = onUiScaleChanged;
        _onDevModeChanged = onDevModeChanged;
    }

    public bool DevMode
    {
        get => _devMode;
        set
        {
            if (Set(ref _devMode, value))
            {
                _onDevModeChanged?.Invoke(value);
            }
        }
    }

    internal Action<bool>? HoldToZTargetChanged { get; set; }

    public bool HoldToZTarget
    {
        get => _holdToZTarget;
        set
        {
            if (Set(ref _holdToZTarget, value))
            {
                HoldToZTargetChanged?.Invoke(value);
            }
        }
    }

    internal void ShowHoldToZTarget(bool hold) => Set(ref _holdToZTarget, hold, nameof(HoldToZTarget));

    internal Action<bool>? RemoteItemPromptsChanged { get; set; }

    public bool RemoteItemPrompts
    {
        get => _remoteItemPrompts;
        set
        {
            if (Set(ref _remoteItemPrompts, value))
            {
                RemoteItemPromptsChanged?.Invoke(value);
            }
        }
    }

    internal Action<bool>? FairySpotPadsChanged { get; set; }

    public bool FairySpotPads
    {
        get => _fairySpotPads;
        set
        {
            if (Set(ref _fairySpotPads, value))
            {
                FairySpotPadsChanged?.Invoke(value);
            }
        }
    }

    internal Action<OotMM.Core.CurrentAreaMode>? CurrentAreaChanged { get; set; }

    public int CurrentAreaIndex
    {
        get => _currentAreaIndex;
        set
        {
            if (Set(ref _currentAreaIndex, Math.Clamp(value, (int)OotMM.Core.CurrentAreaMode.Place, (int)OotMM.Core.CurrentAreaMode.Nearby)))
            {
                CurrentAreaChanged?.Invoke((OotMM.Core.CurrentAreaMode)_currentAreaIndex);
            }
        }
    }

    internal Action<bool>? PotRollingChanged { get; set; }

    public bool PotRolling
    {
        get => _potRolling;
        set
        {
            if (Set(ref _potRolling, value))
            {
                PotRollingChanged?.Invoke(value);
            }
        }
    }

    internal Action<bool>? SteadyDeityBeamsChanged { get; set; }

    public bool SteadyDeityBeams
    {
        get => _steadyDeityBeams;
        set
        {
            if (Set(ref _steadyDeityBeams, value))
            {
                SteadyDeityBeamsChanged?.Invoke(value);
            }
        }
    }

    internal Action<bool>? StopTransformSlideChanged { get; set; }

    public bool StopTransformSlide
    {
        get => _stopTransformSlide;
        set
        {
            if (Set(ref _stopTransformSlide, value))
            {
                StopTransformSlideChanged?.Invoke(value);
            }
        }
    }

    internal Action<bool>? EntranceMapChanged { get; set; }

    public bool EntranceMap
    {
        get => _entranceMap;
        set
        {
            if (Set(ref _entranceMap, value))
            {
                EntranceMapChanged?.Invoke(value);
            }
        }
    }

    /// <summary>Why the entrance map cannot be used right now, or empty when it can.</summary>
    public string EntranceMapNote
    {
        get => _entranceMapNote;
        internal set
        {
            if (Set(ref _entranceMapNote, value))
            {
                Raise(nameof(EntranceMapAllowed));
            }
        }
    }

    public bool EntranceMapAllowed => _entranceMapNote.Length == 0;

    internal Action<bool>? HintButtonChanged { get; set; }

    public bool HintButton
    {
        get => _hintButton;
        set
        {
            if (Set(ref _hintButton, value))
            {
                HintButtonChanged?.Invoke(value);
            }
        }
    }

    /// <summary>Why the hint buttons cannot be used right now, or empty when it can.</summary>
    public string HintsNote
    {
        get => _hintsNote;
        internal set
        {
            if (Set(ref _hintsNote, value))
            {
                Raise(nameof(HintsAllowed));
            }
        }
    }

    public bool HintsAllowed => _hintsNote.Length == 0;

    public bool CheatGatePending
    {
        get => _cheatGatePending;
        set => Set(ref _cheatGatePending, value);
    }

    internal Action? RestartGame { get; set; }

    public void OnRestartClicked()
    {
        RestartGame?.Invoke();
        CheatGatePending = false;
    }

    public int ThemeIndex
    {
        get => _themeIndex;
        set
        {
            if (Set(ref _themeIndex, value))
            {
                _onThemeChanged(value);
            }
        }
    }

    public double UiScale
    {
        get => _uiScale;
        set
        {
            if (Set(ref _uiScale, value))
            {
                Raise(nameof(UiScalePercent));
            }
        }
    }

    public void CommitUiScale() => _onUiScaleChanged(_uiScale);

    public string UiScalePercent => $"{Math.Round(UiScale * 100)}%";
}
