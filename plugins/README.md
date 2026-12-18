# Tool plugins

Each tooling type is a separate assembly (`UrHmi.Tools.<Name>`) loaded at runtime from the app `plugins/` output folder.

The core solution must not add a `ProjectReference` to a concrete tool project. `UrHmi.App` copies nothing by name; each plugin copies its own DLL into the app output after build.

This cell ships `UrHmi.Tools.Screwdriver` (atornillado logic and ViewModel) plus `UrHmi.Tools.Screwdriver.Ui` (WPF view factory), `UrHmi.Tools.DataMan` plus `UrHmi.Tools.DataMan.Ui` for the Cognex DM80-D2A48A over TCP Telnet, `UrHmi.Tools.Jems` plus `UrHmi.Tools.Jems.Ui` for JEMS sign-in, and `UrHmi.Tools.ScrewingDatabase` plus `UrHmi.Tools.ScrewingDatabase.Ui` for the Screwing Database log. They load in one plugin context so the DataTemplate key matches the ViewModel type. Tool Management, the JEMS workspace, and the Screwing Database workspace host the view from `IToolViewFactory.CreateView`. Enable them with `tools.enabled` / `tools.selectedId` in `hmi.json`. A plugin that fails to load raises an application alarm and does not take down the HMI.

SpinBridge config lives in the plugin’s `screwdriver.json` (IP `192.168.37.9`, OPC UA `opc.tcp://192.168.37.9:4840`, dashboard HTTP `:80`). That address is not a secret and must not go in `hmi.json` or `ISecretStore`. The plugin probes OPC UA on 4840 and nearby ports, then falls back to the Spin Dashboard HTTP/API on port 80 if OPC is closed. LatestResult final torque (Nm) and final angle (°) map onto the screwdriver UI with Live / Stale / Unavailable. Those values are not UR or PLC tags. Atornillado shows the last OPC UA error.

DataMan config lives in `dataman.json` (`tcp.host` **192.168.111.6**, port **23**). Trigger writes `||>TRIGGER ON` then CR LF and reads until LF or timeout (not CR-only); command echo is stripped. Each 0→1 of `HMI_BOLT_TRACKER` (`process.bolt`) requests a scan; Tools still has a manual Trigger. Port hard-defaults to 23. Core does not open `SerialPort`. Host and port are shown (and can be changed) in Settings.

JEMS sign-in lives in `jems.json`: empty `user` / `password` placeholders and `signInUrl` (default `https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/user/signin`). Edit user, password, and URL in that file only — the HMI fields are read-only. The JEMS workspace is a left column (User, Password, **Log In**) and a read-only Answer box whose bottom aligns with Log In. Log In GETs `signInUrl` with HTTP Basic Auth and shows the response body. TLS validation stays on. Do not log the password.

Screwing Database is a dedicated workspace tab: one row per DataMan SN, columns SN + Screw 1–17. Each screw cell is Torque (Nm), Angle (°), Final Insertion Depth (mm) from Spin, latched the same way as the Dashboard overlay (`HMI_BOLT_TRACKER` 1–17). The log is read-only and scrolls horizontally. Cell logic stays in `UrHmi.Tools.ScrewingDatabase`; core does not reference the plugin.
