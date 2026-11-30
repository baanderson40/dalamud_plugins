# Build a Dalamud plugin from source and load it as a dev plugin

This guide uses [Waitingway](https://github.com/baanderson40/Waitingway) as a worked example. The same basic process applies to the other plugins listed in this folder's [README](README.md): get a plugin's source, build it using that project's instructions, then tell Dalamud where the resulting plugin file is. Think of the build as making the plugin file, and the dev-plugin setting as giving Dalamud that file's address.

The example commands and requirements below are specific to Waitingway. Other plugins may use a different .NET version, dependencies, build command, or output location. Before building another plugin, check its repository's README and project files, and follow any local contributor/build instructions. The Dalamud dev-plugin registration steps are generally the same.

This guide is for Windows, where FFXIV and Dalamud run. Waitingway currently targets .NET 10 and Dalamud API 15; requirements can change, so check the project files and README if a step stops matching.

## Before you start (Waitingway example)

For this example, you need:

- FFXIV launched through [XIVLauncher](https://goatcorp.github.io/), with Dalamud installed and working.
- The **.NET 10 SDK** (not just the runtime): [download .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0). The SDK includes the tools that build the plugin.
- Git, to download the source: [install Git](https://git-scm.com/downloads).
- An internet connection for the first build, so NuGet can download the project's dependencies.

You do not need to install Dalamud API files separately for this project; the project uses Dalamud's .NET SDK.

To check that .NET is installed, open PowerShell and run:

```powershell
dotnet --version
```

It should print a version beginning with `10.`. If PowerShell says it cannot find `dotnet`, install the SDK and open a new terminal.

## 1. Download the source (Waitingway example)

In PowerShell, choose a folder where you keep projects, then run:

```powershell
git clone https://github.com/baanderson40/Waitingway.git
cd Waitingway
```

The source is now on your computer. You can also get it from the repository's **Code → Download ZIP** button, then open a terminal in the extracted `Waitingway` folder.

## 2. Build the plugin (Waitingway example)

From the repository folder, run:

```powershell
dotnet build .\Waitingway\Waitingway.csproj
```

The first build may take a little while: .NET downloads the libraries the project uses. A successful build ends with `Build succeeded`. The output also shows where it wrote `Waitingway.dll` (the plugin file).

If you want to run the project's timer tests too, use:

```powershell
dotnet run --project .\Waitingway.Tests\Waitingway.Tests.csproj
```

This test command is optional; it does not load the plugin into the game.

## 3. Tell Dalamud where the plugin is

1. Leave the game running with Dalamud loaded.
2. In chat, enter `/xlsettings`.
3. Open **Experimental** and find **Dev Plugin Locations**.
4. Add the full path to the plugin's built `.dll` from the build output. For this example, that is `Waitingway.dll`. You can add either the DLL itself or the folder containing it. Using the DLL path avoids Dalamud scanning other DLLs in that folder.
5. Save the settings.
6. Open `/xlplugins` and look for the plugin in the development/dev plugins area. Enable it. For this example, look for Waitingway.

The exact menu wording can vary with Dalamud versions. The official [hot-reload instructions](https://dalamud.dev/faq/getting-started/#how-do-i-hot-reload-my-plugin) describe the dev-plugin location setting.

If you already have the regular version of that plugin enabled, disable that copy before enabling your dev build. Loading two copies of the same plugin can cause conflicts.

After rebuilding, use the plugin list's reload option if available. Otherwise disable and re-enable the dev plugin, or restart the game. The dev plugin points at your local build; it does not publish changes or update the regular plugin.

## If something goes wrong

- **`dotnet` isn't recognized:** Install the .NET 10 SDK, open a new PowerShell window, and retry `dotnet --version`.
- **Build reports errors:** Confirm you're in the repository folder and that you ran the command above. Read the first actual error in the output; later errors may just be follow-ups.
- **Dalamud can't find the plugin:** Confirm the path points to the built plugin `.dll`, not the `.csproj` file or source folder. Rebuild and copy the DLL path printed by the build.
- **Plugin fails to load:** Check `/xllog` for the error. Make sure the regular copy of that plugin is disabled, then review the official development FAQ and ask in the linked developer community if needed.

## Support and further reading

This guide is provided for convenience only. **I will not provide assistance with building, installing, or troubleshooting a source build.** For more information, use the official references below and their support channels.

- [Waitingway source and project README](https://github.com/baanderson40/Waitingway)
- [Dalamud developer documentation](https://dalamud.dev/)
- [Dalamud: getting started and dev-plugin locations](https://dalamud.dev/faq/getting-started/)
- [Dalamud development FAQ](https://dalamud.dev/faq/development/)
- [Dalamud API documentation](https://dalamud.dev/api/)
- [Official .NET 10 SDK download](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Dalamud plugin development help on Discord](https://discord.gg/holdshift) (`#plugin-dev`)
- [Dalamud SamplePlugin](https://github.com/goatcorp/SamplePlugin), a small example for people interested in learning plugin development.
