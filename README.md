# IGB Web Host (Unity)

The IGB SDK side of [igb-web-host](https://github.com/electricplaybox/igb-web-host): an SDK game (`Adventure.exe`, game id `igbwebhost`) whose one scene runs a web prototype from the IGB prototype hub in the gamebox, with no Vuplex and no porting. Made from the Red Light Green Light port's SDK project (igb-games-template, Unity 6000.3.26f1, sdk.core 9.13.0, commonscenes 4.16.0).

- **The scene:** `Assets/Game/MiniGames/WebHost/Content/Scenes/WebHost.unity`. It holds WebHostScene, WallFeed and a SpoutReceiver, from the `com.immersivegamebox.webhost` package in igb-web-host.
  - **Output:** DirectSpout, Desktop or ThroughSdk.
  - **Source:** the packed prototypes, a local game folder (`C:/epb/games/webgames`) or the online hub.
  - `-webhost-content <folder or address>` on the command line overrides the source.
- **The scene list:** the commonscenes FirstHalf, then the web host (`WebHost.asset`), then the drinks menu, as in each flavour under `Assets/Configuration/Core`.
- **The host:** the Electron app, built for Windows by igb-web-host's GitHub workflow (artifact `IGBWebHost-win-x64`). The build copies it into `Assets/StreamingAssets/IGBWebHost`, which is git-ignored.

## Building

```
HOST_DIR=<the unpacked IGBWebHost-win-x64> Unity -batchmode -quit -projectPath . -executeMethod IGB.WebHost.EditorTools.Setup.BuildWindows
```

`Build/Windows/Adventure.exe`. Ship that folder without `*_DoNotShip`. It also works from the editor menu (IGB Web Host → Build for Windows). Without `HOST_DIR`, the build looks for `../igb-web-host/electron/dist/win-unpacked`.

## At a desk

**IGB → Gamebox Editor Controller → Start Gamebox**. Untick *Launch Host* on WebHostScene and run the host yourself:

```
npm run desk
```

That runs in `igb-web-host/electron`, or use `npx electron . --mode=window`. Spout is Windows only, so on a Mac use Desktop output or the host's own window.
