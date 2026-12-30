# GPU OLED Monitor

## Two-column dashboard for Windows

This fork adds an optional 128 × 40 layout for the Apex Pro TKL. CPU and NVIDIA GPU temperatures appear above their respective usage percentages. A new TIDAL track temporarily replaces both columns with its title and artist. Double-click the tray icon to set the duration from 1 to 600 seconds.

Run the dashboard by itself. Stop the original GPU monitor daemon and disable TIDAL's own GameSense output to prevent competing updates. The original Python GUI and daemon are still available separately.

### Build and run

1. Install the .NET Framework 4.8 targeting pack and Windows 10 or 11 SDK. Use 64-bit Windows with SteelSeries Engine or GG running and an NVIDIA driver that supplies NVML.
2. In PowerShell, run `.\dashboard\build.ps1` from the repository root.
3. Launch `python main.py --dashboard` or run `dashboard\ApexOLED.exe` directly. Keep the executable in a writable folder so it can save the track duration in `seconds.txt`.
4. Run `dashboard\ApexOLED.exe preview` to render a local snapshot next to the executable. The dashboard reads CPU utilization from Windows and GPU index 0 from NVML. It detects TIDAL through Windows media sessions. The screen refreshes about once per second.

### Optional Ryzen CPU temperature

The display shows dashes when the reader is unavailable or its sample is older than eight seconds. AMD metrics logging, WinRing0 and HWiNFO are unnecessary.

