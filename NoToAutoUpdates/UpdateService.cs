using System;
using System.Configuration;
using System.Management;
using System.Security;

namespace UpdateControl
{
    public class UpdateService
    {
        private static void RunCommand(CommandLineProcessCreator creator, string command)
        {
            using (var process = creator.CreateService(command))
            {
                process.Start();
                process.StandardOutput.ReadToEnd();
                process.WaitForExit();
            }
        }

        public void DisableUpdates()
        {
            var creator = new CommandLineProcessCreator();
            RunCommand(creator, StaticConfigurationManager.GetValue("StopUpdate"));
            RunCommand(creator, StaticConfigurationManager.GetValue("DisableUpdate"));
            RunCommand(creator, StaticConfigurationManager.GetValue("StopOrchestrator"));
            RunCommand(creator, StaticConfigurationManager.GetValue("DisableOrchestrator"));
        }

        public void EnableUpdates()
        {
            var creator = new CommandLineProcessCreator();
            RunCommand(creator, StaticConfigurationManager.GetValue("EnableUpdate"));
            RunCommand(creator, StaticConfigurationManager.GetValue("StartUpdate"));
            RunCommand(creator, StaticConfigurationManager.GetValue("EnableOrchestrator"));
            RunCommand(creator, StaticConfigurationManager.GetValue("StartOrchestrator"));
        }

        public StartupState GetServiceState(string serviceName)
        {
            StartupState state = StartupState.Error;
            try
            {
                PermissionSet fullTrust = new PermissionSet(System.Security.Permissions.PermissionState.Unrestricted);
                fullTrust.Demand();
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
                return state;
            }
            catch (SecurityException)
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
