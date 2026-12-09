using System.Collections.ObjectModel;

using OotMM.Core;

namespace OotMM.Launcher.ViewModels;

public sealed class HintLineViewModel : ViewModelBase
{
    private readonly IReadOnlyList<(string Text, bool? Met)> _parts;

    internal HintLineViewModel(int depth, bool heading, bool bullet, IReadOnlyList<(string Text, bool? Met)> parts)
    {
        Depth = depth;
        Heading = heading;
        Bullet = bullet;
        _parts = parts;
    }

    internal static HintLineViewModel Empty { get; } = new(0, false, false, []);

    public int Depth { get; }

    public bool Heading { get; }

    public bool Bullet { get; }

    public string Text => string.Concat(_parts.Select(part => part.Text));

    public string Rich(string met, string missing, string plain) => string.Concat(_parts.Select(part =>
        $"<span style=\"color:{part.Met switch { true => met, false => missing, null => plain }}\">{System.Net.WebUtility.HtmlEncode(part.Text)}</span>"));
}

public sealed record TrackerScope(
    TrackerLevel Oot,
    TrackerLevel Mm,
    Game? CurrentGame,
    string? CurrentPlaceId,
    string CurrentPlaceName,
    bool OotContents,
    bool MmContents,
    string Notes,
    bool Waiting,
    bool Areas)
{
    public static TrackerScope Empty { get; } =
        new(TrackerLevel.None, TrackerLevel.None, null, null, "", false, false, "", false, false);

    public bool OotHints { get; init; }

    public bool MmHints { get; init; }

    public int AreaRevision { get; init; }

    public bool DiscoveredAreas { get; init; }

    public string OotUnlockStone { get; init; } = "";

    public string MmUnlockStone { get; init; } = "";
}

public sealed class GossipListRowViewModel : ViewModelBase
{
    internal GossipListRowViewModel(string heading, string sentence, string stones, GossipHintEntry? entry,
                                    bool canShowCheck, bool other)
    {
        Heading = heading;
        Sentence = sentence;
        Stones = stones;
        Entry = entry;
        CanShowCheck = canShowCheck;
        Other = other;
    }

    internal static GossipListRowViewModel Empty { get; } = new("", "", "", null, false, false);

    internal GossipHintEntry? Entry { get; }

    public string Heading { get; }

    /// <summary>The hint sentence as rich text; a clickable region is a link to "region".</summary>
    public string Sentence { get; }

    public string Stones { get; }

    public bool CanShowCheck { get; }

    public bool Other { get; }
}

public sealed class CheckRowViewModel : ViewModelBase
{
    private bool _collected;
    private bool _inLogic;
    private bool _isArmed;
    private bool _isPending;
    private string _pathTag = "";
    private string _itemHint = "";
    private string _foolishTag = "";
    private bool _markedFoolish;
    private bool _hintFoolish;

    public CheckRowViewModel(string gameTag, string name, string itemText,
                             string checkId = "", bool ownerIsLocal = true)
    {
        GameTag = gameTag;
        Name = name;
        ItemText = itemText + (ownerIsLocal || itemText.Length == 0 ? "" : " (another player's item)");
        CheckId = checkId;
    }

    internal static CheckRowViewModel Empty { get; } = new("", "", "");

    public string GameTag { get; }

    public string Name { get; }

    public string CheckId { get; }

    public string ItemText { get; }

    public ContentClass Content { get; init; }

    public bool Required { get; init; }

    public bool HasHint { get; init; }

    public IReadOnlyList<string> Places { get; init; } = [];

    public string Region { get; init; } = "";

    /// <summary>The paths read hints put this check's region on, joined by "|".</summary>
    public string PathTag
    {
        get => _pathTag;
        internal set => Set(ref _pathTag, value);
    }

    public string ItemHint
    {
        get => _itemHint;
        internal set => Set(ref _itemHint, value);
    }

    public string FoolishTag
    {
        get => _foolishTag;
        internal set => Set(ref _foolishTag, value);
    }

    public bool MarkedFoolish
    {
        get => _markedFoolish;
        internal set => Set(ref _markedFoolish, value);
    }

    public bool HintFoolish
    {
        get => _hintFoolish;
        internal set => Set(ref _hintFoolish, value);
    }

    public bool Collected
    {
        get => _collected;
        set
        {
            if (Set(ref _collected, value) && value)
            {
                IsPending = false;
            }
        }
    }

    public bool InLogic
    {
        get => _inLogic;
        set => Set(ref _inLogic, value);
    }

    public bool IsArmed
    {
        get => _isArmed;
        set
        {
            if (Set(ref _isArmed, value))
            {
                Raise(nameof(DisplayName));
            }
        }
    }

    public bool IsPending
    {
        get => _isPending;
        set
        {
            if (Set(ref _isPending, value))
            {
                Raise(nameof(DisplayName));
            }
        }
    }

    public string DisplayName => IsArmed ? $"{Name}  « CLICK TO CONFIRM »"
        : IsPending ? $"{Name}  (unlocking…)"
        : Name;
}

