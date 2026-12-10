using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AulaSocdSwitcher
{
    public static class StartupService
    {
        private const string StartupRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "AulaHeSocdSwitcher";

        public static bool IsEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(StartupValueName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch { return false; }
        }

        public static void SetEnabled(bool enable)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, true))
            {
                if (key == null) return;
                if (enable)
                {
                    string exePath = Application.ExecutablePath;
                    key.SetValue(StartupValueName, "\"" + exePath + "\" --minimized");
                }
                else
                {
                    key.DeleteValue(StartupValueName, false);
                }
            }
        }
    }
}
