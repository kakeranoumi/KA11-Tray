# KA11 Tray — FiiO KA11 Balance

Windows tray utility for independent left/right volume and balance of the FiiO KA11 USB DAC. Select the tray icon for the control panel; use the sliders, L/both/R buttons, or mouse wheel in each channel row. Configure the wheel step (0.1–3 dB); Shift + wheel uses 0.1 dB. Preferences and panel position are stored locally under %LOCALAPPDATA%\KA11 Balance.

Requirements: Windows 10/11 with .NET Framework 4.x and a connected, active stereo FiiO KA11. No admin rights or network access are required. The utility targets the KA11 endpoint; it does not replace its driver.

Launch KA11-Balance.exe. Right-click the tray icon to exit. The optional argument /tray starts without opening the panel.

## Build from source (PowerShell)
```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /debug- /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll /out:KA11-Balance.exe KA11-Balance.cs
```

The included unsigned EXE was compiled from the included source. Build succeeded; hardware behavior was not retested during packaging.
