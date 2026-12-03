using System;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace BrightFlyout.Services;

/// <summary>
/// Manages "run at startup". Packaged (MSIX) builds must use the StartupTask
/// declared in the manifest: their exe lives under a version-baked WindowsApps
/// path that is not directly launchable, so a Run-key entry would be both
/// broken and stale after every upgrade. Unpackaged dev builds use the Run key.
/// </summary>
internal static class StartupService
{
    private const string StartupTaskId = "BrightFlyoutStartup";
    private const string StartupRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupValueName = "BrightFlyout";

    private static bool IsPackaged
    {
        get
        {
            try
            {
                return Package.Current is not null;
            }
            catch
            {
                return false; // unpackaged: no package identity
            }
        }
    }

    public static bool IsEnabled()
    {
        if (IsPackaged)
        {
            try
            {
                var task = StartupTask.GetAsync(StartupTaskId).AsTask().GetAwaiter().GetResult();
                return task.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
            }
            catch
            {
                return false;
            }
        }

        using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryKey, writable: false);
        return key?.GetValue(StartupValueName) is not null;
    }

    public static void SetEnabled(bool enabled)
    {
        if (IsPackaged)
        {
            try
            {
                var task = StartupTask.GetAsync(StartupTaskId).AsTask().GetAwaiter().GetResult();
                if (enabled)
                {
                    // Prompts the user on first enable; may come back Disabled.
                    task.RequestEnableAsync().AsTask().GetAwaiter().GetResult();
                }
                else
                {
                    task.Disable();
                }
            }
            catch (Exception ex)
            {
                Log.Write("StartupTask toggle failed", ex);
            }

            return;
        }

        using var key = Registry.CurrentUser.OpenSubKey(StartupRegistryKey, writable: true);
        if (key is null)
        {
            return;
        }

        if (enabled)
        {
            var path = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(path))
            {
                key.SetValue(StartupValueName, $"\"{path}\"");
            }
        }
        else
        {
            key.DeleteValue(StartupValueName, throwOnMissingValue: false);
        }
    }
}
