using UrHmi.Application.Tools;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Robot;
using UrHmi.Presentation.Jems;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Presentation.Tests;

public sealed class JemsViewModelTests
{
    [Fact]
    public void Missing_plugin_does_not_keep_the_placeholder_copy()
    {
        using var sut = new JemsViewModel(
            new ToolCatalog([], new ToolsConfiguration(null, [])),
            new StubHost());

        Assert.DoesNotContain("placeholder", sut.EmptyMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("developed later", sut.EmptyMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("not loaded", sut.EmptyMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Null(sut.ActiveToolViewModel);
        Assert.Null(sut.ActiveToolView);
    }

    [Fact]
    public void Loaded_plugin_is_hosted_on_the_jems_workspace()
    {
        var tool = new FakeTool("jems", "JEMS");
        var factory = new FakeViewFactory(typeof(string), "jems-view");
        var catalog = new ToolCatalog(
            [tool],
            new ToolsConfiguration("jems", ["jems"]),
            [factory]);

        using var sut = new JemsViewModel(catalog, new StubHost());

        Assert.Equal("created", sut.ActiveToolViewModel);
        Assert.Equal("jems-view", sut.ActiveToolView);
        Assert.Equal(string.Empty, sut.EmptyMessage);
        Assert.Equal(1, tool.CreateCalls);
        Assert.Equal(1, factory.CreateCalls);
    }

    private sealed class FakeTool : IToolModule
    {
        public FakeTool(string id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }

        public string Id { get; }

        public string DisplayName { get; }

        public IReadOnlyList<string> RequiredPlcTags => [];

        public int CreateCalls { get; private set; }

        public object CreateViewModel(IToolHost host)
        {
            CreateCalls++;
            return "created";
        }
    }

    private sealed class FakeViewFactory : IToolViewFactory
    {
        private readonly object _view;

        public FakeViewFactory(Type viewModelType, object view)
        {
            ViewModelType = viewModelType;
            _view = view;
        }

        public Type ViewModelType { get; }

        public Type ViewType => typeof(object);

        public int CreateCalls { get; private set; }

        public object CreateView(object viewModel)
        {
            CreateCalls++;
            return _view;
        }
    }

    private sealed class StubHost : IToolHost
    {
        public IObservable<PlcSnapshot> Plc { get; } = NeverPlc.Instance;

        public IObservable<RobotSnapshot> Robot { get; } = NeverRobot.Instance;

        public IAlarmSink Alarms { get; } = new NullAlarms();

        public Task<WriteResult> WritePlcAsync(
            PlcWriteRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new WriteResult(WriteOutcome.Rejected, request.CorrelationId, "test"));
    }

    private sealed class NullAlarms : IAlarmSink
    {
        public void Raise(AlarmRecord alarm)
        {
        }

        public void Clear(string alarmId, DateTimeOffset clearedUtc)
        {
        }
    }

    private sealed class NeverPlc : IObservable<PlcSnapshot>
    {
        public static readonly NeverPlc Instance = new();

        public IDisposable Subscribe(IObserver<PlcSnapshot> observer) => Nop.Instance;
    }

    private sealed class NeverRobot : IObservable<RobotSnapshot>
    {
        public static readonly NeverRobot Instance = new();

        public IDisposable Subscribe(IObserver<RobotSnapshot> observer) => Nop.Instance;
    }

    private sealed class Nop : IDisposable
    {
        public static readonly Nop Instance = new();

        public void Dispose()
        {
        }
    }
}
