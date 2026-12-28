// The stub of tools/installer/trial-inno.ps1 (ticket 6.1, AD-32): a program without a console, as MediaStation.exe is.
// It appends its arguments to the file of --log=<path> and ends with the code of --exit=<n> (99 without it).
// The trial compiles it with csc.exe of the .NET Framework (/target:winexe), so it uses C# 5 only.
using System;
using System.IO;

static class Stub
{
    [STAThread]
    static int Main(string[] args)
    {
        int code = 99;
        foreach (string arg in args)
        {
            if (arg.StartsWith("--exit=", StringComparison.Ordinal))
            {
                code = int.Parse(arg.Substring("--exit=".Length));
            }
        }

        foreach (string arg in args)
        {
            if (arg.StartsWith("--log=", StringComparison.Ordinal))
            {
                File.AppendAllText(arg.Substring("--log=".Length), string.Join(" ", args) + Environment.NewLine);
            }
        }

        return code;
    }
}