public sealed class TrackerTabViewModel : ViewModelBase
{
    private List<CheckRowViewModel> _allChecks = [];
    private string _filterText = "";
    private TrackerScope _scope = TrackerScope.Empty;
    private TrackerView _preferredView = TrackerView.CurrentArea;
    private IReadOnlyList<TrackerView> _views = [];
    private TrackerView? _view;
    private bool _hideCollected = true;
    private bool _onlyInLogic = true;
    private bool _devMode;
    private bool _forceUnlockMode;
    private CheckRowViewModel? _armedRow;
    private DateTime _armedAt;
    private int _inLogicCount;
    private bool _solverLoaded;
    private bool _isMultiworld;
    private int _ootContentFilter;
    private int _mmContentFilter;
    private bool _hasRequiredData;
    private string _ootContentLabels = "Any contents";
    private string _mmContentLabels = "Any contents";
    private string _ootContentBits = "0";
    private string _mmContentBits = "0";
    private int _scrollResetToken;
    private bool _showHints;
    private CurrentAreaMode _areaMode = CurrentAreaMode.Doors;
    private Func<string, CurrentAreaMode, bool, TrackerArea>? _areaSource;
    private TrackerArea? _area;
    private CheckRowViewModel? _hintRow;

    private static readonly (string Label, ContentClass Kind)[] ContentKinds =
    [
        ("Major items", ContentClass.Major),
        ("Small keys", ContentClass.Key),
        ("Boss keys", ContentClass.BossKey),
        ("Skulltula tokens", ContentClass.Spider),
        ("Stray fairies", ContentClass.Fairy),
        ("Hearts", ContentClass.Heart),
        ("Souls", ContentClass.Soul),
        ("Maps and compasses", ContentClass.MapCompass),
    ];

    internal Func<string, bool>? ForceUnlockSender { get; set; }

    internal Func<string, IReadOnlyList<LogicSolver.LocationRequirement>>? HintSource { get; set; }

    /// <summary>Whether the player turned the hint buttons on and the session allows them.</summary>
    public bool ShowHints
    {
        get => _showHints;
        internal set
        {
            if (Set(ref _showHints, value) && !value)
            {
                CloseHint();
            }
        }
    }

    public void SetAreaSource(Func<string, CurrentAreaMode, bool, TrackerArea>? source)
    {
        _areaSource = source;
        AreaChanged();
    }

    public CurrentAreaMode AreaMode
    {
        get => _areaMode;
        internal set
        {
            if (Set(ref _areaMode, value))
            {
                AreaChanged();
            }
        }
    }

    private void UpdateArea() =>
        _area = _areaSource is { } source && _scope.CurrentPlaceId is { } place
            ? source(place, _areaMode, _scope.DiscoveredAreas)
            : null;

    private void AreaChanged()
    {
        UpdateArea();
        if (_view == TrackerView.CurrentArea)
        {
            FiltersChanged();
        }
    }

    private bool InArea(IReadOnlyList<string> places) =>
        _scope.CurrentPlaceId is { } place
        && (_area is { } area ? places.Any(area.PlaceIds.Contains) : places.Contains(place));

    private string AreaName => _area is { Name.Length: > 0 } area ? area.Name : _scope.CurrentPlaceName;

    public bool HintOpen => _hintRow is not null;

    public string HintTitle => _hintRow?.Name ?? "";

    public ObservableCollection<HintLineViewModel> HintLines { get; private set; } = [];

    public HintLineViewModel HintLineAt(int index) =>
        index >= 0 && index < HintLines.Count ? HintLines[index] : HintLineViewModel.Empty;

    public void ShowHint(int index)
    {
        _hintRow = _showHints && index >= 0 && index < VisibleChecks.Count && VisibleChecks[index].HasHint
            ? VisibleChecks[index] : null;
        RebuildHint();
    }

    public void CloseHint()
    {
        _hintRow = null;
        RebuildHint();
    }

    private void RebuildHint()
    {
        var lines = new ObservableCollection<HintLineViewModel>();
        if (_hintRow is not null && HintSource is not null)
        {
            var requirements = HintSource(_hintRow.Name);
            foreach (var requirement in requirements)
            {
                var depth = 0;
                if (requirements.Count > 1)
                {
                    lines.Add(new HintLineViewModel(0, true, false, [($"In {requirement.Area}:", null)]));
                    depth = 1;
                }

                var conditions = requirement.Common.Where(term => term.Condition).ToList();
                var needs = requirement.Common.Where(term => !term.Condition).ToList();
                List<(string Text, bool? Met)> opening = [.. conditions.SelectMany((term, index) =>
                    new (string Text, bool? Met)[] { (index == 0 ? term.Text : Lower(term.Text), null), (", ", null) })];
                string Start(string word) => conditions.Count == 0 ? char.ToUpperInvariant(word[0]) + word[1..] : word;
                if (requirement.Ways.Count == 0)
                {
                    lines.Add(new HintLineViewModel(depth, false, false, [.. opening, (Start("needs "), null), .. Joined(needs, " + ")]));
                }
                else
                {
                    lines.Add(new HintLineViewModel(depth, false, false, needs.Count == 0
                        ? [.. opening, (Start("any of:"), null)]
                        : [.. opening, (Start("needs "), null), .. Joined(needs, " + "), (", and any of:", null)]));
                    foreach (var way in requirement.Ways)
                    {
                        lines.Add(new HintLineViewModel(depth + 1, false, true, Joined(way, " + ")));
                    }
                }

                if (requirement.Truncated)
                {
                    lines.Add(new HintLineViewModel(requirement.Ways.Count == 0 ? depth : depth + 1, false, false,
                        [("Other ways exist too.", null)]));
                }
            }
        }

        HintLines = lines;
        Raise(nameof(HintLines));
        Raise(nameof(HintOpen));
        Raise(nameof(HintTitle));
    }

    private static string Lower(string text) => char.ToLowerInvariant(text[0]) + text[1..];

