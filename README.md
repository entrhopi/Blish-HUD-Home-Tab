# Blish-HUD-Home-Tab

A configurable Home tab for Blish HUD with four quadrants.

Each quadrant can be assigned a block from the module settings:

- Latest News
- Latest Game Update
- GW2 News
- Wizard's Vault Daily
- Wizard's Vault Weekly
- Blish Modules
- Module Updates
- New Modules
- Upcoming Events
- None

Assignments are unique and apply immediately. The default layout matches the original Home tab layout.

Block headings, module messages, GW2 news, game update notes, upcoming events, and Wizard's Vault daily and weekly objectives follow the language configured in Blish HUD (English, German, French, or Spanish). The Blish module package feeds remain English.

## Build

```powershell
dotnet build Home-Tab\HomeTab.csproj -c Release
```

The packaged module is written to `Home-Tab\bin\x64\Release\HomeTab.bhm`.

## Debugging

`Home-Tab\Properties\launchSettings.json` provides two Visual Studio debug profiles that launch
Blish HUD from `C:\Projects\Blish.HUD\Blish HUD.exe`:

- **Run with Blish HUD** - overlays Guild Wars 2 with the freshly built debug module.
- **Run with Powershell HUD** - overlays a PowerShell console instead of the game:

  ```text
  --debug --module "$(ProjectDir)$(OutputPath)$(TargetName).bhm" -p powershell -w ConsoleWindowClass
  ```

Select the profile from Visual Studio's debug target dropdown and press **F5**. The
module path is generated from `$(ProjectDir)$(OutputPath)$(TargetName).bhm`, so it
follows the active build configuration automatically.

## External blocks

Other Blish modules can provide Home tab blocks through `HomeTab.Contracts.dll`.

Reference `HomeTab.Contracts.dll` from your module and declare a dependency on Home Tab in your module manifest.

Implement `entrhopi.HomeTab.Contracts.IHomeTabBlock`:

```csharp
public sealed class MyBlock : IHomeTabBlock
{
    public string Id => "my.module.my-block";
    public string DisplayName => "My Block";

    public Control CreateContent()
    {
        return new Panel(); // Add your controls here.
    }
}
```

Implement and register a provider when your module loads:

```csharp
public sealed class MyProvider : IHomeTabBlockProvider
{
    public string ProviderId => "my.module";

    public IEnumerable<IHomeTabBlock> GetBlocks()
    {
        yield return new MyBlock();
    }
}

// OnModuleLoaded
HomeTabBlockRegistry.Register(this.provider);

// Unload
HomeTabBlockRegistry.Unregister(this.provider);
```

Block IDs must be stable and unique. Prefix them with your module namespace. The Home tab renders the quadrant header using `DisplayName` and gives the returned control the full content area.
