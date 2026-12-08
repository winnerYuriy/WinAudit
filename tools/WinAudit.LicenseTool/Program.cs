using System;
using System.Text;

namespace WinAudit.LicenseTool;

public static class Program
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        return Commands.Run(args, Console.Out, DateTime.Today);
    }
}
