using System;

namespace KeyFlip.Core
{
    public enum LaunchMode
    {
        Settings,
        Background,
        Diagnose,
        Quit
    }

    public static class LaunchCommand
    {
        private const string Background = "--background";

        public static LaunchMode Parse(string[] args)
        {
            if (args.Length == 0) return LaunchMode.Settings;
            switch (args[0])
            {
                case Background: return LaunchMode.Background;
                case "--diagnose": return LaunchMode.Diagnose;
                case "--quit": return LaunchMode.Quit;
                case "--settings":
                default: return LaunchMode.Settings;
            }
        }

        public static string AtLogin(string executable)
        {
            return "\"" + executable + "\" " + Background;
        }

        /// Set the default only once. Preserve an older user's choice to leave
        /// sign-in off and any registration belonging to a different copy.
        public static bool ShouldRegister(string command, string executable, bool previouslyOpened)
        {
            return command == null ? !previouslyOpened : IsLegacy(command, executable);
        }

        /// Older versions registered the quoted path with no arguments.
        public static bool IsLegacy(string command, string executable)
        {
            return string.Equals(command, "\"" + executable + "\"", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsRegistered(string command, string executable)
        {
            return string.Equals(command, AtLogin(executable), StringComparison.OrdinalIgnoreCase)
                || IsLegacy(command, executable);
        }
    }
}