    private static List<(string Text, bool? Met)> Joined(IReadOnlyList<LogicSolver.RequirementTerm> terms, string separator)
    {
        var parts = new List<(string Text, bool? Met)>();
        foreach (var term in terms)
        {
            if (parts.Count > 0)
            {
                parts.Add((separator, null));
            }

            parts.Add((term.Text, term.Met));
        }

        return parts;
    }

    /// <summary>Changes whenever the user changes a filter, so the list can jump back to the top only then.</summary>
    public int ScrollResetToken => _scrollResetToken;

    private void FiltersChanged()
    {
        _scrollResetToken++;
        Raise(nameof(ScrollResetToken));
        RaiseListChanged();
    }

    private const int WayOfTheHeroBit = 1;
    private const int FirstKindBit = 2;

    /// <summary>The view choices this session's tracker rule allows right now, joined by "|".</summary>
    public string ViewLabels => string.Join("|", _views.Select(TrackerRules.ViewLabel));

    public int ViewIndex
    {
        get => _view is { } view ? IndexOfView(view) : -1;
        set
        {
            if (value < 0 || value >= _views.Count || _views[value] == _view)
            {
                return;
            }

            _preferredView = _views[value];
            UpdateView();
            FiltersChanged();
        }
    }

    private int IndexOfView(TrackerView view)
    {
        for (var i = 0; i < _views.Count; i++)
        {
            if (_views[i] == view)
            {
                return i;
            }
        }

        return -1;
    }

    public bool HasView => _view is not null;

    public bool ShowViewPicker => _views.Count > 1;

    public string ViewLabel => _view is { } view ? TrackerRules.ViewLabel(view) : "";

    public string WaitingText => _scope.Waiting ? "Waiting for the game to say where you are." : "Nothing to track yet.";

    /// <summary>Lines telling the player what the session's tracker rule still holds back, joined by newlines.</summary>
    public string NoticeText => _scope.Notes;

    public string EmptyListText =>
        _filterText.Trim().Length > 0 ? $"No checks match \"{_filterText.Trim()}\"."
        : _gossipRegion is { } region && _view == TrackerView.CurrentArea
            ? $"No checks in this area are in {RegionName(region)}."
        : _view == TrackerView.CurrentArea && !_allChecks.Any(InScope) ? "No checks in this area."
        : "No checks to show with these filters.";

    /// <summary>Sets what the session's tracker rule lets the player see and where the game says they are.</summary>
    public void SetScope(TrackerScope scope)
    {
        if (scope == _scope)
        {
            return;
        }

        var gameChanged = scope.CurrentGame != _scope.CurrentGame;
        var placeChanged = gameChanged || scope.CurrentPlaceId != _scope.CurrentPlaceId
                           || scope.AreaRevision != _scope.AreaRevision || scope.DiscoveredAreas != _scope.DiscoveredAreas;
        _scope = scope;
        if (placeChanged)
        {
            UpdateArea();
        }

        if (!scope.OotContents && _ootContentFilter != 0)
        {
            _ootContentFilter = 0;
            Raise(nameof(OotContentFilterMask));
        }

        if (!scope.MmContents && _mmContentFilter != 0)
        {
            _mmContentFilter = 0;
            Raise(nameof(MmContentFilterMask));
        }

        Raise(nameof(WaitingText));
        Raise(nameof(NoticeText));
        ApplyGossipMarks();
        if (UpdateView() || (placeChanged && _view == TrackerView.CurrentArea)
                         || (gameChanged && _view == TrackerView.CurrentGame))
        {
            FiltersChanged();
        }
        else
        {
            RaiseListChanged();
        }
    }

    private bool UpdateView()
    {
        var views = TrackerRules.Views(_scope.Oot, _scope.Mm, _scope.CurrentGame, _scope.Areas);
        var view = TrackerRules.Effective(_preferredView, views);
        var viewChanged = view != _view;
        var viewsChanged = !views.SequenceEqual(_views);
        _views = views;
        _view = view;
        if (viewsChanged)
        {
            Raise(nameof(ViewLabels));
            Raise(nameof(ShowViewPicker));
        }

        if (viewChanged || viewsChanged)
        {
            Raise(nameof(ViewIndex));
        }

        if (viewChanged)
        {
            Raise(nameof(HasView));
            Raise(nameof(ViewLabel));
        }

        Raise(nameof(ShowOotContentFilter));
        Raise(nameof(ShowMmContentFilter));
        Raise(nameof(ShowGossipFilter));
        ClearHiddenGossipFilters();
        return viewChanged;
    }

    private bool ViewShows(Game game) => _view switch
    {
        TrackerView.CurrentArea or TrackerView.CurrentGame => _scope.CurrentGame == game,
        TrackerView.Oot => game == Game.Oot,
        TrackerView.Mm => game == Game.Mm,
        TrackerView.Both => true,
        _ => false,
    };

    private static Game GameOf(CheckRowViewModel row) => row.GameTag == "MM" ? Game.Mm : Game.Oot;

    private bool InScope(CheckRowViewModel row) => _view switch
    {
        TrackerView.CurrentArea => InArea(row.Places),
        null => false,
        _ => ViewShows(GameOf(row)),
    };

    /// <summary>The filter choices for a game, each with how many checks the list would show for it, joined by "|".</summary>
    public string OotContentLabels => _ootContentLabels;

    public string MmContentLabels => _mmContentLabels;

    /// <summary>The mask bit each of a game's filter choices toggles, joined by "|"; the first choice is any contents.</summary>
    public string OotContentBits => _ootContentBits;