* Obtain the [AMD Ryzen Master Monitoring SDK](https://www.amd.com/en/developer/ryzen-master-monitoring-sdk.html) and compatible AMD driver separately. The SDK headers, drivers and binaries are excluded from this repository. Tested with SDK 3.1.1.5478 on a Ryzen 9 7950X.
* In the dashboard folder, set `$env:AMD_HEADERS` to the directory containing `ICPUEx.h`, `IDeviceManager.h` and `IPlatform.h`. Run `.\build-ryzen.cmd` with Visual Studio x64 C++ build tools installed.
* Put the built `Ryzen.exe` and the matching signed AMD x64 `Platform.dll` and `Device.dll` in `C:\Program Files\ApexOLED`. Only administrators should be able to modify this directory. The tray command **Start Ryzen reader (admin)** requests elevation for the reader alone.
* For automatic startup, use Task Scheduler with an interactive trigger at your own sign-in and highest privileges for the protected reader. Run the dashboard at ordinary user privileges. To disable the reader, stop its task and remove its sign-in trigger. The reader runs until stopped or signed out, independently of the tray app.

The helper samples every two seconds and publishes one temperature and timestamp in session-local shared memory. It accepts no commands and writes no sensor logs. The dashboard sends the rendered pixels or track text only to the loopback GameSense endpoint.

## Original project


Display live GPU stats on the SteelSeries Apex Pro Gen3 OLED — a tiny replacement for the on-keyboard stats app that SteelSeries pulled due to WinRing0 vulns. This utilizes existing stats, doesn't use WinRing0 and requires no other third party programs running. It also offers a convenient GUI for quick customisation.

Single `.exe`. No HWiNFO. No INI editing. Pick your stats, click run.

## Features

- Live GPU stats pushed to the keyboard's OLED via the SteelSeries GameSense SDK
- Inline icons per stat (`° GPU 32°C`, `⚡ PWR 65.2W`, …)
- Two-page cycling — show up to four stats, alternating between pages
- Clean configuration GUI with a live OLED preview
- **Threshold warnings** — frameless always-on-top desktop popups when GPU temperature or power draw exceeds your configured limits (default 80°C / 600W). Position is remembered.
- One-click "Run at login" (registers under the user-scope Windows autostart key — no admin, no scheduled task)
- NVIDIA (NVML) and AMD (ADL / ADL2 PMLogData) support
- Resilient to SteelSeries Engine restarts (port rotation handled automatically)

## Available stats

**GPU** — temperature, power draw, usage %, VRAM used, VRAM %, fan %, core clock, memory clock
**System** — CPU usage %, RAM usage %, RAM used

CPU temperature isn't available for now — reading it would require integration with HWInfo Stats. If you need CPU temp or other stats not available from nvml, [HWiNFO-SteelSeries](https://github.com/ForbesGRyan/HWiNFO-SteelSeries) covers that path well. This was primarily built as a GPU monitoring display for temp and power draw.

## Requirements

- Windows 10 / 11
- [SteelSeries GG](https://steelseries.com/gg) installed and running
- A SteelSeries keyboard with a 128x40 OLED (built and tested on Apex Pro Gen3; other Apex Pro / TKL models likely work)
- An NVIDIA or AMD GPU with current drivers

## Quick start

1. Download `GPU-OLED-Monitor.exe` from the [Releases](../../releases) page
2. Put it anywhere — `config.json` and logs get created next to it
3. Double-click to open the config GUI
4. Pick the stats for line 1, line 2 (and optionally cycling Page 2)
5. Click **Start monitor**, optionally toggle **Run at login**

## Configuration

The GUI saves to `config.json` next to the executable. You can edit it by hand if you prefer:

```json
{
  "line1": "gpu_temp",
  "line2": "gpu_power",
  "alt_line1": "gpu_util",
  "alt_line2": "ram_pct",
  "cycle_enabled": true,
  "cycle_seconds": 4,
  "gpu_id": "auto",

  "temp_warning_enabled": false,
  "temp_warning_threshold": 80,
  "overlay_x": 100,
  "overlay_y": 100,

  "power_warning_enabled": false,
  "power_warning_threshold": 600,
  "power_overlay_x": 100,
  "power_overlay_y": 210
}
```

`gpu_id` is `"auto"` by default, or `"nvidia:0"` / `"amd:1"` to pin a specific card.

## Threshold warnings

When enabled, a frameless always-on-top popup appears whenever the relevant metric exceeds its threshold, and disappears once it drops a couple of degrees/watts below (hysteresis to avoid flicker). Each popup is independent and draggable — its position is saved to `config.json` and restored on the next launch.

- **Temp** — defaults to **80 °C**. Useful as an early-warning if airflow gets blocked or fan curves stop responding.
- **Power draw** — defaults to **600 W**, the rated limit of the 12VHPWR connector. Particularly relevant on cards like the RTX 5090 that can transiently spike past it; pairing the warning with the OLED makes it visible whether your eyes are on the keyboard or the desktop.

Both warnings only fire while the daemon is running — same lifecycle as the OLED stat push. Toggle them on/off in the GUI's *Warnings* card.

## AMD support

The AMD backend is implemented against AMD's published ADL SDK but **untested without an AMD card**. The flow per sensor:

1. Try ADL2 `PMLogData` (modern, covers RDNA1+)
2. Fall back to legacy Overdrive 5 / 6 calls (Polaris/Vega era)
3. If neither responds, the GUI shows `N/A` for that stat and continues

If you have an AMD GPU and a sensor reads wrong, [open an issue](../../issues) with your GPU model and which value's off — easy to fix once we know what your card reports.

## Building from source

```bash
git clone https://github.com/<your-username>/gpu-oled-monitor
cd gpu-oled-monitor
python -m pip install -r requirements.txt
python main.py            # GUI
python main.py --daemon   # daemon (what the GUI launches)
```

Bundle a single `.exe`:

```bash
python -m PyInstaller --noconfirm --noconsole --onefile --name "GPU-OLED-Monitor" --collect-data customtkinter main.py
```

## Project layout

| File | Purpose |
|------|---------|
| `main.py` | Entry point: dispatches to GUI or daemon based on `--daemon` flag |
| `config_app.py` | customtkinter GUI |
| `gpu_oled.py` | Daemon that polls stats, pushes to GameSense, and hosts warning overlays |
| `gpu_backend.py` | NVIDIA + AMD vendor abstraction |
| `overlay.py` | Frameless always-on-top warning popup |
| `stats.py` | Available stat formatters and the inline-icon palette |
| `config.json` | User config (lines, cycle, gpu_id, warning thresholds & positions) |

## Credits

- SteelSeries — [GameSense SDK](https://github.com/SteelSeries/gamesense-sdk)
- NVIDIA — `pynvml` / NVML
- AMD — published ADL SDK headers
- [customtkinter](https://github.com/TomSchimansky/CustomTkinter), [psutil](https://github.com/giampaolo/psutil), [requests](https://github.com/psf/requests), [PyInstaller](https://pyinstaller.org)

## License

MIT — see [LICENSE](LICENSE).

made by jordanfromnz for all the people who bought a keyboard mainly for this purpose only to have the app go missing :D
