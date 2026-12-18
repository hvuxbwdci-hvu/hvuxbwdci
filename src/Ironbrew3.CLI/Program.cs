// This file is a part of the Ironbrew3 obfuscation software, see LICENSE for details.

using Ironbrew3.Core;
using Version = Ironbrew3.Core.Obfuscator.Version;

namespace Ironbrew3;

static class Program
{
    private const string DefaultInput = "tests/input.lua";
    private const string DefaultOutput = "obfuscated.lua";

    public static (bool Success, string Error) ObfuscateFile(string inputPath, string outputPath)
    {
#if DEBUG
        Console.WriteLine($"< Obfuscating File: '{inputPath}' >");
#endif
        var source = File.ReadAllText(inputPath);
        var obfuscatedResult = IB3.Obfuscate(source, Version.Free);

        if (!obfuscatedResult.Item1)
            return (false, $"Obfuscation failed: {obfuscatedResult.Item2}");

        var fullOutput = Path.GetFullPath(outputPath);
        var outDir = Path.GetDirectoryName(fullOutput);
        if (!string.IsNullOrEmpty(outDir))
            Directory.CreateDirectory(outDir);

        File.WriteAllText(fullOutput, obfuscatedResult.Item2);
#if DEBUG
        Console.WriteLine($"Saved to {fullOutput}");
#endif
        return (true, string.Empty);
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Ironbrew3 - Luau obfuscator");
        Console.WriteLine();
        Console.WriteLine("Usage:");
        Console.WriteLine("  Ironbrew3.CLI <input.lua> <output.lua>");
        Console.WriteLine("  Ironbrew3.CLI                         (uses tests/input.lua -> obfuscated.lua)");
        Console.WriteLine();
        Console.WriteLine("Options:");
        Console.WriteLine("  -h, --help       Show this help.");
        Console.WriteLine("  -v, --version    Show version info.");
        Console.WriteLine();
        Console.WriteLine("Requirements:");
        Console.WriteLine("  luau-compile (Luau 0.685) must be on PATH or in src/Ironbrew3.Core/Lua/.");
    }

    static int Main(string[] args)
    {
        if (args.Length == 1 && (args[0] == "-h" || args[0] == "--help" || args[0] == "-?"))
        {
            PrintUsage();
            return 0;
        }

        if (args.Length == 1 && (args[0] == "-v" || args[0] == "--version"))
        {
            Console.WriteLine("Ironbrew3 (Free)");
            return 0;
        }

        string inputPath;
        string outputPath;

        if (args.Length == 0)
        {
            if (!File.Exists(DefaultInput))
            {
                PrintUsage();
                return 2;
            }

            inputPath = DefaultInput;
            outputPath = DefaultOutput;
        }
        else if (args.Length == 2)
        {
            inputPath = args[0];
            outputPath = args[1];
        }
        else
        {
            Console.Error.WriteLine("Invalid arguments: expected <input.lua> <output.lua>");
            PrintUsage();
            return 2;
        }

        if (!File.Exists(inputPath))
        {
            Console.Error.WriteLine($"Input file not found: {inputPath}");
            return 2;
        }

        try
        {
            var (success, error) = ObfuscateFile(inputPath, outputPath);
            if (!success)
            {
                Console.Error.WriteLine(error);
                return 1;
            }

            Console.WriteLine($"Saved to {Path.GetFullPath(outputPath)}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Obfuscation failed: {ex.Message}");
#if DEBUG
            Console.Error.WriteLine(ex.ToString());
#endif
            return 1;
        }
    }
}
