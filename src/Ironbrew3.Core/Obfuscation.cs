// This file is a part of the IronBrew3 obfuscation software, see LICENSE for details. 
// ReSharper disable InconsistentNaming
//#define TESTING_COMPILER

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Ironbrew3.Core.BytecodeLibrary;
using Ironbrew3.Core.Compilation;
using IronBrew3.Core.Obfuscator.Builders;
using Ironbrew3.Core.Obfuscator.Builders.Free;
using Ironbrew3.Core.Obfuscator.IR;
using Ironbrew3.Core.Obfuscator.Rebuilding;

using Ironbrew3.Core.Obfuscator.SyntaxTree;
using Ironbrew3.Core.Obfuscator.SyntaxTree.ScriptRewriters;
using Ironbrew3.Core.Obfuscator.SyntaxTree.NamingStrategies;
using Ironbrew3.Core.Obfuscator.SyntaxTree.ScriptRewriters.Security;
using Loretta.CodeAnalysis;
using Loretta.CodeAnalysis.Lua;
using Loretta.CodeAnalysis.Lua.Syntax;
using Loretta.CodeAnalysis.Lua.Experimental;

using Version = Ironbrew3.Core.Obfuscator.Version;

namespace Ironbrew3.Core;

public static class IB3
{
    public static readonly bool IsRunningFromNUnit = AppDomain.CurrentDomain.GetAssemblies().Any(a => a.FullName!.ToLowerInvariant().StartsWith("nunit.framework"));
    private const string IB3_WATERMARK = "--obfuscated with ironbrew3:tm:\n";
    
