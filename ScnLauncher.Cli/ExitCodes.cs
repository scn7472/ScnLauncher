namespace ScnLauncher.Cli
{
    /// <summary>Exit codes shared by all Scn command-line tools.</summary>
    public static class ExitCodes
    {
        /// <summary>OK.</summary>
        public const int Ok = 0;
        /// <summary>Unexpected error or start failure.</summary>
        public const int Error = 1;
        /// <summary>Usage error.</summary>
        public const int Usage = 2;
        /// <summary>Not found.</summary>
        public const int NotFound = 3;
        /// <summary>Refused (needs --confirm, or would write an empty file).</summary>
        public const int Refused = 4;
        /// <summary>Partial.</summary>
        public const int Partial = 5;
        /// <summary>Config file invalid, unreadable or not writable.</summary>
        public const int Config = 6;
        /// <summary>Ambiguous reference.</summary>
        public const int Ambiguous = 7;
        /// <summary>Cancelled (Ctrl+C).</summary>
        public const int Cancelled = 130;

        /// <summary>Stable error code written in the JSON error object.</summary>
        public static string Name(int code) => code switch
        {
            Usage => "Usage",
            NotFound => "NotFound",
            Refused => "Refused",
            Partial => "Partial",
            Config => "Config",
            Ambiguous => "Ambiguous",
            Cancelled => "Cancelled",
            _ => "Error",
        };
    }
}
