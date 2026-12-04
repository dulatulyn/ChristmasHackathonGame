using System;

namespace Christmas.Core
{
    public static class CommandLine
    {
        static string[] args;

        static string[] Args => args ??= SafeArgs();

        public static bool Has(string flag) => Array.IndexOf(Args, flag) >= 0;

        public static string Get(string flag, string fallback = null)
        {
            int index = Array.IndexOf(Args, flag);
            return index >= 0 && index + 1 < Args.Length ? Args[index + 1] : fallback;
        }

        public static ushort GetUShort(string flag, ushort fallback) =>
            ushort.TryParse(Get(flag), out var value) ? value : fallback;

        static string[] SafeArgs()
        {
            try
            {
                return Environment.GetCommandLineArgs() ?? Array.Empty<string>();
            }
            catch (Exception)
            {
                return Array.Empty<string>();
            }
        }
    }
}