    public string MmContentBits => _mmContentBits;

    private (string Labels, string Bits) ContentChoices(Game game, int mask, string[] terms)
    {
        var required = 0;
        var perKind = new int[ContentKinds.Length];
        foreach (var row in _allChecks)
        {
            if (GameOf(row) != game || !InScope(row) || !PassesToggles(row) || !MatchesSearch(row, terms))
            {
                continue;
            }

            required += row.Required ? 1 : 0;
            var kind = Array.FindIndex(ContentKinds, k => k.Kind == row.Content);
            if (kind >= 0)
            {
                perKind[kind]++;
            }
        }

        var labels = new List<string> { "Any contents" };
        var bits = new List<int> { 0 };
        if (_hasRequiredData)
        {
            labels.Add($"Way of the Hero ({required})");
            bits.Add(WayOfTheHeroBit);
        }

        for (var i = 0; i < ContentKinds.Length; i++)
        {
            if (perKind[i] > 0 || (mask & (1 << (FirstKindBit + i))) != 0)
            {
                labels.Add($"{ContentKinds[i].Label} ({perKind[i]})");
                bits.Add(FirstKindBit + i);
            }
        }

        return (string.Join("|", labels), string.Join("|", bits));
    }

    private void RefreshContentLabels()
    {
        var terms = SearchTerms();
        var (ootLabels, ootBits) = ContentChoices(Game.Oot, _ootContentFilter, terms);
        if (ootLabels != _ootContentLabels || ootBits != _ootContentBits)
        {
            _ootContentLabels = ootLabels;
            _ootContentBits = ootBits;
            Raise(nameof(OotContentLabels));
            Raise(nameof(OotContentBits));
        }

        var (mmLabels, mmBits) = ContentChoices(Game.Mm, _mmContentFilter, terms);
        if (mmLabels != _mmContentLabels || mmBits != _mmContentBits)
        {
            _mmContentLabels = mmLabels;
            _mmContentBits = mmBits;
            Raise(nameof(MmContentLabels));
            Raise(nameof(MmContentBits));
        }
    }

    private bool PassesToggles(CheckRowViewModel row) =>
        (!_hideCollected || !row.Collected) && (!_onlyInLogic || row.InLogic || row.Collected);

