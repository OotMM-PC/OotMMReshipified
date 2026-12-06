using OotMM.Launcher.ViewModels;
using Xunit;

namespace OotMM.Launcher.Tests;

public sealed class TrackerHintTests
{
    [Fact]
    public void HintButtonsStartOffAndFollowTheQualityOfLifeToggle()
    {
        var settings = new OotMM.Launcher.Models.UiSettings();
        var runtime = RuntimeViewModel.CreatePreview(settings, new SessionRulesViewModel(settings, () => false, () => null), () => { }, _ => { }, _ => { }, 1.0);
        Assert.False(runtime.Tracker.ShowHints);

        runtime.Options.HintButton = true;

        Assert.True(settings.HintButton);
        Assert.True(runtime.Tracker.ShowHints);

        runtime.Options.HintButton = false;

        Assert.False(runtime.Tracker.ShowHints);
    }
}