    internal static void ShuffleList<T>(this IList<T> list)
    {
        for (var i = 0; i < list.Count; i++)
        {
            var j = RandomNumberGenerator.GetInt32(i, list.Count);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    internal static List<List<T>> SplitList<T>(this List<T> list, int chunkSize, bool offset = false)
    {
        var maxSize = chunkSize;
        
        if (chunkSize <= 0)
            throw new ArgumentException("chunkSize must be greater than 0.");

        var retVal = new List<List<T>>();
        var index = 0;
        var isOffset = false;
        while (index < list.Count)
        {
            var count = list.Count - index > chunkSize ? chunkSize : list.Count - index;
            retVal.Add(list.GetRange(index, count));

            index += chunkSize;

            if (isOffset)
            {
                chunkSize = maxSize;
                isOffset = false;
            }
            
            if (offset && RandomNumberGenerator.GetInt32(5) == 1)
            {
                chunkSize = RandomNumberGenerator.GetInt32(4) == 1 ? chunkSize - 1 : 1;
                isOffset = true;
            }
        }

        return retVal;
    }
    
    /// <summary>
    /// Returns the inner expression ignoring parentheses.
    /// </summary>
    /// <param name="node"></param>
    /// <returns></returns>
    internal static ExpressionSyntax GetInnerExpression(this ExpressionSyntax node)
    {
        do
        {
            if (node is ParenthesizedExpressionSyntax parenthesis)
                node = parenthesis.Expression;
        } while (node is ParenthesizedExpressionSyntax);

        return node;
    }

    static IB3()
    {
        // TODO: Source Generators
    }
    
    private static byte[] XorStr(int key, byte[] bytes)
    {
        var newBytes =  new byte[bytes.Length];
        for (var i = 0; i < bytes.Length; i++)
        {
            newBytes[i] = (byte)(bytes[i] ^ key);
        }

        //var strr = LuaEncoding.GetString(newBytes);
        return newBytes;
    }

    /// <summary>
    /// Western european (ISO) encoding.
    /// </summary>
    public static readonly Encoding LuaEncoding = Encoding.GetEncoding(28591);

    private static string ResolveLuauCompilePath()
    {
        var isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        var names = isWindows
            ? new[] { "luau-compile.exe", "luau-compile" }
            : new[] { "luau-compile", "luau-compile.exe" };

        static bool IsUsable(string path) => File.Exists(path);

        var env = Environment.GetEnvironmentVariable("LUAU_COMPILE");
        if (!string.IsNullOrWhiteSpace(env))
        {
            var envPath = env.Trim().Trim('"');
            if (IsUsable(envPath)) return Path.GetFullPath(envPath);
        }

        var baseDir = AppContext.BaseDirectory;
        foreach (var name in names)
        {
            var local = Path.Combine(baseDir, name);
            if (IsUsable(local)) return local;

            var luaDir = Path.Combine(baseDir, "Lua", name);
            if (IsUsable(luaDir)) return luaDir;
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var raw in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            foreach (var name in names)
            {
                var candidate = Path.Combine(raw, name);
                if (IsUsable(candidate)) return candidate;
            }
        }

        throw new FileNotFoundException("luau-compile not found. Install Luau 0.685 and add luau-compile to PATH, or place it next to the executable / in Ironbrew3.Core/Lua/, or set LUAU_COMPILE to its full path.");
    }

    private static byte[] CompileLuau(string session, string source)
    {
        var luauFile = ResolveLuauCompilePath();
        
        File.WriteAllText($"t{session}-source.lua", source);
        
        var psi = new ProcessStartInfo
        {
            FileName = luauFile,
            Arguments = $"--binary -g2 -O1 t{session}-source.lua",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        using var process = Process.Start(psi);
        if (process is null)
            throw new InvalidOperationException($"Failed to start luau-compile at '{luauFile}'.");

        var stderrTask = process.StandardError.ReadToEndAsync();
        using (var file = File.Create($"t{session}.luac"))
        {
            process.StandardOutput.BaseStream.CopyTo(file);
        }

        process.WaitForExit(); // ensure process fully exits
        var stderr = stderrTask.GetAwaiter().GetResult();

        var bytes = File.Exists($"t{session}.luac") ? File.ReadAllBytes($"t{session}.luac") : Array.Empty<byte>();
        
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"luau-compile failed (exit {process.ExitCode}). {stderr}".Trim());
        }

        if (bytes.Length == 0)
        {
            throw new InvalidOperationException($"luau-compile produced no bytecode. {stderr}".Trim());
        }

#if !DEBUG
        try { File.Delete($"t{session}.luac"); } catch { }
        try { File.Delete($"t{session}-source.lua"); } catch { }
        try { File.Delete($"t{session}-compile.lua"); } catch { }
#endif
        
        return bytes;
    }
    
    public static (bool, string) Obfuscate(string input, Version version, double id = 0)
    {
#if DEBUG
        Console.WriteLine("DEBUG!");
#endif

        var preprocessingTree = LuaSyntaxTree.ParseText(input, new LuaParseOptions(LuaSyntaxOptions.Luau));
        
        if (preprocessingTree.GetDiagnostics().FirstOrDefault(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error) is { })
        {
            return (false, $"Syntax Error; {string.Join(",\n", preprocessingTree.GetDiagnostics().ToList())}");
        }
        
        /* Preprocessing for macros and artificial limits */
        var processedNode = Preprocessor.Process(preprocessingTree.GetRoot());
        
        var session = Guid.NewGuid().ToString().Replace("-", "");
#if DEBUG
        session = "debug";
#endif
        var source = processedNode.ToFullString();
        
        // NormalizeWhitespace().ToFullString()
        var bytecode = CompileLuau(session, source);
        
        /* Deserializing and rebuilding Luau modules */
        var luauModule = new Reader(new BinaryReader(new MemoryStream(bytecode))).ReadModule();
        luauModule.StringList.Add(LuaEncoding.GetString(XorStr(69, LuaEncoding.GetBytes("ID: " + id.ToString(CultureInfo.InvariantCulture)))));
        luauModule.PrototypeList[luauModule.EntryPoint].ConstantList.Add(new StringRef(luauModule.StringList.Count - 1));
#if DEBUG
        foreach (var proto in luauModule.PrototypeList)
        {
            Console.WriteLine(proto.ToString(luauModule, luauModule.EntryPoint == luauModule.PrototypeList.IndexOf(proto)));
        }
#endif
        var module = Rebuilder.Rebuild(luauModule); 
        
#if DEBUG
        Console.WriteLine("--------------------");
#endif

        /* Script building */
        SyntaxNode obfuscatedNode;
        
        switch (version)
        {
            case Version.Free:
            {
                var (success, script) = new FreeScriptBuilder().Build(module);

                if (success == false)
                    throw new Exception("Obfuscation failure!");

                obfuscatedNode = script;
                break;
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(version), version, null);
        }

        var obfuscatedBeautified = LuaSyntaxTree.Create((LuaSyntaxNode)obfuscatedNode.NormalizeWhitespace());
        var node = obfuscatedBeautified.Minify(CustomNamingStrategies.ShuffledNamingStrategy).GetRoot();
        
        
        return (true, FeatureFlag.IsEnabled(Feature.INCLUDE_WATERMARK) ? IB3_WATERMARK + node.ToFullString() : node.ToFullString());
    }
    
    public static void OutputInstructions(string input)
    {
        var sourceModule = Compiler.Compile(LuaSyntaxTree.ParseText(input));
        var module = Rebuilder.Rebuild(sourceModule); 
        
        Console.WriteLine(module.ToString());
    }
}