    private string[] SearchTerms() =>
        _filterText.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Fold).Where(t => t.Length > 0).ToArray();

    /// <summary>The selected filter choices for a game, one bit per kind; 0 means any contents.</summary>
    public int OotContentFilterMask
    {
        get => _ootContentFilter;
        set => SetContentFilter(ref _ootContentFilter, _scope.OotContents, value, nameof(OotContentFilterMask));
    }

    public int MmContentFilterMask
    {
        get => _mmContentFilter;
        set => SetContentFilter(ref _mmContentFilter, _scope.MmContents, value, nameof(MmContentFilterMask));
    }

    public bool ShowOotContentFilter => _scope.OotContents && ViewShows(Game.Oot);

    public bool ShowMmContentFilter => _scope.MmContents && ViewShows(Game.Mm);

    private void SetContentFilter(ref int field, bool usable, int value, string name)
    {
        var allowed = (((1 << ContentKinds.Length) - 1) << FirstKindBit) | (_hasRequiredData ? 1 << WayOfTheHeroBit : 0);
        var next = usable ? value & allowed : 0;
        if (field != next)
        {
            field = next;
            Raise(name);
            FiltersChanged();
        }
    }

    private bool MatchesContents(CheckRowViewModel row)
    {
        var mask = row.GameTag == "OOT" ? _ootContentFilter : _mmContentFilter;
        if (mask == 0)
        {
            return true;
        }

        if ((mask & (1 << WayOfTheHeroBit)) != 0 && row.Required)
        {
            return true;
        }

        var kind = Array.FindIndex(ContentKinds, k => k.Kind == row.Content);
        return kind >= 0 && (mask & (1 << (FirstKindBit + kind))) != 0;
    }

    private const int NeededAreasBit = 1;
    private const int HintedItemsBit = 2;
    private const int HideFoolishBit = 3;
    private const int RegionBit = 4;
    private const int HintListCommand = -1;

    private GossipHintFacts _gossip = GossipHintFacts.Empty;
    private IReadOnlySet<string> _foolishMarks = new HashSet<string>();
    private int _gossipFilter;
    private GossipHintRegion? _gossipRegion;
    private bool _hideMarked;
    private string _gossipLabels = "Any check";
    private string _gossipBits = "0";
    private string _gossipNotice = "";
    private string _flashKey = "";
    private bool _gossipListOpen;

    internal Func<string, bool, bool>? FoolishMarker { get; set; }

    private bool HintsFor(Game game) => game == Game.Oot ? _scope.OotHints : _scope.MmHints;

    private TrackerLevel LevelOf(Game game) => game == Game.Oot ? _scope.Oot : _scope.Mm;

    private string UnlockStone(Game game) => game == Game.Oot ? _scope.OotUnlockStone : _scope.MmUnlockStone;

    private static string KeyOf(CheckRowViewModel row) => Identity.CheckKey(GameOf(row), row.CheckId);

    public void SetGossip(GossipHintFacts facts, IReadOnlySet<string> foolishMarks)
    {
        _gossip = facts;
        _foolishMarks = foolishMarks;
        ApplyGossipMarks();
        RebuildGossipList();
        Raise(nameof(ShowGossipFilter));
        ClearHiddenGossipFilters();
        RaiseListChanged();
    }

    private void ApplyGossipMarks()
    {
        foreach (var row in _allChecks)
        {
            var key = KeyOf(row);
            var hints = HintsFor(GameOf(row)) && !row.Collected;
            row.PathTag = hints && _gossip.PathLabels.TryGetValue(row.Region, out var paths) ? string.Join("|", paths) : "";
            row.ItemHint = hints && _gossip.HintedItems.TryGetValue(key, out var item) ? $"Hint: {item}" : "";
            row.HintFoolish = HintsFor(GameOf(row)) && _gossip.FoolishRegions.Contains(row.Region);
            row.MarkedFoolish = _foolishMarks.Contains(key);
            row.FoolishTag = row.Collected ? "" : row.HintFoolish ? "foolish" : row.MarkedFoolish ? "marked foolish" : "";
        }
    }

    public bool ShowGossipFilter =>
        _gossip.Entries.Count > 0
        && (_gossipRegion is not null || new[] { Game.Oot, Game.Mm }.Any(game => ViewShows(game) && HintsFor(game)));

    public string GossipLabels => _gossipLabels;

    /// <summary>The mask bit each Hints choice toggles, joined by "|"; 0 is any check and -1 opens the hint list.</summary>
    public string GossipBits => _gossipBits;

    public string GossipSummary
    {
        get
        {
            var names = new List<string>();
            if (GossipSelected(NeededAreasBit))
            {
                names.Add("Needed areas");
            }

            if (GossipSelected(HintedItemsBit))
            {
                names.Add("Hinted items");
            }

            if (GossipSelected(HideFoolishBit))
            {
                names.Add("No foolish");
            }

            if (_gossipRegion is { } region)
            {
                names.Add(RegionName(region));
            }

            return names.Count > 0 ? string.Join(", ", names) : "Any check";
        }
    }

    public int GossipFilterMask
    {
        get => _gossipFilter;
        set
        {
            if (value == HintListCommand)
            {
                OpenGossipList();
                return;
            }

            var next = value & ((1 << NeededAreasBit) | (1 << HintedItemsBit) | (1 << HideFoolishBit) | (1 << RegionBit));
            if (_gossipRegion is null)
            {
                next &= ~(1 << RegionBit);
            }

            if (next == _gossipFilter)
            {
                return;
            }

            _gossipFilter = next;
            if ((next & (1 << RegionBit)) == 0)
            {
                _gossipRegion = null;
            }

            RaiseGossipFilter();
            Raise(nameof(ShowGossipFilter));
            ClearHiddenGossipFilters();
            FiltersChanged();
        }
    }

    private void RaiseGossipFilter()
    {
        Raise(nameof(GossipFilterMask));
        Raise(nameof(GossipSummary));
    }

    private bool GossipSelected(int bit) => (_gossipFilter & (1 << bit)) != 0;

    private void RefreshGossipLabels()
    {
        var open = _allChecks.Where(row => InScope(row) && !row.Collected && HintsFor(GameOf(row))).ToList();
        var labels = new List<string> { "Any check" };
        var bits = new List<int> { 0 };
        void Add(string label, int bit, int count)
        {
            if (count > 0 || GossipSelected(bit))
            {
                labels.Add($"{label} ({count})");
                bits.Add(bit);
            }
        }

        Add("Needed areas", NeededAreasBit, open.Count(row => _gossip.PathLabels.ContainsKey(row.Region)));
        Add("Hinted items", HintedItemsBit, open.Count(row => _gossip.HintedItems.ContainsKey(KeyOf(row))));
        Add("Hide foolish", HideFoolishBit, open.Count(row => _gossip.FoolishRegions.Contains(row.Region)));
        if (_gossipRegion is { } region)
        {
            labels.Add($"Only {RegionName(region)}");
            bits.Add(RegionBit);
        }

        labels.Add($"See read hints ({_gossip.Entries.Count})…");
        bits.Add(HintListCommand);
        var joinedLabels = string.Join("|", labels);
        var joinedBits = string.Join("|", bits);
        if (joinedLabels != _gossipLabels || joinedBits != _gossipBits)
        {
            _gossipLabels = joinedLabels;
            _gossipBits = joinedBits;
            Raise(nameof(GossipLabels));
            Raise(nameof(GossipBits));
        }
    }

    private bool PassesGossip(CheckRowViewModel row)
    {
        var game = GameOf(row);
        if (HintsFor(game) && (GossipSelected(NeededAreasBit) || GossipSelected(HintedItemsBit))
            && !(GossipSelected(NeededAreasBit) && _gossip.PathLabels.ContainsKey(row.Region))
            && !(GossipSelected(HintedItemsBit) && _gossip.HintedItems.ContainsKey(KeyOf(row))))
        {
            return false;
        }

        return row.Collected
               || (!(GossipSelected(HideFoolishBit) && row.HintFoolish) && !(_hideMarked && row.MarkedFoolish));
    }

    private bool MatchesRegion(CheckRowViewModel row) => _gossipRegion is not { } region || row.Region == region.Name;

    private void ClearHiddenGossipFilters()
    {
        if (!ShowGossipFilter && (_gossipFilter != 0 || _gossipRegion is not null))
        {
            _gossipFilter = 0;
            _gossipRegion = null;
            RaiseGossipFilter();
        }
    }

    public bool HideMarkedFoolish
    {
        get => _hideMarked;
        set
        {
            if (Set(ref _hideMarked, value))
            {
                FiltersChanged();
            }
        }
    }

    private int MarkedInScope => _allChecks.Count(row => InScope(row) && !row.Collected && row.MarkedFoolish);

    public bool ShowHideMarked => _hideMarked || MarkedInScope > 0;

    public string HideMarkedText => $"Hide checks you marked foolish ({MarkedInScope})";

    public void ToggleFoolish(string rowKey)
    {
        if (_allChecks.FirstOrDefault(row => RowKey(row) == rowKey) is { CheckId.Length: > 0, Collected: false } row)
        {
            FoolishMarker?.Invoke(KeyOf(row), !row.MarkedFoolish);
        }
    }

    public string GossipNotice => _gossipNotice;

    public void ClearGossipNotice() => Set(ref _gossipNotice, "", nameof(GossipNotice));

    public string FlashKey => _flashKey;

    public void ClearFlash() => Set(ref _flashKey, "", nameof(FlashKey));

    public bool GossipListOpen => _gossipListOpen;

    public ObservableCollection<GossipListRowViewModel> GossipRows { get; private set; } = [];

    public GossipListRowViewModel GossipRowAt(int index) =>
        index >= 0 && index < GossipRows.Count ? GossipRows[index] : GossipListRowViewModel.Empty;

    public string GossipJunkText => _gossip.Junk == 0 ? ""
        : $"{_gossip.Junk} junk {(_gossip.Junk == 1 ? "hint" : "hints")} not listed.";

    public void OpenGossipList() => Set(ref _gossipListOpen, true, nameof(GossipListOpen));

    public void CloseGossipList() => Set(ref _gossipListOpen, false, nameof(GossipListOpen));

    private void RebuildGossipList()
    {
        var rows = new ObservableCollection<GossipListRowViewModel>();
        foreach (var (group, title) in new[]
                 {
                     (GossipHintGroup.Paths, "Paths"), (GossipHintGroup.Foolish, "Foolish"),
                     (GossipHintGroup.Items, "Items"), (GossipHintGroup.OtherWorlds, "Other players' worlds"),
                 })
        {
            var entries = _gossip.Entries.Where(entry => entry.Group == group).ToList();
            if (entries.Count == 0)
            {
                continue;
            }

            rows.Add(new GossipListRowViewModel(title, "", "", null, false, false));
            foreach (var entry in entries)
            {
                var other = group == GossipHintGroup.OtherWorlds;
                var stones = string.Join(" · ", entry.Stones) + (entry.SentTo > 0 ? $" · sent to Player {entry.SentTo}" : "");
                rows.Add(new GossipListRowViewModel("", Sentence(entry, other), stones, entry,
                                                    !other && entry.Hint.Checks.Count > 0, other));
            }
        }

        GossipRows = rows;
        Raise(nameof(GossipRows));
        Raise(nameof(GossipJunkText));
    }

    private static string Sentence(GossipHintEntry entry, bool other)
    {
        var rich = HintText.Rich(entry.Hint.Text, entry.Hint.StoneGame);
        if (other || entry.Hint.Region is not { Text.Length: > 0 } region)
        {
            return rich;
        }

        var fragment = HintText.Rich(region.Text, entry.Hint.StoneGame);
        var at = rich.IndexOf(fragment, StringComparison.Ordinal);
        return at < 0 ? rich : $"{rich[..at]}<a href=\"region\">{fragment}</a>{rich[(at + fragment.Length)..]}";
    }

    private static string RegionName(GossipHintRegion region)
    {
        var name = HintText.Plain(region.Text);
        foreach (var article in new[] { "the ", "a ", "an " })
        {
            if (name.StartsWith(article, StringComparison.Ordinal))
            {
                return name[article.Length..];
            }
        }

        return name;
    }

    private TrackerView GameView(Game game) =>
        _scope.CurrentGame == game && _views.Contains(TrackerView.CurrentGame) ? TrackerView.CurrentGame
        : game == Game.Oot ? TrackerView.Oot : TrackerView.Mm;

    private void UnreachableNotice(Game game)
    {
        _gossipNotice = UnlockStone(game) is { Length: > 0 } stone
            ? $"Find the {stone} to see that place."
            : "You cannot see that place with this session's tracker rule.";
        Raise(nameof(GossipNotice));
    }

    public void ShowGossipRegion(int index)
    {
        if (GossipRowAt(index).Entry?.Hint.Region is not { Text.Length: > 0 } region)
        {
            return;
        }

        var game = region.Name.StartsWith("MM_", StringComparison.Ordinal) ? Game.Mm : Game.Oot;
        var here = _views.Contains(TrackerView.CurrentArea)
                   && _allChecks.Any(row => row.Region == region.Name && InArea(row.Places));
        CloseGossipList();
        if (LevelOf(game) != TrackerLevel.Game)
        {
            if (!here)
            {
                UnreachableNotice(game);
                return;
            }

            _preferredView = TrackerView.CurrentArea;
        }
        else if (!(_view == TrackerView.CurrentArea ? here : ViewShows(game)))
        {
            _preferredView = here ? TrackerView.CurrentArea : GameView(game);
        }

        _gossipRegion = region;
        _gossipFilter |= 1 << RegionBit;
        RaiseGossipFilter();
        UpdateView();
        FiltersChanged();
    }

    public void ShowGossipCheck(int index)
    {
        if (GossipRowAt(index) is not { CanShowCheck: true, Entry: { } entry })
        {
            return;
        }

        var check = entry.Hint.Checks[0];
        var key = Identity.CheckKey(check.Game, check.CheckId);
        CloseGossipList();
        if (_allChecks.FirstOrDefault(row => KeyOf(row) == key) is not { } target)
        {
            return;
        }

        var here = _views.Contains(TrackerView.CurrentArea) && InArea(target.Places);
        if (LevelOf(check.Game) != TrackerLevel.Game && !here)
        {
            UnreachableNotice(check.Game);
            return;
        }

        if (!(_view == TrackerView.CurrentArea ? here : ViewShows(check.Game)))
        {
            _preferredView = here ? TrackerView.CurrentArea : GameView(check.Game);
        }

        ClearGossipSelections();
        UpdateView();
        _filterText = target.Name.StartsWith("OOT ", StringComparison.Ordinal) ? target.Name[4..]
            : target.Name.StartsWith("MM ", StringComparison.Ordinal) ? target.Name[3..]
            : target.Name;
        Raise(nameof(FilterText));
        Raise(nameof(EmptyListText));
        FiltersChanged();
        _flashKey = RowKey(target);
        Raise(nameof(FlashKey));
    }

    public string FilterText
    {
        get => _filterText;
        set
        {
            if (Set(ref _filterText, value))
            {
                Raise(nameof(EmptyListText));
                FiltersChanged();
            }
        }
    }

    public bool HideCollected
    {
        get => _hideCollected;
        set
        {
            if (Set(ref _hideCollected, value))
            {
                FiltersChanged();
            }
        }
    }

    public bool OnlyInLogic
    {
        get => _onlyInLogic;
        set
        {
            if (Set(ref _onlyInLogic, value))
            {
                FiltersChanged();
            }
        }
    }

    public bool DevMode
    {
        get => _devMode;
        set
        {
            if (Set(ref _devMode, value) && !value)
            {
                ForceUnlockMode = false;
            }
        }
    }

    public bool ForceUnlockMode
    {
        get => _forceUnlockMode;
        set
        {
            if (Set(ref _forceUnlockMode, value))
            {
                Disarm();
            }
        }
    }

    public ObservableCollection<CheckRowViewModel> VisibleChecks { get; private set; } = [];

    private int _hiddenMatches;

    public int HiddenMatches => _hiddenMatches;

    public string HiddenMatchesText =>
        $"{_hiddenMatches} more match{(_hiddenMatches == 1 ? " is" : "es are")} hidden by the filters.";

    public void ShowAllMatches()
    {
        _hideCollected = false;
        _onlyInLogic = false;
        Raise(nameof(HideCollected));
        Raise(nameof(OnlyInLogic));
        ClearGossipSelections();
        FiltersChanged();
    }

    private void ClearGossipSelections()
    {
        _hideMarked = false;
        _gossipFilter = 0;
        _gossipRegion = null;
        Raise(nameof(HideMarkedFoolish));
        RaiseGossipFilter();
        Raise(nameof(ShowGossipFilter));
    }

    private static string Fold(string text) =>
        new(text.Where(c => c is not ('\'' or '’' or '-' or '—' or '.' or ',')).Select(char.ToLowerInvariant).ToArray());

    private static bool MatchesSearch(CheckRowViewModel row, string[] terms)
    {
        if (terms.Length == 0)
        {
            return true;
        }

        var haystack = Fold($"{row.GameTag} {(row.GameTag == "MM" ? "majora" : "ocarina")} {row.Name} {(row.Collected ? row.ItemText : "")}");
        return terms.All(haystack.Contains);
    }

    private List<CheckRowViewModel> FilterChecks()
    {
        var terms = SearchTerms();
        var matches = _allChecks
            .Where(r => InScope(r) && MatchesContents(r) && MatchesRegion(r) && MatchesSearch(r, terms))
            .ToList();

        var rows = matches.Where(r => PassesToggles(r) && PassesGossip(r)).ToList();

        bool Noted(CheckRowViewModel r) => terms.Length > 0 || _gossipRegion is not null
                                           || (r.GameTag == "OOT" ? _ootContentFilter : _mmContentFilter) != 0;
        var hidden = matches.Count(Noted) - rows.Count(Noted);
        if (hidden != _hiddenMatches)
        {
            _hiddenMatches = hidden;
            Raise(nameof(HiddenMatches));
            Raise(nameof(HiddenMatchesText));
        }

        return rows;
    }

    public double CollectedFraction =>
        _allChecks.Count > 0 ? (double)_allChecks.Count(r => r.Collected) / _allChecks.Count : 0;

    public string SummaryText =>
        $"{_allChecks.Count(r => r.Collected)} / {_allChecks.Count} checks collected";

    public string InLogicText
    {
        get
        {
            if (!_solverLoaded)
            {
                return "No logic data in this seed — regenerate it to see check availability.";
            }

            var count = _allChecks.Count(r => InScope(r) && r.InLogic && !r.Collected);
            return _view switch
            {
                TrackerView.CurrentArea => $"{count} in logic in {AreaName}",
                TrackerView.CurrentGame when _scope.CurrentGame is { } game => $"{count} in logic in {GameInfo.Title(game)}",
                TrackerView.Oot => $"{count} in logic in {GameInfo.Title(Game.Oot)}",
                TrackerView.Mm => $"{count} in logic in {GameInfo.Title(Game.Mm)}",
                _ => $"{count} check{(count == 1 ? "" : "s")} in logic right now",
            };
        }
    }

    public bool ShowStuckNote => _solverLoaded && _isMultiworld && _inLogicCount == 0
                                 && _allChecks.Any(r => !r.Collected);

    public string StuckNote =>
        "Nothing reachable with your current items — your next progression item is likely in another player's world.";

    public void UpdateStats(int inLogicCount, bool solverLoaded, bool isMultiworld)
    {
        _inLogicCount = inLogicCount;
        _solverLoaded = solverLoaded;
        _isMultiworld = isMultiworld;
        Raise(nameof(InLogicText));
        Raise(nameof(ShowStuckNote));
    }

    public CheckRowViewModel CheckAt(int index) =>
        index >= 0 && index < VisibleChecks.Count ? VisibleChecks[index] : CheckRowViewModel.Empty;

    /// <summary>A stable identity for the visible row at an index, for restoring the scroll position.</summary>
    public string KeyAt(int index) =>
        index >= 0 && index < VisibleChecks.Count ? RowKey(VisibleChecks[index]) : "";

    public int IndexOfKey(string key)
    {
        for (var i = 0; i < VisibleChecks.Count; i++)
        {
            if (RowKey(VisibleChecks[i]) == key)
            {
                return i;
            }
        }

        return -1;
    }

    private static string RowKey(CheckRowViewModel row) => row.GameTag + ":" + row.CheckId;

    public void ClickVisible(int index)
    {
        if (index >= 0 && index < VisibleChecks.Count)
        {
            OnRowClicked(VisibleChecks[index]);
        }
    }

    public void OnRowClicked(CheckRowViewModel row)
    {
        if (!ForceUnlockMode || row.Collected || row.IsPending || row.CheckId.Length == 0)
        {
            return;
        }

        if (_armedRow == row && DateTime.UtcNow - _armedAt <= TimeSpan.FromSeconds(5))
        {
            Disarm();
            if (ForceUnlockSender?.Invoke(row.GameTag.ToLowerInvariant() + ":" + row.CheckId) == true)
            {
                row.IsPending = true;
            }

            return;
        }

        Disarm();
        _armedRow = row;
        _armedAt = DateTime.UtcNow;
        row.IsArmed = true;
    }

    private void Disarm()
    {
        if (_armedRow is not null)
        {
            _armedRow.IsArmed = false;
            _armedRow = null;
        }
    }

    public void SetChecks(IEnumerable<CheckRowViewModel> checks, bool hasRequiredData = false)
    {
        _allChecks = checks.ToList();
        if (hasRequiredData != _hasRequiredData)
        {
            _hasRequiredData = hasRequiredData;
            _ootContentFilter = 0;
            _mmContentFilter = 0;
            Raise(nameof(OotContentFilterMask));
            Raise(nameof(MmContentFilterMask));
        }

        RaiseListChanged();
    }

    private void RaiseListChanged()
    {
        var rows = FilterChecks();
        if (!rows.SequenceEqual(VisibleChecks))
        {
            VisibleChecks = new ObservableCollection<CheckRowViewModel>(rows);
            Raise(nameof(VisibleChecks));
        }

        RefreshContentLabels();
        RefreshGossipLabels();
        Raise(nameof(ShowGossipFilter));
        Raise(nameof(ShowHideMarked));
        Raise(nameof(HideMarkedText));
        Raise(nameof(SummaryText));
        Raise(nameof(CollectedFraction));
        Raise(nameof(InLogicText));
        Raise(nameof(EmptyListText));
    }

    public void NotifyCheckStatesChanged()
    {
        ApplyGossipMarks();
        RaiseListChanged();
        if (_hintRow is not null)
        {
            if (_hintRow.Collected)
            {
                _hintRow = null;
            }

            RebuildHint();
        }
    }

    public void LoadSampleData()
    {
        CheckRowViewModel Row(string tag, string place, string name, string item, bool collected, bool inLogic,
                              ContentClass content = ContentClass.Normal) =>
            new(tag, name, item, checkId: name)
            {
                Collected = collected, InLogic = inLogic, Content = content, Places = [place],
            };

        SetChecks(
        [
            Row("OOT", "dungeon:DT", "Deku Tree — Map Chest", "Kokiri Sword", true, true, ContentClass.Major),
            Row("OOT", "OOT_MARKET_CHILD_DAY", "Market — Mask Shop Delivery", "MM Song of Soaring", true, true, ContentClass.Major),
            Row("OOT", "OOT_HYRULE_FIELD", "Hyrule Field — Ocarina of Time", "", false, true, ContentClass.Major),
            Row("OOT", "OOT_KAKARIKO_VILLAGE", "Kakariko — Anju's Cuccos", "", false, true),
            Row("OOT", "dungeon:DC", "Dodongo's Cavern — Boss Heart Container", "", false, false),
            Row("MM", "MM_CLOCK_TOWN_SOUTH", "Clock Town — Postbox", "", false, true),
            Row("MM", "MM_ZORA_CAPE", "Great Bay — Zora Cape Heart Piece", "", false, false),
            Row("MM", "dungeon:WF", "Woodfall Temple — Boss Key Chest", "", false, false, ContentClass.Key),
            Row("MM", "MM_OBSERVATORY", "Astral Observatory — Moon's Tear", "OOT Slingshot", true, true),
            Row("MM", "MM_SOUTHERN_SWAMP", "Southern Swamp — Kotake's Mushroom Trade", "", false, true),
        ]);
        UpdateStats(4, solverLoaded: true, isMultiworld: false);
        SetScope(new TrackerScope(TrackerLevel.Game, TrackerLevel.Game, Game.Oot, "OOT_HYRULE_FIELD", "Hyrule Field",
                                  true, true, "", false, true));
        ViewIndex = IndexOfView(TrackerView.Both);
    }
}
