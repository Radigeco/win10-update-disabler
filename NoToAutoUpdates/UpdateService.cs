using System;
using System.Management;
using System.Security.Principal;
using Microsoft.Win32;

namespace UpdateControl
{
    public class UpdateService
    {
        public static bool IsRunningAsAdministrator()
        {
            try
            {
                using (var identity = WindowsIdentity.GetCurrent())
                {
                    var principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        private const string AuPolicyKey = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU";
        private const string UxSettingsKey = @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings";
        private const string PauseUntilUtc = "2036-12-31T23:59:59Z";

        private static void RunCommand(CommandLineProcessCreator creator, string command, params int[] allowedExitCodes)
        {
            using (var process = creator.CreateService(command))
            {
                process.Start();
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();

                int code = process.ExitCode;
                if (allowedExitCodes == null || allowedExitCodes.Length == 0)
                    allowedExitCodes = new[] { 0 };

                if (Array.IndexOf(allowedExitCodes, code) < 0)
                    throw new InvalidOperationException($"Command '{command}' exited with code {code}: {output.Trim()}");
            }
        }

        private static void SetUpdatePolicies(bool disable)
        {
            using (var auKey = Registry.LocalMachine.CreateSubKey(AuPolicyKey))
            {
                if (auKey != null)
                {
                    if (disable)
                    {
                        auKey.SetValue("NoAutoUpdate", 1, RegistryValueKind.DWord);
                        auKey.SetValue("AUOptions", 2, RegistryValueKind.DWord);
                    }
                    else
                    {
                        auKey.DeleteValue("NoAutoUpdate", false);
                        auKey.DeleteValue("AUOptions", false);
                    }
                }
            }

            using (var uxKey = Registry.LocalMachine.CreateSubKey(UxSettingsKey))
            {
                if (uxKey != null)
                {
                    if (disable)
                    {
                        uxKey.SetValue("PauseUpdatesExpiryTime", PauseUntilUtc, RegistryValueKind.String);
                        uxKey.SetValue("PauseFeatureUpdatesEndTime", PauseUntilUtc, RegistryValueKind.String);
                        uxKey.SetValue("PauseQualityUpdatesEndTime", PauseUntilUtc, RegistryValueKind.String);
                    }
                    else
                    {
                        uxKey.DeleteValue("PauseUpdatesExpiryTime", false);
                        uxKey.DeleteValue("PauseFeatureUpdatesEndTime", false);
                        uxKey.DeleteValue("PauseQualityUpdatesEndTime", false);
                    }
                }
            }
        }

        public void DisableUpdates()
        {
            var creator = new CommandLineProcessCreator();
            RunCommand(creator, StaticConfigurationManager.GetValue("StopUpdate"), 0, 1062);
            RunCommand(creator, StaticConfigurationManager.GetValue("DisableUpdate"), 0);
            RunCommand(creator, StaticConfigurationManager.GetValue("StopOrchestrator"), 0, 1062);
            RunCommand(creator, StaticConfigurationManager.GetValue("DisableOrchestrator"), 0);
            SetUpdatePolicies(true);
        }

        public void EnableUpdates()
        {
            SetUpdatePolicies(false);
            var creator = new CommandLineProcessCreator();
            RunCommand(creator, StaticConfigurationManager.GetValue("EnableUpdate"), 0);
            RunCommand(creator, StaticConfigurationManager.GetValue("StartUpdate"), 0, 1056);
            RunCommand(creator, StaticConfigurationManager.GetValue("EnableOrchestrator"), 0);
            RunCommand(creator, StaticConfigurationManager.GetValue("StartOrchestrator"), 0, 1056);
        }

        private static bool ArePoliciesOrPauseActive()
        {
            using (var auKey = Registry.LocalMachine.OpenSubKey(AuPolicyKey, false))
            {
                if (auKey != null && auKey.GetValue("NoAutoUpdate") is int val && val == 1)
                    return true;
            }

            using (var uxKey = Registry.LocalMachine.OpenSubKey(UxSettingsKey, false))
            {
                var raw = uxKey?.GetValue("PauseUpdatesExpiryTime") as string;
                if (!string.IsNullOrEmpty(raw) &&
                    DateTimeOffset.TryParse(raw, out var expiry) &&
                    expiry > DateTimeOffset.UtcNow)
                {
                    return true;
                }
            }

            return false;
        }

        public struct StatusInfo
        {
            public StartupState State;
            public string Detail;
        }

        public StatusInfo GetDetailedStatus(string serviceName)
        {
            var state = GetServiceState(serviceName);
            bool policyActive = false;
            bool pauseActive = false;

            try
            {
                using (var auKey = Registry.LocalMachine.OpenSubKey(AuPolicyKey, false))
                {
                    policyActive = auKey != null && auKey.GetValue("NoAutoUpdate") is int val && val == 1;
                }

                using (var uxKey = Registry.LocalMachine.OpenSubKey(UxSettingsKey, false))
                {
                    var raw = uxKey?.GetValue("PauseUpdatesExpiryTime") as string;
                    pauseActive = !string.IsNullOrEmpty(raw) &&
                                  DateTimeOffset.TryParse(raw, out var expiry) &&
                                  expiry > DateTimeOffset.UtcNow;
                }
            }
            catch
            {
                // Ignore registry read issues here; WMI state already captured
            }

            string detail;
            if (state == StartupState.Refused)
                detail = "Access Denied";
            else if (state == StartupState.Error)
                detail = "Error";
            else if (policyActive && pauseActive)
                detail = "Disabled (Policy + Paused)";
            else if (policyActive)
                detail = "Disabled (Policy)";
            else if (pauseActive)
                detail = "Disabled (Paused)";
            else if (state == StartupState.Disabled)
                detail = "Service Disabled";
            else
                detail = "Enabled";

            return new StatusInfo { State = state, Detail = detail };
        }

        public StartupState GetServiceState(string serviceName)
        {
            StartupState state = StartupState.Error;
            try
            {
                string wmiQuery = $"SELECT * FROM Win32_Service WHERE Name='{serviceName}'";
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(wmiQuery))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (var service in results)
                    {
                        var startMode = service["StartMode"]?.ToString();
                        if (startMode == "Disabled")
                            state = StartupState.Disabled;
                        else if (startMode != null)
                            state = StartupState.Enabled;
                    }
                }

                if (state == StartupState.Enabled && ArePoliciesOrPauseActive())
                    state = StartupState.Disabled;

                return state;
            }
            catch (UnauthorizedAccessException)
            {
                return StartupState.Refused;
            }
            catch (Exception)
            {
                return StartupState.Error;
            }
        }
        public enum StartupState
        {
            Disabled = 0,
            Enabled = 1,
            Automatic = 2,
            Refused = 3,
            Error = 4
        }
    }
}
