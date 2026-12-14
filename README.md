# win10-update-disabler

A lightweight Windows 10 & Windows 11 WPF utility (`UpdateControl`) to disable or re-enable automatic Windows updates.

## How it works

On modern Windows 10/11, disabling services alone is often reverted by `WaaSMedicSvc`. Clicking **Disable** applies three layers together (and **Enable** cleanly reverts them):

1. **Services (`sc.exe`)**: Stops and disables `wuauserv` (Windows Update) and `UsoSvc` (Update Orchestrator Service).
2. **Group Policy Registry**: Sets `NoAutoUpdate = 1` and `AUOptions = 2` under `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU`.
3. **Update Pause Keys**: Sets `PauseUpdatesExpiryTime`, `PauseFeatureUpdatesEndTime`, and `PauseQualityUpdatesEndTime` under `HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings` (works across editions including Home).

The app requests Administrator privileges automatically via UAC (`Properties/app.manifest`).

## Building

Targets both **.NET Framework 4.8.1** (`net481`) and **.NET 10** (`net10.0-windows`):

```powershell
dotnet build NoToAutoUpdates\UpdateControl.csproj -c Release
```
