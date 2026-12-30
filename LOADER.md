# Windows loader setup

These notes describe the BepInEx setup used for the tested Windows desktop build. If your loader and game already start successfully, leave them unchanged. Back up loader files and settings before changing them. Keep the game closed while installing.

## Stripped runtime

The tested installation used a separate `LovenseMod/Runtime` directory inside the game directory. This keeps the game's original managed assemblies intact. Use compatible, unstripped Unity Mono framework assemblies from a local installation you are authorized to use. The development setup used the following files from a Unity 6000.0.85 Windows Mono build with the game running Unity 6000.3.24f1. Compatibility with other combinations is unverified.

~~~text
Mono.Security.dll
mscorlib.dll
netstandard.dll
Newtonsoft.Json.dll
System.Configuration.dll
System.Core.dll
System.Data.dll
System.dll
System.Drawing.dll
System.Numerics.dll
System.Runtime.Serialization.dll
System.Security.dll
System.Xml.dll
System.Xml.Linq.dll
~~~

Keep the game's own UnityEngine modules. Replacing UnityEngine.CoreModule.dll caused raw input errors in testing. The runtime files are external prerequisites and should stay outside this repository.

Set `dll_search_path_override = LovenseMod\Runtime` in the existing `doorstop_config.ini`. In the `[Logging]` section of `BepInEx/config/BepInEx.cfg` set `UnityLogListening = false`. These settings address the missing `GetPEKind` method and the Unity log listener initialization error on the tested build.

## Missing graphics device ID

If startup fails on `UnityEngine.SystemInfo.get_graphicsDeviceID`, the bundled tool can rebuild the desktop loader adjustment from an original extracted BepInEx 5.4.23.2 Windows x64 archive. The script verifies the stock DLL hash, reads the adjacent Mono.Cecil.dll, and changes only the fallback in `Chainloader.get_IsHeadless`. The normal batch-mode check stays intact. The fallback assumes a desktop graphics device.

~~~powershell
.\tools\Build-LoaderFix.ps1 -OriginalDll 'D:\StockBepInEx\BepInEx\core\BepInEx.dll'
~~~

The script writes `build/loader/BepInEx.dll` and refuses to overwrite an existing output. Back up the installed `BepInEx/core/BepInEx.dll` outside the core directory and copy the generated loader there in its place. This affects the whole BepInEx installation. Do not distribute the generated loader with the plugin.

Check `BepInEx/LogOutput.log` and the Unity player log after launch. To undo these changes, restore the backed-up loader and configuration files. To remove just BongoPulse, remove its plugin DLL while the game is closed.
