using UrHmi.Domain.Configuration;
using UrHmi.Presentation.Navigation;
using UrHmi.Presentation.Shell;

namespace UrHmi.Presentation.Tests;

public sealed class MainViewModelTests
{
    [Fact]
    public void Double_click_dashboard_toggles_fullscreen_and_stays_on_dashboard()
    {
        var dashboard = new StubModule("dashboard", "Dashboard");
        using var sut = new Host(dashboard, new StubModule("settings", "Settings"));

        Assert.Equal("dashboard", sut.Vm.CurrentModule?.Id);
        Assert.False(sut.Vm.IsDashboardFullscreen);
        Assert.True(sut.Vm.ToggleDashboardFullscreenCommand.CanExecute(null));

        sut.Vm.ToggleDashboardFullscreenCommand.Execute(null);
        Assert.True(sut.Vm.IsDashboardFullscreen);
        Assert.Equal("dashboard", sut.Vm.CurrentModule?.Id);
        Assert.Equal(1, dashboard.CreateCalls);

        sut.Vm.ToggleDashboardFullscreenCommand.Execute(null);
        Assert.False(sut.Vm.IsDashboardFullscreen);
        Assert.Equal("dashboard", sut.Vm.CurrentModule?.Id);
        Assert.Equal(1, dashboard.CreateCalls);
    }

    [Fact]
    public void Double_click_on_another_nav_item_does_not_enter_fullscreen()
    {
        var settings = new StubModule("settings", "Settings");
        using var sut = new Host(new StubModule("dashboard", "Dashboard"), settings);

        sut.Vm.CurrentModule = settings;
        Assert.False(sut.Vm.ToggleDashboardFullscreenCommand.CanExecute(null));
        sut.Vm.ToggleDashboardFullscreenCommand.Execute(null);
        Assert.False(sut.Vm.IsDashboardFullscreen);
    }

    [Fact]
    public void Navigating_away_keeps_fullscreen_until_dashboard_toggle()
    {
        var dashboard = new StubModule("dashboard", "Dashboard");
        var jems = new StubModule("jems", "JEMS");
        var tools = new StubModule("tools", "Tools");
        var settings = new StubModule("settings", "Settings");
        var screwing = new StubModule("screwing-database", "Screwing Database");
        using var sut = new Host(dashboard, jems, tools, settings, screwing);

        sut.Vm.ToggleDashboardFullscreenCommand.Execute(null);
        Assert.True(sut.Vm.IsDashboardFullscreen);

        foreach (var module in new[] { jems, tools, settings, screwing })
        {
            sut.Vm.CurrentModule = module;
            Assert.True(sut.Vm.IsDashboardFullscreen);
            Assert.False(sut.Vm.ToggleDashboardFullscreenCommand.CanExecute(null));
            sut.Vm.ToggleDashboardFullscreenCommand.Execute(null);
            Assert.True(sut.Vm.IsDashboardFullscreen);
        }

        sut.Vm.CurrentModule = dashboard;
        Assert.True(sut.Vm.IsDashboardFullscreen);
        sut.Vm.ToggleDashboardFullscreenCommand.Execute(null);
        Assert.False(sut.Vm.IsDashboardFullscreen);
    }

    private sealed class Host : IDisposable
    {
        public Host(params StubModule[] modules)
        {
            Vm = new MainViewModel(modules, HmiConfiguration.CreateDefault());
        }

        public MainViewModel Vm { get; }

        public void Dispose()
        {
            if (Vm.CurrentViewModel is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
    }

    private sealed class StubModule : IWorkspaceModule
    {
        public StubModule(string id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }

        public string Id { get; }

        public string DisplayName { get; }

        public int SortOrder => Id == "dashboard" ? 1 : 6;

        public int CreateCalls { get; private set; }

        public object CreateViewModel()
        {
            CreateCalls++;
            return new object();
        }
    }
}
