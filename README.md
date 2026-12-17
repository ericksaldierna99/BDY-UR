# UR Robot Interfaz

Windows HMI (WPF, C#, .NET 10) for a Universal Robots UR12e and an Allen-Bradley CompactLogix 1769-L24ER-BB1B.

## Phase 1

Dashboard Server (TCP 29999) and RTDE (TCP 30004, protocol v2) are wired for UR12e PolyScope 5.25.2.

- Live / Stale / Unavailable on process values. A disconnect does not write “robot stopped”.
- Dashboard tiles that have a robot source use controller data. **PLC Connection** is the CompactLogix EtherNet/IP (CIP) session. Station status, UPH, and cycle times stay placeholders until Erick confirms UI mapping.
- Cell PLC is CompactLogix **1769-L24ER-BB1B** at **192.168.37.10**. CIP port **44818**, slot **0**. Replace placeholder CIP tag names in `plc.tagMap` with the cell program tags. An empty `plc.ip` still does not open a socket. No secrets belong in JSON.
- Settings includes connection diagnostics (link, sample age, last error, Test connection, Reconnect).
- Communication alarms increment the Dashboard active-alarm count. Alarm history/CSV is a later phase.
- When Robot Connection is linked (Dashboard or RTDE connected), clicking the tile opens **Robot JOG**: ten Position buttons (colored when a pose is saved), a Save position dialog (save current live TCP/joints, go to the saved pose, stored coordinates, hold 4s to delete), **Initialize robot**, and Enable/Disable freedrive on the same button. Confirmations first. Nothing is sent if the robot is disconnected. Poses persist in `jog-poses.json` (no secrets). Motion uses URScript on 30002 (fallback 30001). Initialize uses Dashboard 5.25 `power on` → wait IDLE (booting complete) → `brake release` → wait RUNNING → safety NORMAL. Freedrive sends a looping `freedrive_mode()` program on 30001 (fallback 30002) so it stays active; the robot must be Remote and powered on. The same button turns it off (`end_freedrive_mode()` + close 30001). Closing Robot JOG drops 30001 immediately and sends `end_freedrive_mode()` in the background so Close stays fast.

Spec section 5.4 is unspecified and has no screen. Program play is not a dedicated control; Station Stop/Reset send Dashboard `stop`.

Cell tooling lives in `plugins/`, not in Domain or Application. This repository includes `UrHmi.Tools.Screwdriver` (atornillado), `UrHmi.Tools.DataMan` (Cognex DM80-D2A48A), and `UrHmi.Tools.Jems` (HTTP Basic sign-in), loaded from the app `plugins/` directory when `tools.enabled` lists them. Core projects do not reference those assemblies. SpinBridge IP `192.168.37.9` is stored in the plugin’s `screwdriver.json` (not a secret). The plugin probes OPC UA at `opc.tcp://192.168.37.9:4840` (and nearby ports) and falls back to the Spin Dashboard HTTP API on port 80 if OPC is unreachable. LatestResult final torque (Nm), final angle (°), and insertion depth (mm) map into the Atornillado UI with Live / Stale / Unavailable. Those values are not taken from the UR or PLC. The Atornillado view shows the last OPC UA error.

Cognex DataMan **DM80-D2A48A** uses TCP Telnet to **192.168.111.6:23** inside the plugin. Trigger writes `||>TRIGGER ON` then CR LF and reads until LF or timeout (CR-only is not required; command echo is stripped). Each **0→1** edge of CompactLogix `HMI_BOLT_TRACKER` (`process.bolt`) requests that same scan; other bolt values do not. Host/port live in `dataman.json` (not a secret) and are shown in Settings next to Robot/PLC; port hard-defaults to 23. Tool Management has host, port, a **manual** Trigger button, and a text box with the last read. Dashboard shows last SN above the PCB image next to Screw # / Spin values. TCP framing stays in the plugin; core binds `IBarcodeTelemetry`.

Dashboard shows the PCB overlay for screws 1–17. Title `Screw #N` comes from CompactLogix `HMI_BOLT_TRACKER` (`process.bolt` in `plc.tagMap`). Live Spin torque / angle / depth sit beside the title. The current screw is yellow; after a Spin result it turns green only when all three values are inside the one global min/max window in Settings (`process.screwLimits`), otherwise red. Pending screws stay grey.

Station **Start** still pulses PLC `button.start` only. **Stop** is grey unless `process.running` is true; it pulses `button.stop` and sends Dashboard Server `stop` to `robot.ip:29999` (connects if the telemetry session is down). **Reset** stays enabled when idle: PLC `button.reset`, Dashboard `stop`, always the initialize sequence, then Home (jog Position `process.homeSlot`, default 1, or `process.home` joints/TCP). No separate Home button.

Default `robot.ip` is `192.168.37.105` (lab UR12e). Default `plc.ip` is `192.168.37.10` (lab CompactLogix). An empty IP does not open sockets.

## Build

Requirements: any .NET 10 SDK (10.0.100 or later) and Windows to run the WPF app. `global.json` pins `10.0.100` with `rollForward: latestMinor` so Visual Studio can use whichever 10.x SDK is installed. The solution targets `net10.0-windows` / x64.

```bash
dotnet restore UrHmi.slnx
dotnet build UrHmi.slnx -c Release
dotnet test UrHmi.slnx -c Release
```

Open `UrHmi.slnx` in Visual Studio 2026 to run `UrHmi.App`.
