using System;
using System.Windows.Forms;
using KeyFlip.Core;
using Microsoft.Win32;

namespace KeyFlip
{
    /// Layout and shortcut choices in the current user's registry.
    internal static class Settings
    {
        private const string KeyPath = @"Software\KeyFlip";
        public static readonly StartupRegistration Startup = new StartupRegistration(
            KeyPath, @"Software\Microsoft\Windows\CurrentVersion\Run", Application.ExecutablePath);

        public static string Get(string name)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(KeyPath))
                {
                    return key == null ? null : key.GetValue(name) as string;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static void Set(string name, string value)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    if (key != null) key.SetValue(name, value, RegistryValueKind.String);
                }
            }
            catch (Exception)
            {
                // Settings are a convenience; the app works with defaults.
            }
        }

        /// The key whose lone tap converts the layout. Alt unless Win was chosen.
        public static LayoutTapKey LayoutTapKey
        {
            get { return Get("LayoutTapKey") == "win" ? LayoutTapKey.Win : LayoutTapKey.Alt; }
            set { Set("LayoutTapKey", value == LayoutTapKey.Win ? "win" : "alt"); }
        }

        /// Caps Lock, pressed alone, only switches the keyboard layout. On unless turned off.
        public static bool CapsLockSwitchesLayout
        {
            get { return Get("CapsLockSwitchesLayout") != "0"; }
            set { Set("CapsLockSwitchesLayout", value ? "1" : "0"); }
        }

        /// Mac shortcuts: Alt is Command and the Windows key is Option. Off unless turned on.
        public static bool MacShortcuts
        {
            get { return Get("MacShortcuts") == "1"; }
            set { Set("MacShortcuts", value ? "1" : "0"); }
        }

        /// Programs in which the Mac shortcuts are left alone: names of executable
        /// files, separated by commas.
        public static string ProgramsWithoutMacShortcuts
        {
            get { return Get("ProgramsWithoutMacShortcuts") ?? ""; }
            set { Set("ProgramsWithoutMacShortcuts", value ?? ""); }
        }
    }

    /// A single per-user Run value. Checks use a separate, temporary key.
    internal sealed class StartupRegistration
    {
        private const string RunValue = "KeyFlip";
        private const string Initialized = "StartupInitialized";
        private readonly string settingsPath;
        private readonly string runPath;
        private readonly string executable;

        public StartupRegistration(string settingsPath, string runPath, string executable)
        {
            this.settingsPath = settingsPath;
            this.runPath = runPath;
            this.executable = executable;
        }

        public bool Enabled
        {
            get
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(runPath))
                {
                    return key != null && LaunchCommand.IsRegistered(key.GetValue(RunValue) as string, executable);
                }
            }
            set
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(runPath))
                {
                    if (key == null) throw new InvalidOperationException("The startup list is not available.");
                    if (value) key.SetValue(RunValue, LaunchCommand.AtLogin(executable), RegistryValueKind.String);
                    else if (LaunchCommand.IsRegistered(key.GetValue(RunValue) as string, executable))
                        key.DeleteValue(RunValue, false);
                }
            }
        }

        /// After the first launch, the Run entry itself is authoritative.
        /// Removing it in Settings or in Windows must keep sign-in off.
        public void Initialize()
        {
            try
            {
                using (RegistryKey settings = Registry.CurrentUser.CreateSubKey(settingsPath))
                {
                    if (settings == null || settings.GetValue(Initialized) != null) return;
                    bool previouslyOpened = settings.GetValue("HasOpened") as string == "1";
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(runPath))
                    {
                        if (key == null) return;
                        object value = key.GetValue(RunValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                        string command = value == null ? null : value.ToString();
                        if (LaunchCommand.ShouldRegister(command, executable, previouslyOpened))
                            key.SetValue(RunValue, LaunchCommand.AtLogin(executable), RegistryValueKind.String);
                    }
                    settings.SetValue(Initialized, "1", RegistryValueKind.String);
                }
            }
            catch (Exception)
            {
                // A read-only startup list must not prevent KeyFlip from opening.
            }
        }
    }
}
