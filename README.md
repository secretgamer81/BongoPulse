# BongoPulse

A Windows x64 BepInEx plugin that connects Bongo Waifu to Lovense Remote on your phone. The waveform tab in the game settings controls the connection, multiplayer scope, and Climax Boost.

**Building only requires the .NET 8 SDK and network access for the first restore.** The game, Unity Editor, and a device are only relevant to runtime testing. You can download the plugin from the repository's **Releases** page once a version has been published.

## Install

1. Close the game. Install [BepInEx 5.4.23.2 for Windows x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.2) for the Mono build. See [Windows loader setup](LOADER.md) if startup fails on stripped Unity libraries.
2. Copy only `BongoPulse.dll` from a release or local build into `BepInEx/plugins` under the game directory. Keep one active copy. The optional SHA-256 file lets you check the downloaded DLL with `Get-FileHash .\BongoPulse.dll -Algorithm SHA256`.
3. Launch through Steam. Check `BepInEx/LogOutput.log` for BongoPulse and the Lovense tab installation message.

The supported `Assembly-CSharp.dll` module version ID is `4481ae23-ba73-41ce-9aeb-bd39bad4d711`. The plugin disables its hooks on a mismatch. Review the hooks and native UI paths before supporting another game build.

## Use

Connect one vibration-capable device to Lovense Remote. In **Discover > Game Mode**, enable LAN. Put the PC and phone on the same local network. In the waveform tab, enter the phone's private IPv4 address and matching port. Use HTTPS when available. HTTP is unencrypted and should only be used on a trusted network.

**Test Connection** checks for a single connected device without vibration. **Enable Lovense** arms the plugin. Once ready, **Test Pulse** and **Test Climax** activate the device. Pulses remain active while settings are open. Start at low strength.

| Control | Default | Behavior |
| --- | --- | --- |
| Strength | 3 of 20 | Normal vibration level |
| Pulse | 210 ms | Rapid hits extend the pulse |
| Multiplayer | On | Includes other players clicking your avatar |
| All Waifus | Off | Also includes other players activating their own avatars when Multiplayer is on |
| Auto-connect | Off | Arms on startup and retries failed connections after 10 seconds |
| Climax Boost | On | Your own full heart bar triggers a 2x boost for 5 seconds, capped at strength 20 |

The **Boost** page supports 1–5x strength and 1–15 seconds. **Stop Boost** ends the boost. Uncheck **Enable Lovense** to disarm. F9 toggles the plugin and F10 stops it when the game's Hotkeys setting is enabled. With Hotkeys off, both shortcuts are disabled.

Use **Save** after editing the connection or normal pulse settings. Local preferences, including the phone address, are stored in `BepInEx/config/local.bongo.lovense.cfg`. Keep that file and logs private.

## Standalone build

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). Run these commands from the repository root on Windows, Linux, or macOS.

~~~sh
dotnet restore BongoPulse.csproj --locked-mode
dotnet build BongoPulse.csproj -c Release --no-restore
~~~

The output is `bin/Release/net472/BongoPulse.dll`. The SDK targets .NET Framework 4.7.2 using NuGet reference assemblies. PowerShell 7 users can run `./build.ps1` for both steps. No game path or environment variables are needed.

[NuGet.Config](NuGet.Config) maps the Unity engine modules and BepInEx base library to the BepInEx feed. NuGet.org provides HarmonyX, Newtonsoft.Json and framework dependencies. The project compiles against BepInEx.BaseLib 5.4.21 and runs with the 5.4.23.2 loader used for testing. Commit all `packages.lock.json` files when updating dependencies.

The [references](references) projects contain minimal compile-time declarations for Unity UI, TextMeshPro, and Spine. They let the plugin keep its typed calls. The game supplies the actual implementations at runtime. **Never install or distribute the DLLs produced under `references/`.**

## Tests and diagnostics

Run the simulated device tests in a fresh [PowerShell 7](https://github.com/PowerShell/PowerShell) process.

~~~sh
pwsh -NoProfile -File ./tests/test.ps1
~~~

The harness exercises selected methods from `src/Pulse.cs` using simulated device calls. The simulated disconnect is intentional. If you rename or move methods, update the harness's source markers. The tests do not launch Unity or verify hardware, multiplayer traffic, or the native interface.

`./build.ps1 -Probe` builds the optional diagnostic at `tests/bin/Release/net472/Probe.dll`. It opens and switches tabs in the running game and logs layout details. Use it only in a test session with auto-connect disabled. Remove it after testing.

## Automated builds and releases

[GitHub Actions](.github/workflows/release.yml) builds the plugin and diagnostic project with locked dependencies, runs simulated device tests, and uploads the DLL, SHA-256 checksum and installation guide. Branch pushes and manual runs only build artifacts.

To publish version 1.7.0, for example, create a branch containing the changes you want to ship.

```sh
git switch -c release/v1.7.0
git push -u origin release/v1.7.0
```

1. Open a pull request from that branch into `main` in the same repository. Use exactly `release/vMAJOR.MINOR.PATCH` with no leading zeros. Each number must be between 0 and 65534.
2. Review the preview build. The branch supplies the assembly and BepInEx versions automatically. No source edits or manual tags are needed.
3. Merge the pull request on GitHub. Actions rebuilds the merged commit and runs the tests. Once verification passes, it tags that commit as `v1.7.0` and publishes **BongoPulse v1.7.0** with the DLL and SHA-256 checksum. The release body includes GitHub-generated changes and the Install section above.

Enable Actions and allow the built-in GitHub token to create version tags and releases. Only the publish job requests write access. Direct pushes to main, fork PRs, unmerged PRs and tag pushes cannot publish. An existing tag pointing elsewhere stops publication. If publishing fails after tagging, retry the failed job for the same commit.

Ordinary builds use the default version in `BongoPulse.csproj`. To preview a specific version locally in PowerShell 7 without publishing, run the following from the repository root. Output goes to `artifacts/`.

```powershell
$env:BongoPulseVersion = '1.7.0'
try {
    ./build.ps1
    ./tools/Prepare-Release.ps1 -Tag v1.7.0
} finally {
    Remove-Item Env:BongoPulseVersion
}
```
