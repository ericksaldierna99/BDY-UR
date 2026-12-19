using System.Text.Json;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Process;
using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Tests;

public sealed class JemsConfigStoreTests
{
    [Fact]
    public void Default_is_empty_credentials_and_the_cell_sign_in_url()
    {
        var configuration = JemsConfiguration.CreateDefault();

        Assert.Equal(string.Empty, configuration.User);
        Assert.Equal(string.Empty, configuration.Password);
        Assert.Equal(JemsConfiguration.DefaultSignInUrl, configuration.SignInUrl);
        Assert.Equal(JemsConfiguration.DefaultGetWipUrl, configuration.GetWipUrl);
        Assert.Equal(JemsConfiguration.DefaultStartWipUrl, configuration.StartWipUrl);
        Assert.Equal(JemsConfiguration.DefaultAutoAssembleWipUrl, configuration.AutoAssembleWipUrl);
        Assert.Equal(JemsConfiguration.DefaultCompleteWipUrl, configuration.CompleteWipUrl);
        Assert.Equal(JemsConfiguration.DefaultRouteStep, configuration.RouteStep);
        Assert.Equal("SCREW ASSY 10", configuration.RouteStep);
        Assert.Contains("GetWipInformationBySerialNumber", configuration.GetWipUrl, StringComparison.Ordinal);
        Assert.Contains("SiteName=St.%20Petersburg", configuration.GetWipUrl, StringComparison.Ordinal);
        Assert.Empty(configuration.Validate());
    }

    [Fact]
    public void Round_trip_keeps_empty_credentials_and_the_sign_in_url()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            JemsConfigStore.Save(JemsConfiguration.CreateDefault(), path);
            var loaded = JemsConfigStore.LoadOrCreate(directory);
            var json = File.ReadAllText(path);

