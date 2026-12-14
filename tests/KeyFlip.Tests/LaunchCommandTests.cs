using System.Collections.Generic;
using KeyFlip.Core;

namespace KeyFlip.Tests
{
    internal static class LaunchCommandTests
    {
        public static void Add(List<Scenario> scenarios)
        {
            scenarios.Add(new Scenario("Launch: manual, background and control commands", Modes));
            scenarios.Add(new Scenario("Launch: sign-in command and older registrations", Registration));
            scenarios.Add(new Scenario("Launch: start at sign-in by default and preserve upgrades", Defaults));
        }

        private static void Modes()
        {
            Expect.Equal(LaunchCommand.Parse(new string[0]), LaunchMode.Settings);
            Expect.Equal(LaunchCommand.Parse(new[] { "--settings" }), LaunchMode.Settings);
            Expect.Equal(LaunchCommand.Parse(new[] { "--background" }), LaunchMode.Background);
            Expect.Equal(LaunchCommand.Parse(new[] { "--quit" }), LaunchMode.Quit);
            Expect.Equal(LaunchCommand.Parse(new[] { "--diagnose" }), LaunchMode.Diagnose);
        }

        private static void Registration()
        {
            const string file = @"C:\My Apps\KeyFlip.exe";
            const string old = "\"C:\\My Apps\\KeyFlip.exe\"";
            string command = LaunchCommand.AtLogin(file);
            Expect.Equal(command, old + " --background");
            Expect.True(LaunchCommand.IsRegistered(command, file), "new command not recognized");
            Expect.True(LaunchCommand.IsRegistered(old, file.ToUpperInvariant()), "old command not recognized");
            Expect.True(!LaunchCommand.IsLegacy(command, file), "new command marked as old");
            Expect.True(!LaunchCommand.IsRegistered(null, file), "missing command marked as enabled");
            Expect.True(!LaunchCommand.IsRegistered(old + " --settings", file), "unexpected flags accepted");
            Expect.True(!LaunchCommand.IsRegistered(command, @"D:\KeyFlip.exe"), "different copy marked as enabled");
        }

        private static void Defaults()
        {
            const string file = @"C:\My Apps\KeyFlip.exe";
            Expect.True(LaunchCommand.ShouldRegister(null, file, false), "sign-in not enabled on first launch");
            Expect.True(!LaunchCommand.ShouldRegister(null, file, true), "upgrade enabled sign-in unexpectedly");
            Expect.True(LaunchCommand.ShouldRegister("\"" + file + "\"", file, true), "legacy entry not upgraded");
            Expect.True(!LaunchCommand.ShouldRegister("\"D:\\KeyFlip.exe\"", file, false), "different copy replaced");
            Expect.True(!LaunchCommand.ShouldRegister(LaunchCommand.AtLogin(file), file, false), "unnecessary rewrite");
        }
    }
}
