namespace ScnLauncher.Tests
{
    /// <summary>3.12 (3.13 beta): the version of this branch, used by every test that checks Directory.Build.props and the setup script.</summary>
    internal static class TestVersion
    {
        public const string Current = "3.13.0.0";

        /// <summary>3.13 beta: the &lt;Version&gt; (informational) value, with the pre-release suffix.</summary>
        public const string Informational = "3.13.0.0-beta1";
    }
}
