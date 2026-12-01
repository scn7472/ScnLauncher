using System;
using System.IO;
using System.Text;

namespace ScnLauncher.Cli
{
    internal static class Program
    {
        static int Main(string[] args)
        {
            var utf8 = new UTF8Encoding(false);
            try { Console.OutputEncoding = utf8; }
            catch (IOException) { }
            var stdout = new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true };
            var stderr = new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true };
            try
            {
                return new CliApp(stdout, stderr).Run(args);
            }
            catch (Exception ex)
            {
                stderr.WriteLine("Error: " + ex.Message);
                return ExitCodes.Error;
            }
        }
    }
}
