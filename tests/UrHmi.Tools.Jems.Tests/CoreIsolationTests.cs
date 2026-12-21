using System.Text.Json;
using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Tests;

public sealed class CoreIsolationTests
{
    [Fact]
    public void Core_projects_do_not_reference_the_jems_plugin()
    {
        var root = FindRepoRoot();
        var coreProjects = Directory.GetFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories);
        Assert.NotEmpty(coreProjects);

        foreach (var project in coreProjects)
        {
            var text = File.ReadAllText(project);
            Assert.DoesNotContain("UrHmi.Tools.Jems", text);
        }
    }

    [Fact]
    public void Credentials_are_empty_placeholders_and_sign_in_url_lives_in_plugin_json()
    {
        var root = FindRepoRoot();
        var pluginJson = File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems", "jems.json"));
        var hmiJson = File.ReadAllText(Path.Combine(root, "src", "UrHmi.App", "hmi.json"));
        var domainConfig = File.ReadAllText(Path.Combine(root, "src", "UrHmi.Domain", "Configuration", "HmiConfiguration.cs"));
        var client = File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems", "HttpJemsAuthClient.cs"));
        var viewModel = File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems", "JemsViewModel.cs"));
        var xaml = File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems.Ui", "Views", "JemsPluginView.xaml"));

        using var document = JsonDocument.Parse(pluginJson);
        Assert.Equal(string.Empty, document.RootElement.GetProperty("user").GetString());
        Assert.Equal(string.Empty, document.RootElement.GetProperty("password").GetString());
        Assert.Equal(
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/user/signin",
            document.RootElement.GetProperty("signInUrl").GetString());
        Assert.Equal(
            JemsConfiguration.DefaultGetWipUrl,
            document.RootElement.GetProperty("getWipUrl").GetString());
        Assert.Equal(
            JemsConfiguration.DefaultStartWipUrl,
            document.RootElement.GetProperty("startWipUrl").GetString());
        Assert.Contains("{WipId}", document.RootElement.GetProperty("startWipUrl").GetString() ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal(
            JemsConfiguration.DefaultAutoAssembleWipUrl,
            document.RootElement.GetProperty("autoAssembleWipUrl").GetString());
        Assert.Contains("{WipId}", document.RootElement.GetProperty("autoAssembleWipUrl").GetString() ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("/autoAssemble", document.RootElement.GetProperty("autoAssembleWipUrl").GetString() ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal(
            JemsConfiguration.DefaultCompleteWipUrl,
            document.RootElement.GetProperty("completeWipUrl").GetString());
        Assert.Contains("{WipId}", document.RootElement.GetProperty("completeWipUrl").GetString() ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("/complete", document.RootElement.GetProperty("completeWipUrl").GetString() ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal(
            JemsConfiguration.DefaultRouteStep,
            document.RootElement.GetProperty("RouteStep").GetString());
        Assert.Equal("SCREW ASSY 10", document.RootElement.GetProperty("RouteStep").GetString());
        Assert.False(document.RootElement.TryGetProperty("token", out _));
        Assert.False(document.RootElement.TryGetProperty("testSn", out _));
        Assert.False(document.RootElement.TryGetProperty("UserToken", out _));
        Assert.False(document.RootElement.TryGetProperty("userToken", out _));
        Assert.DoesNotContain("jems-stub-token", pluginJson, StringComparison.Ordinal);
        Assert.DoesNotContain("password", hmiJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("signInUrl", hmiJson, StringComparison.Ordinal);
        Assert.DoesNotContain("getWipUrl", hmiJson, StringComparison.Ordinal);
        Assert.DoesNotContain("startWipUrl", hmiJson, StringComparison.Ordinal);
        Assert.DoesNotContain("autoAssembleWipUrl", hmiJson, StringComparison.Ordinal);
        Assert.DoesNotContain("completeWipUrl", hmiJson, StringComparison.Ordinal);
        Assert.Contains("\"jems\"", hmiJson, StringComparison.Ordinal);
        Assert.DoesNotContain("UrHmi.Tools.Jems", domainConfig, StringComparison.Ordinal);
        Assert.DoesNotContain("JemsViewModel", domainConfig, StringComparison.Ordinal);
        Assert.DoesNotContain("JemsConfiguration", domainConfig, StringComparison.Ordinal);
        Assert.Contains("SkipJems", domainConfig, StringComparison.Ordinal);
        Assert.DoesNotContain("jems-stub-token", client, StringComparison.Ordinal);
        Assert.DoesNotContain("ServerCertificateCustomValidationCallback", client, StringComparison.Ordinal);
        Assert.DoesNotContain("DangerousAcceptAnyServerCertificateValidator", client, StringComparison.Ordinal);
        Assert.DoesNotContain("ILogger", client, StringComparison.Ordinal);
        Assert.DoesNotContain("LogInformation", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("LogWarning", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("JemsConfigStore.Save", viewModel, StringComparison.Ordinal);
        Assert.Contains("IsReadOnly=\"True\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding User, Mode=OneWay", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding Password, Mode=OneWay", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Binding User, Mode=TwoWay", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Binding Password, Mode=TwoWay", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding TestSn, Mode=TwoWay", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Binding TestSn, Mode=OneWay", xaml, StringComparison.Ordinal);
        Assert.Contains("IsReadOnly=\"False\"", xaml, StringComparison.Ordinal);
        var snBox = xaml.Substring(
            xaml.IndexOf("Text=\"SN\"", StringComparison.Ordinal),
            xaml.IndexOf("Content=\"Get info\"", StringComparison.Ordinal) - xaml.IndexOf("Text=\"SN\"", StringComparison.Ordinal));
        Assert.Contains("IsReadOnly=\"False\"", snBox, StringComparison.Ordinal);
        Assert.Contains("Binding TestSn, Mode=TwoWay", snBox, StringComparison.Ordinal);
        Assert.DoesNotContain("IsReadOnly=\"True\"", snBox, StringComparison.Ordinal);
        var userBox = xaml[..xaml.IndexOf("Text=\"SN\"", StringComparison.Ordinal)];
        Assert.Contains("Binding User, Mode=OneWay", userBox, StringComparison.Ordinal);
        Assert.Contains("Binding Password, Mode=OneWay", userBox, StringComparison.Ordinal);
        Assert.DoesNotContain("IsReadOnly=\"False\"", userBox, StringComparison.Ordinal);
        var passwordBox = xaml.Substring(
            xaml.IndexOf("Text=\"Password\"", StringComparison.Ordinal),
            xaml.IndexOf("Content=\"Log In\"", StringComparison.Ordinal)
            - xaml.IndexOf("Text=\"Password\"", StringComparison.Ordinal));
        Assert.Contains("<PasswordBox", passwordBox, StringComparison.Ordinal);
        Assert.Contains("PasswordBoxAssist.BoundPassword=\"{Binding Password, Mode=OneWay}\"", passwordBox, StringComparison.Ordinal);
        Assert.Contains("Focusable=\"False\"", passwordBox, StringComparison.Ordinal);
        Assert.Contains("IsHitTestVisible=\"False\"", passwordBox, StringComparison.Ordinal);
        Assert.DoesNotContain("PasswordChar", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("System.Windows.Forms", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("System.Windows.Forms", File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems.Ui", "PasswordBoxAssist.cs")), StringComparison.Ordinal);
        Assert.Contains("Content=\"Get info\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Click=\"GetInfo_OnClick\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("GetInfo_OnClick", xaml, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding GetInfoCommand}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("CommandParameter=\"{Binding Text, ElementName=TestSnBox}\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"TestSnBox\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding GetInfoAnswer, Mode=OneWay", xaml, StringComparison.Ordinal);
        Assert.Contains("Text=\"WipId\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"WipIdLeft\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding WipId, Mode=OneWay", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Binding WipId, Mode=TwoWay", xaml, StringComparison.Ordinal);
        Assert.True(
            xaml.IndexOf("Content=\"Get info\"", StringComparison.Ordinal)
            < xaml.IndexOf("Text=\"WipId\"", StringComparison.Ordinal));
        Assert.True(
            xaml.IndexOf("Text=\"WipId\"", StringComparison.Ordinal)
            < xaml.IndexOf("Content=\"Start Wip\"", StringComparison.Ordinal));
        Assert.Contains("Margin=\"0,32,0,0\"", xaml, StringComparison.Ordinal);
        var wipIdBox = xaml.Substring(
            xaml.IndexOf("Text=\"WipId\"", StringComparison.Ordinal),
            xaml.IndexOf("Content=\"Start Wip\"", StringComparison.Ordinal)
            - xaml.IndexOf("Text=\"WipId\"", StringComparison.Ordinal));
        Assert.Contains("IsReadOnly=\"True\"", wipIdBox, StringComparison.Ordinal);
        Assert.DoesNotContain("IsReadOnly=\"False\"", wipIdBox, StringComparison.Ordinal);
        Assert.DoesNotContain("Click=", wipIdBox, StringComparison.Ordinal);
        Assert.False(document.RootElement.TryGetProperty("WipId", out _));
        Assert.False(document.RootElement.TryGetProperty("wipId", out _));
        Assert.Contains("x:Name=\"GetInfoLeft\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Height=\"{Binding ActualHeight, ElementName=GetInfoLeft}\"", xaml, StringComparison.Ordinal);
        var getInfoBox = xaml[
            xaml.IndexOf("x:Name=\"GetInfoLeft\"", StringComparison.Ordinal)..
            xaml.IndexOf("x:Name=\"StartWipLeft\"", StringComparison.Ordinal)];
        Assert.Contains("VerticalScrollBarVisibility=\"Auto\"", getInfoBox, StringComparison.Ordinal);
        Assert.Contains("HorizontalScrollBarVisibility=\"Auto\"", getInfoBox, StringComparison.Ordinal);
        Assert.Contains("Content=\"Start Wip\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding StartWipCommand}\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Click=\"StartWip", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("startWipUrl", xaml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("x:Name=\"StartWipLeft\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding StartWipAnswer, Mode=OneWay", xaml, StringComparison.Ordinal);
        Assert.Contains("Content=\"Auto Assemble Wip\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding AutoAssembleWipCommand}\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Click=\"AutoAssembleWip", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("autoAssembleWipUrl", xaml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("x:Name=\"AutoAssembleWipLeft\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding AutoAssembleWipAnswer, Mode=OneWay", xaml, StringComparison.Ordinal);
        Assert.True(
            xaml.IndexOf("Content=\"Start Wip\"", StringComparison.Ordinal)
            < xaml.IndexOf("Content=\"Auto Assemble Wip\"", StringComparison.Ordinal));
        Assert.True(
            xaml.IndexOf("Content=\"Auto Assemble Wip\"", StringComparison.Ordinal)
            < xaml.IndexOf("Content=\"Complete Wip\"", StringComparison.Ordinal));
        Assert.Contains("Content=\"Complete Wip\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding CompleteWipCommand}\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Click=\"CompleteWip", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("completeWipUrl", xaml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("x:Name=\"CompleteWipLeft\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding CompleteWipAnswer, Mode=OneWay", xaml, StringComparison.Ordinal);
        Assert.Contains("Content=\"Abort Wip\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Command=\"{Binding AbortWipCommand}\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Click=\"AbortWip", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"AbortWipLeft\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding AbortWipAnswer, Mode=OneWay", xaml, StringComparison.Ordinal);
        var wipXaml = xaml[xaml.IndexOf("x:Name=\"StartWipLeft\"", StringComparison.Ordinal)..];
        Assert.Equal(4, CountOccurrences(wipXaml, "MinHeight=\"72\""));
        Assert.Equal(4, CountOccurrences(wipXaml, "MaxHeight=\"72\""));
        Assert.DoesNotContain("MinHeight", getInfoBox, StringComparison.Ordinal);
        Assert.DoesNotContain("MaxHeight", getInfoBox, StringComparison.Ordinal);
        Assert.Contains("startWipUrl", pluginJson, StringComparison.Ordinal);
        Assert.Contains("autoAssembleWipUrl", pluginJson, StringComparison.Ordinal);
        Assert.Contains("completeWipUrl", pluginJson, StringComparison.Ordinal);
        Assert.DoesNotContain("abortWipUrl", pluginJson, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("StartWipUrl", viewModel, StringComparison.Ordinal);
        Assert.Contains("AutoAssembleWipUrl", viewModel, StringComparison.Ordinal);
        Assert.Contains("CompleteWipUrl", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("AbortWipUrl", viewModel, StringComparison.Ordinal);
        Assert.Contains("HttpMethod.Post", client, StringComparison.Ordinal);
        Assert.Contains("StartWipAsync", client, StringComparison.Ordinal);
        Assert.Contains("AutoAssembleWipAsync", client, StringComparison.Ordinal);
        Assert.Contains("CompleteWipAsync", client, StringComparison.Ordinal);
        var autoStart = client.IndexOf("public async Task<JemsHttpResult> AutoAssembleWipAsync", StringComparison.Ordinal);
        var completeStart = client.IndexOf("public async Task<JemsHttpResult> CompleteWipAsync", StringComparison.Ordinal);
        var autoAssembleClient = client[autoStart..completeStart];
        Assert.DoesNotContain("BuildStartWipBody", autoAssembleClient, StringComparison.Ordinal);
        Assert.DoesNotContain("resourceName", autoAssembleClient, StringComparison.Ordinal);
        Assert.DoesNotContain("StringContent", autoAssembleClient, StringComparison.Ordinal);
        var completeClient = client[completeStart..];
        Assert.Contains("BuildCompleteWipBody", completeClient, StringComparison.Ordinal);
        Assert.DoesNotContain("resourceName", completeClient, StringComparison.Ordinal);
        Assert.DoesNotContain("AbortWipUrl", client, StringComparison.Ordinal);
        Assert.DoesNotContain("RouteStep", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("InQueueRouteStepName", xaml, StringComparison.Ordinal);
        var gate = File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems", "JemsStationGate.cs"));
        Assert.Contains("HMI_UnitReady", gate, StringComparison.Ordinal);
        Assert.Contains("HMI_UnitNotReady", gate, StringComparison.Ordinal);
        Assert.Contains("GetWipInformationAsync", gate, StringComparison.Ordinal);
        Assert.Contains("ClassifyGetInfoPopup", gate, StringComparison.Ordinal);
        Assert.Contains("ScanTimeoutPopup", gate, StringComparison.Ordinal);
        Assert.Contains("GetInfoTimeoutPopup", gate, StringComparison.Ordinal);
        Assert.Contains("RouteStepTimeoutPopup", gate, StringComparison.Ordinal);
        Assert.Contains("StartWipAsync", gate, StringComparison.Ordinal);
        Assert.Contains("AutoAssembleWipAsync", gate, StringComparison.Ordinal);
        Assert.Contains("CompleteWipAsync", gate, StringComparison.Ordinal);
        Assert.Contains("SkipJems", gate, StringComparison.Ordinal);
        Assert.Contains("ScrewOverlayGpbo.SuccessActive", gate, StringComparison.Ordinal);
        Assert.Contains("ScrewOverlayLayout.Count", gate, StringComparison.Ordinal);
        var completeBody = File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems", "JemsConfiguration.cs"));
        Assert.Contains("isSingleWipMode", completeBody, StringComparison.Ordinal);
        Assert.Contains("Screw_{n}_Torque", completeBody, StringComparison.Ordinal);
        Assert.Contains("Screw_{n}_Angle", completeBody, StringComparison.Ordinal);
        Assert.DoesNotContain("depthMm", completeBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Final Insertion", completeBody, StringComparison.Ordinal);
        var readyWrite = gate.IndexOf("[PlcLogicalKeys.ScannerUnitReady] = true", StringComparison.Ordinal);
        var startWip = gate.LastIndexOf("StartWipAsync", StringComparison.Ordinal);
        Assert.True(readyWrite >= 0 && startWip > readyWrite);
        Assert.Contains("TryFindWipId", gate, StringComparison.Ordinal);
        Assert.Contains("GetTokenAsync", gate, StringComparison.Ordinal);
        Assert.DoesNotContain("SignInAsync", gate, StringComparison.Ordinal);
        Assert.DoesNotContain("Convert.ToBase64String", gate, StringComparison.Ordinal);
        Assert.DoesNotContain("AuthenticationHeaderValue", gate, StringComparison.Ordinal);
        Assert.DoesNotContain("HMI_BOLT_TRACKER", gate, StringComparison.Ordinal);
        Assert.DoesNotContain("MessageBox", gate, StringComparison.Ordinal);
        Assert.Contains("ShowUnitNotReady", gate, StringComparison.Ordinal);
        Assert.Contains("StopStationAsync", gate, StringComparison.Ordinal);
        Assert.DoesNotContain("DashboardViewModel", gate, StringComparison.Ordinal);
        var promptUi = File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems.Ui", "MessageBoxJemsPrompt.cs"));
        Assert.Contains("Unit Not Ready for this station", File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems", "JemsViewModel.cs")), StringComparison.Ordinal);
        Assert.Contains("FontSize = 40", promptUi, StringComparison.Ordinal);
        Assert.Contains("0xE8, 0x5D, 0x4C", promptUi, StringComparison.Ordinal);
        Assert.Contains("window.Show()", promptUi, StringComparison.Ordinal);
        Assert.DoesNotContain("ShowDialog", promptUi, StringComparison.Ordinal);
        var session = File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems", "JemsUserSession.cs"));
        Assert.Contains("FromHours(10)", session, StringComparison.Ordinal);
        Assert.Contains("SignInAsync", session, StringComparison.Ordinal);
        Assert.DoesNotContain("MessageBox", session, StringComparison.Ordinal);
        Assert.DoesNotContain("WriteAllText", session, StringComparison.Ordinal);
        Assert.DoesNotContain("JemsConfigStore.Save", session, StringComparison.Ordinal);
        Assert.Contains("SignInAtStartupAsync", File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems", "JemsToolModule.cs")), StringComparison.Ordinal);
        Assert.Contains("JemsPrompts.Current", File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems.Ui", "JemsViewFactory.cs")), StringComparison.Ordinal);
        Assert.Contains("HMI_UnitReady", hmiJson, StringComparison.Ordinal);
        Assert.Contains("\"key\": \"scanner.unitReady\", \"cipTag\": \"HMI_UnitReady\", \"type\": \"BOOL\", \"elements\": 1, \"pulseMs\": 3000", hmiJson, StringComparison.Ordinal);
        Assert.Contains("\"key\": \"scanner.unitNotReady\", \"cipTag\": \"HMI_UnitNotReady\", \"type\": \"BOOL\", \"elements\": 1, \"pulseMs\": 200", hmiJson, StringComparison.Ordinal);
        Assert.Contains("HMI_UnitNotReady", hmiJson, StringComparison.Ordinal);
        Assert.Contains("ScannerUnitReadyPulseMs = 3000", File.ReadAllText(Path.Combine(root, "src", "UrHmi.Domain", "Plc", "PlcTagMap.cs")), StringComparison.Ordinal);
        Assert.Contains("MessageBox.Show(message)", File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.Jems.Ui", "MessageBoxJemsPrompt.cs")), StringComparison.Ordinal);
        Assert.Contains("UserTokenCookieName", client, StringComparison.Ordinal);
        Assert.Contains("UseCookies = false", client, StringComparison.Ordinal);
        Assert.DoesNotContain("UseCookies = true", client, StringComparison.Ordinal);
        Assert.Contains("TryAddWithoutValidation", client, StringComparison.Ordinal);
        Assert.Contains("FormatUserTokenCookie", client, StringComparison.Ordinal);
        Assert.Contains("ParseUserTokenValue", client, StringComparison.Ordinal);
        Assert.DoesNotContain("QuoteIfNeeded", client, StringComparison.Ordinal);
        Assert.DoesNotContain("Uri.EscapeDataString", client, StringComparison.Ordinal);
        Assert.Contains("FormatGetInfoError", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("BQAAAAd", client, StringComparison.Ordinal);
        Assert.DoesNotContain("BQAAAAd", viewModel, StringComparison.Ordinal);
        Assert.Contains("AuthenticationHeaderValue", client, StringComparison.Ordinal);
        Assert.Contains("Mode=OneWay", xaml, StringComparison.Ordinal);
        Assert.Contains("Height=\"Auto\"", xaml, StringComparison.Ordinal);
        Assert.Contains("VerticalAlignment=\"Top\"", xaml, StringComparison.Ordinal);
        var signInXaml = xaml[..xaml.IndexOf("Text=\"SN\"", StringComparison.Ordinal)];
        Assert.DoesNotContain("ActualHeight", signInXaml, StringComparison.Ordinal);
        Assert.DoesNotContain("MinHeight", signInXaml, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(root, "plugins", "UrHmi.Tools.Jems", "StubJemsAuthClient.cs")));
    }

    [Fact]
    public void Plugin_lives_outside_src()
    {
        var root = FindRepoRoot();
        Assert.True(File.Exists(Path.Combine(root, "plugins", "UrHmi.Tools.Jems", "UrHmi.Tools.Jems.csproj")));
        Assert.True(File.Exists(Path.Combine(root, "plugins", "UrHmi.Tools.Jems.Ui", "UrHmi.Tools.Jems.Ui.csproj")));
        Assert.False(File.Exists(Path.Combine(root, "src", "UrHmi.Tools.Jems", "UrHmi.Tools.Jems.csproj")));
        Assert.False(Directory.Exists(Path.Combine(root, "src", "UrHmi.Tools.Jems.Ui")));
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "UrHmi.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate UrHmi.slnx from " + AppContext.BaseDirectory);
    }
}