            Assert.Equal(string.Empty, loaded.User);
            Assert.Equal(string.Empty, loaded.Password);
            Assert.Equal(JemsConfiguration.DefaultSignInUrl, loaded.SignInUrl);
            Assert.Equal(JemsConfiguration.DefaultGetWipUrl, loaded.GetWipUrl);
            Assert.Equal(JemsConfiguration.DefaultStartWipUrl, loaded.StartWipUrl);
            Assert.Equal(JemsConfiguration.DefaultAutoAssembleWipUrl, loaded.AutoAssembleWipUrl);
            Assert.Equal(JemsConfiguration.DefaultCompleteWipUrl, loaded.CompleteWipUrl);
            Assert.Equal(JemsConfiguration.DefaultRouteStep, loaded.RouteStep);
            Assert.Contains("\"user\"", json, StringComparison.Ordinal);
            Assert.Contains("\"password\"", json, StringComparison.Ordinal);
            Assert.Contains("\"signInUrl\"", json, StringComparison.Ordinal);
            Assert.Contains("\"getWipUrl\"", json, StringComparison.Ordinal);
            Assert.Contains("\"startWipUrl\"", json, StringComparison.Ordinal);
            Assert.Contains("\"autoAssembleWipUrl\"", json, StringComparison.Ordinal);
            Assert.Contains("\"completeWipUrl\"", json, StringComparison.Ordinal);
            Assert.Contains("{WipId}", json, StringComparison.Ordinal);
            Assert.Contains("/autoAssemble", json, StringComparison.Ordinal);
            Assert.Contains("/complete", json, StringComparison.Ordinal);
            Assert.Contains("\"RouteStep\"", json, StringComparison.Ordinal);
            Assert.Contains("SCREW ASSY 10", json, StringComparison.Ordinal);
            Assert.Contains(JemsConfiguration.DefaultSignInUrl, json, StringComparison.Ordinal);
            Assert.DoesNotContain("testSn", json, StringComparison.OrdinalIgnoreCase);
            using var document = JsonDocument.Parse(json);
            Assert.Equal(JemsConfiguration.DefaultGetWipUrl, document.RootElement.GetProperty("getWipUrl").GetString());
            Assert.Equal(JemsConfiguration.DefaultStartWipUrl, document.RootElement.GetProperty("startWipUrl").GetString());
            Assert.Equal(JemsConfiguration.DefaultAutoAssembleWipUrl, document.RootElement.GetProperty("autoAssembleWipUrl").GetString());
            Assert.Equal(JemsConfiguration.DefaultCompleteWipUrl, document.RootElement.GetProperty("completeWipUrl").GetString());
            Assert.False(document.RootElement.TryGetProperty("testSn", out _));
            Assert.False(document.RootElement.TryGetProperty("UserToken", out _));
            Assert.False(document.RootElement.TryGetProperty("token", out _));
            Assert.False(JemsConfigStore.ContainsRejectedSensitiveProperty(document.RootElement, out _));
            Assert.True(SensitiveConfigurationKeys.IsSensitive("password"));
            Assert.True(SensitiveConfigurationKeys.IsSensitive("token"));
            Assert.False(SensitiveConfigurationKeys.IsSensitive("signInUrl"));
            Assert.False(SensitiveConfigurationKeys.IsSensitive("getWipUrl"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Loads_user_password_and_sign_in_url_from_json()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            File.WriteAllText(
                path,
                """{"user":"cell-user","password":"local-only","signInUrl":"https://jems.example.test/api/user/signin"}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal("cell-user", loaded.User);
            Assert.Equal("local-only", loaded.Password);
            Assert.Equal("https://jems.example.test/api/user/signin", loaded.SignInUrl);
            Assert.Equal(JemsConfiguration.DefaultGetWipUrl, loaded.GetWipUrl);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Loads_getwipurl_from_json_without_testsn()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            File.WriteAllText(
                path,
                """{"user":"alice","password":"s3cret","signInUrl":"https://jems.example.test/signin","getWipUrl":"https://jems.example.test/wip?SiteName=X&SerialNumber="}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal("https://jems.example.test/wip?SiteName=X&SerialNumber=", loaded.GetWipUrl);
            Assert.Equal(JemsConfiguration.DefaultStartWipUrl, loaded.StartWipUrl);
            Assert.DoesNotContain("testSn", File.ReadAllText(path), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Loads_routestep_from_json()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            File.WriteAllText(
                path,
                """{"user":"","password":"","signInUrl":"https://jems.example.test/signin","getWipUrl":"https://jems.example.test/wip?SerialNumber=","RouteStep":"CELL STEP"}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal("CELL STEP", loaded.RouteStep);
            Assert.Equal(string.Empty, loaded.User);
            Assert.Equal(string.Empty, loaded.Password);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void File_with_token_falls_back_to_defaults()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            File.WriteAllText(
                path,
                """{"user":"cell-user","password":"","signInUrl":"https://jems.example.test/api/user/signin","token":"nope"}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal(string.Empty, loaded.User);
            Assert.Equal(string.Empty, loaded.Password);
            Assert.Equal(JemsConfiguration.DefaultSignInUrl, loaded.SignInUrl);
            Assert.Equal(JemsConfiguration.DefaultGetWipUrl, loaded.GetWipUrl);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Missing_or_invalid_sign_in_url_uses_the_default()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            File.WriteAllText(path, """{"user":"cell-user","password":"","signInUrl":"not-a-url"}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal("cell-user", loaded.User);
            Assert.Equal(JemsConfiguration.DefaultSignInUrl, loaded.SignInUrl);
            Assert.Equal(JemsConfiguration.DefaultGetWipUrl, loaded.GetWipUrl);
            Assert.Equal(JemsConfiguration.DefaultStartWipUrl, loaded.StartWipUrl);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Loads_startwipurl_from_json()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            File.WriteAllText(
                path,
                """{"user":"","password":"","signInUrl":"https://jems.example.test/signin","getWipUrl":"https://jems.example.test/wip?SerialNumber=","startWipUrl":"https://jems.example.test/api/Wips/{WipId}/start"}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal("https://jems.example.test/api/Wips/{WipId}/start", loaded.StartWipUrl);
            Assert.Equal(JemsConfiguration.DefaultAutoAssembleWipUrl, loaded.AutoAssembleWipUrl);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Loads_autoassemblewipurl_from_json()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            File.WriteAllText(
                path,
                """{"user":"","password":"","signInUrl":"https://jems.example.test/signin","getWipUrl":"https://jems.example.test/wip?SerialNumber=","autoAssembleWipUrl":"https://jems.example.test/api/Wips/{WipId}/autoAssemble"}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal("https://jems.example.test/api/Wips/{WipId}/autoAssemble", loaded.AutoAssembleWipUrl);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Loads_completewipurl_from_json()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            File.WriteAllText(
                path,
                """{"user":"","password":"","signInUrl":"https://jems.example.test/signin","getWipUrl":"https://jems.example.test/wip?SerialNumber=","completeWipUrl":"https://jems.example.test/api/Wips/{WipId}/complete"}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal("https://jems.example.test/api/Wips/{WipId}/complete", loaded.CompleteWipUrl);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void WithSerialNumber_replaces_query_and_keeps_sitename()
    {
        var url = JemsConfiguration.WithSerialNumber(JemsConfiguration.DefaultGetWipUrl, "SN 1");

        Assert.Equal(
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/GetWipInformationBySerialNumber?SiteName=St.%20Petersburg&SerialNumber=SN%201",
            url);
    }

    [Fact]
    public void WithSerialNumber_uses_current_sn_hyphens_and_empty_serialnumber_equals()
    {
        const string sn = "S40726-07A02121C-AA";
        const string expected =
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/GetWipInformationBySerialNumber?SiteName=St.%20Petersburg&SerialNumber=S40726-07A02121C-AA";

        Assert.Equal(expected, JemsConfiguration.WithSerialNumber(JemsConfiguration.DefaultGetWipUrl, sn));
        Assert.Equal(
            expected,
            JemsConfiguration.WithSerialNumber(
                JemsConfiguration.DefaultGetWipUrl + "OLD",
                sn));

        var withoutSerial =
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/GetWipInformationBySerialNumber?SiteName=St.%20Petersburg";
        Assert.Equal(expected, JemsConfiguration.WithSerialNumber(withoutSerial, sn));

        var first = JemsConfiguration.WithSerialNumber(JemsConfiguration.DefaultGetWipUrl, "FIRST");
        var second = JemsConfiguration.WithSerialNumber(JemsConfiguration.DefaultGetWipUrl, sn);
        Assert.NotEqual(first, second);
        Assert.Equal(expected, second);
    }

    [Fact]
    public void WithWipId_substitutes_placeholder_and_keeps_host()
    {
        Assert.Equal(
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/7249423/start",
            JemsConfiguration.WithWipId(JemsConfiguration.DefaultStartWipUrl, "7249423"));
        Assert.Equal(
            "https://jems.example.test/api/Wips/99/start",
            JemsConfiguration.WithWipId("https://jems.example.test/api/Wips/{WipId}/start", "99"));
        Assert.Equal(
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/7249423/autoAssemble",
            JemsConfiguration.WithWipId(JemsConfiguration.DefaultAutoAssembleWipUrl, "7249423"));
        Assert.Equal(
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/7249423/complete",
            JemsConfiguration.WithWipId(JemsConfiguration.DefaultCompleteWipUrl, "7249423"));
    }

    [Fact]
    public void BuildStartWipBody_uses_number_when_digits_else_string()
    {
        Assert.Equal("""{"wipId":7249423,"resourceName":"screw"}""", JemsConfiguration.BuildStartWipBody("7249423"));
        Assert.Equal("""{"wipId":"WIP-77","resourceName":"screw"}""", JemsConfiguration.BuildStartWipBody("WIP-77"));
        Assert.Equal("screw", JemsConfiguration.StartWipResourceName);
    }

    [Fact]
    public void BuildCompleteWipBody_uses_number_when_digits_else_string()
    {
        using var numeric = JsonDocument.Parse(JemsConfiguration.BuildCompleteWipBody("7249423"));
        Assert.Equal(7249423, numeric.RootElement.GetProperty("wipId").GetInt64());
        using var text = JsonDocument.Parse(JemsConfiguration.BuildCompleteWipBody("WIP-77"));
        Assert.Equal("WIP-77", text.RootElement.GetProperty("wipId").GetString());
        Assert.DoesNotContain("resourceName", JemsConfiguration.BuildCompleteWipBody("7249423"), StringComparison.Ordinal);
    }

    [Fact]
    public void BuildCompleteWipBody_includes_single_wip_mode_and_torque_angle_measurements()
    {
        var screws = new (double TorqueNm, double AngleDeg)[17];
        screws[0] = (5.4, 83.1);
        screws[16] = (4.68, 217.2);
        var json = JemsConfiguration.BuildCompleteWipBody("7249423", screws, ScrewLimits.CreateDefault());
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.True(root.GetProperty("isSingleWipMode").GetBoolean());
        var measurements = root.GetProperty("measurements");
        Assert.Equal(34, measurements.GetArrayLength());
        Assert.Equal("Screw_1_Torque", measurements[0].GetProperty("measurementLabel").GetString());
        Assert.Equal("5.40", measurements[0].GetProperty("measurementData").GetString());
        Assert.Equal("0.00", measurements[0].GetProperty("lowerLimit").GetString());
        Assert.Equal("10.00", measurements[0].GetProperty("upperLimit").GetString());
        Assert.True(measurements[0].GetProperty("failOnLimits").GetBoolean());
        Assert.Equal("Screw_1_Angle", measurements[1].GetProperty("measurementLabel").GetString());
        Assert.Equal("83.1", measurements[1].GetProperty("measurementData").GetString());
        Assert.Equal("0.0", measurements[1].GetProperty("lowerLimit").GetString());
        Assert.Equal("360.0", measurements[1].GetProperty("upperLimit").GetString());
        Assert.Equal("Screw_17_Torque", measurements[32].GetProperty("measurementLabel").GetString());
        Assert.Equal("4.68", measurements[32].GetProperty("measurementData").GetString());
        Assert.Equal("Screw_17_Angle", measurements[33].GetProperty("measurementLabel").GetString());
        Assert.Equal("217.2", measurements[33].GetProperty("measurementData").GetString());
        Assert.DoesNotContain("depth", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("resourceName", json, StringComparison.Ordinal);
    }
}
