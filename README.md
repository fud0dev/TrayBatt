# TrayBatt

**Lightweight, native wireless device battery monitor for Windows 10 and Windows 11.**

TrayBatt displays battery percentages for your wireless peripherals (mice, headsets, keyboards, and controllers) directly on your taskbar, without requiring heavy background suites like Logitech G HUB, Razer Synapse, or Corsair iCUE.

---

## ✨ Key Features

- **Right on Your Taskbar (Multi-Monitor):**
  - Displays clean, minimalist device icons and battery percentages on **every connected monitor**, positioned on the far left of each taskbar by default.
  - **Borderless & Transparent:** blends seamlessly into your Windows taskbar with no box or outline.
  - **Draggable:** click and drag the bar anywhere you like (its position is saved automatically). Right-click → **Snap Taskbar Bars to Left** to return it to the far left on all monitors.
- **Fullscreen Auto-Hide:**
  - Automatically detects fullscreen or borderless games and fullscreen videos, hiding the bar **only on that monitor** so it never gets in the way. It reappears automatically as soon as you exit fullscreen.
- **Automatic Display Realignment:**
  - Listens to Windows display changes so plugging/unplugging a monitor or changing resolution/scaling automatically repositions every bar.
- **Instant Color-Coded Readout:**
  - **Green:** `50%` and above.
  - **Orange:** `20%` to `49%`.
  - **Red:** below `20%`.
  - **Sky Blue (`⚡`):** charging.
- **Clean Flyout Panel:**
  - Left-click the taskbar bar or system tray icon to view all detected devices, their protocol source, and battery bars.
  - Click the **`★`** icon on any device to pin its percentage to the system tray icon.
- **Low-Battery Alerts:**
  - Native Windows toast notifications when any device drops below your chosen threshold (`10%`, `15%`, `20%`, or `30%`), with a 30-minute cooldown to avoid spam.
- **Flexible Settings:**
  - Refresh interval in minutes (`1`, `2`, `5`, `10`, `15`, `30`, `45`, or `60` minutes) plus an instant manual refresh button.
  - Optional **Start automatically with Windows** toggle.
  - Toggle to show or hide the taskbar widget.
- **Ultra-Lightweight & Private:**
  - Single portable native executable with zero telemetry, no internet connection, and minimal RAM usage.

---

## 🎮 Supported Devices & Protocols

TrayBatt queries battery levels directly via native Windows APIs and HID protocols:

| Technology / Brand | Supported Devices |
| :--- | :--- |
| **Logitech (HID++ 2.0)** | Wireless mice, keyboards, and headsets over **Lightspeed**, **Unifying**, **Bolt** receivers, or USB (e.g. *PRO X Superlight*, *PRO X Wireless Gaming Headset*, *G733*, *G305*, *MX Master*, etc.). |
| **Sony PlayStation (HID)** | **DualSense (PS5)**, **DualSense Edge**, and **DualShock 4 (PS4)** controllers, including charging status. |
| **Microsoft Xbox (XInput)** | Up to 4 wireless **Xbox 360 / One / Series** controllers. |
| **Bluetooth / BLE (Windows PnP)** | Standard Bluetooth headsets, mice, keyboards, and accessories that report battery levels to Windows. |

---

## 🚀 Installation & Usage

### Quick Start (Ready-to-Run Executable)
1. Download `TrayBatt.exe` from the **Releases** page (or from the `dist/` folder).
2. Double-click `TrayBatt.exe` — **no installer or external runtime required**.
3. Usage:
   - Your connected devices will appear on the far left of every taskbar.
   - **Left-click** the taskbar bar (or the system tray icon near the clock) to open the flyout panel.
   - Click **`⚙`** to configure the refresh interval, low-battery threshold, Windows auto-start, and taskbar widget visibility.
   - **Right-click** the bar or tray icon for quick actions:
     - **Open TrayBatt:** opens the flyout panel.
     - **Snap Taskbar Bars to Left:** resets all bars to the far left of each monitor.
     - **Refresh Now:** triggers an immediate hardware scan.
     - **Exit:** closes TrayBatt.

> **Where settings are stored:**  
> Preferences and bar coordinates are saved locally at `%LocalAppData%\TrayBatt\settings.ini`.

---

## 🛠️ Build from Source

No Visual Studio or external SDKs required — TrayBatt compiles using the built-in Windows .NET Framework C# compiler (`csc.exe`).

1. Clone or download this repository.
2. Run **`build.bat`** from the project root.
3. The compiled executable will be generated at `dist\TrayBatt.exe` with `assets\TrayBatt.ico` embedded.

---

## 📁 Project Structure

```text
TrayBatt/
├── assets/
│   ├── TrayBatt.ico          # Multi-resolution application icon
│   └── TrayBatt.svg          # Vector source icon
├── docs/                     # GitHub Pages website (https://fud0dev.github.io/TrayBatt/)
├── src/
│   ├── Models/
│   │   └── DeviceBatteryInfo.cs
│   ├── Providers/
│   │   ├── IBatteryProvider.cs
│   │   ├── HidBatteryProvider.cs     # Logitech HID++ 2.0 & Sony DualSense/DS4
│   │   ├── PnpBatteryProvider.cs     # Native Windows Bluetooth / BLE PnP
│   │   └── XInputBatteryProvider.cs  # Xbox wireless controllers
│   ├── Services/
│   │   ├── BatteryMonitorService.cs  # Aggregation, caching & low-battery alerts
│   │   └── SettingsService.cs        # Local settings & Windows startup
│   ├── UI/
│   │   ├── DeviceGlyphRenderer.cs    # Minimalist vector device icons
│   │   ├── FlyoutForm.cs             # Flyout UI & settings panel
│   │   ├── TaskbarBarForm.cs         # Multi-monitor taskbar widget & fullscreen detection
│   │   └── TrayIconRenderer.cs       # Dynamic system tray icon
│   └── Program.cs                    # Entry point, single-instance & display events
├── build.bat                         # One-click build script
├── LICENSE                           # MIT License
└── README.md
```
