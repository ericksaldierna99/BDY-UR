# Tool plugins

Each tooling type is a separate assembly (`UrHmi.Tools.<Name>`) loaded at runtime from the app `plugins/` output folder.

The core solution must not add a `ProjectReference` to a concrete tool project. `UrHmi.App` copies nothing by name; each plugin copies its own DLL into the app output after build.

This cell ships `UrHmi.Tools.Screwdriver` (atornillado logic and ViewModel) plus `UrHmi.Tools.Screwdriver.Ui` (WPF view factory), and `UrHmi.Tools.DataMan` plus `UrHmi.Tools.DataMan.Ui` for the Cognex DM80-D2A48A on COM3. Both load in one plugin context so the DataTemplate key matches the ViewModel type. Tool Management hosts the view from `IToolViewFactory.CreateView`. Enable them with `tools.enabled` / `tools.selectedId` in `hmi.json`. A plugin that fails to load raises an application alarm and does not take down the HMI.

SpinBridge config lives in the plugin’s `screwdriver.json` (IP `10.42.0.1`, OPC UA `opc.tcp://10.42.0.1:4840`, dashboard HTTP `:80`). That address is not a secret and must not go in `hmi.json` or `ISecretStore`. The plugin probes OPC UA on 4840 and nearby ports, then falls back to the Spin Dashboard HTTP/API on port 80 if OPC is closed on the hotspot. LatestResult final torque (Nm) and final angle (°) map onto the screwdriver UI with Live / Stale / Unavailable. Those values are not UR or PLC tags. Atornillado shows the last OPC UA error.

DataMan config lives in `dataman.json` (`portName` COM3, 115200 8N1). Serial trigger ON `+`+CR, read-until-CR, then OFF `-`+CR stay in the plugin (Setup Tool Custom Commands). Core does not open `SerialPort`. The COM port is also shown (and can be changed) in Settings.
