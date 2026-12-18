# Ironbrew3

### Advanced Luau Obfuscation

Ironbrew3 is an advanced obfuscation solution designed to protect Luau scripts through multiple layers of security. Built with a focus on reliability, resilience, and script protection, Ironbrew3 makes reverse engineering and unauthorized analysis significantly more challenging.

This fork is kept in a buildable state on Windows/.NET 9 and includes small CLI/`luau-compile` resolution fixes.

### Overview

Ironbrew3 transforms source scripts into a proprietary bytecode format, incorporating multiple layers of obfuscation and protection throughout the compilation process.

Following compilation, Ironbrew3 generates a dedicated Lua-based virtual machine tailored specifically to the individual script. This architecture introduces additional complexity for anyone attempting to analyze, understand, or reconstruct the original source code.

The multi-layered approach ensures that compromising a single protection mechanism does not necessarily compromise the entire obfuscation process.

## Requirements

Before using Ironbrew3, ensure the following dependencies are installed:

| Dependency | Version |
| --- | --- |
| [.NET SDK/Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/9.0) | 9.0.x (10.x works for building) |
| [Luau Binaries](https://github.com/luau-lang/luau/releases?page=7#release-0.685) | 0.685 (`luau-compile`) |
| [Loretta](https://github.com/LorettaDevs/Loretta) | Latest (restored via NuGet) |

**Note:** `luau-compile` must be discoverable by one of:
- on `PATH`
- next to the built executable
- in `src/Ironbrew3.Core/Lua/` (copied to output)
- via `LUAU_COMPILE` environment variable (full path)

## Getting Started

### Building from Source

1. Clone or download the repository.
2. Install .NET SDK and place `luau-compile(.exe)` where Ironbrew3 can find it.
3. Build:

```powershell
dotnet build .\src\Ironbrew3.sln -c Release
```

### Running Ironbrew3

Run the CLI with an input and output path:

```powershell
dotnet run --project .\src\Ironbrew3.CLI\Ironbrew3.CLI.csproj -c Release -- .\src\Ironbrew3.CLI\tests\input.lua .\obfuscated.lua
```

Or run the built executable:

```powershell
.\src\Ironbrew3.CLI\bin\Release\net9.0\Ironbrew3.CLI.exe <input.lua> <output.lua>
```

If no args are passed and `tests/input.lua` exists, the CLI defaults to `tests/input.lua -> obfuscated.lua`.

## Fork Notes

- `origin`: this fork
- `upstream`: https://github.com/Herrtt/ironbrew3
- Adds safer CLI arg handling and clearer errors
- Resolves `luau-compile` from `LUAU_COMPILE`/local paths/PATH

## License

See the [LICENSE](LICENSE) file for licensing terms and conditions.

---

[Discord Invite](https://discord.gg/wnB3Pmmxd7)

**Made by the Ironbrew3 Development Team**
