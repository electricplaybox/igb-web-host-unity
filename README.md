# IGB Web Host (Unity)

The IGB SDK side of [igb-web-host](https://github.com/electricplaybox/igb-web-host): an SDK game (`Adventure.exe`, game id `igbwebhost`) whose one scene runs a web prototype from the IGB prototype hub in the gamebox, with no Vuplex and no porting. Made from the Red Light Green Light port's SDK project (igb-games-template, Unity 6000.3.26f1, sdk.core 9.13.0, commonscenes 4.16.0).

- **The scene:** `Assets/Game/MiniGames/WebHost/Content/Scenes/WebHost.unity`. It holds WebHostScene, WallFeed and a SpoutReceiver, from the `com.immersivegamebox.webhost` package in igb-web-host.
  - **Output:** DirectSpout, Desktop or ThroughSdk.
  - **Source:** the packed prototypes, a local game folder (`C:/epb/games/webgames`) or the online hub. A web game package, when there is one, takes over from it.
  - `-webhost-content <folder or address>` on the command line overrides the source; `-webhost-game <id>` the game.
- **The scene list:** the commonscenes FirstHalf, then the web host (`WebHost.asset`), then the drinks menu, as in each flavour under `Assets/Configuration/Core`.
- **The web games:** a *web game package* (the games, the Electron host that runs them, and a manifest), found from `-webhost-package`, `webhost.json` in the gamebox's config, or built into the container. See [igb-web-host's docs/deployment.md](https://github.com/electricplaybox/igb-web-host/blob/main/docs/deployment.md).

## Building

```
HOST_DIR=<the unpacked IGBWebHost-win-x64> CONTENT_DIR=<a clone of joshuakernich/igb> Unity -batchmode -quit -projectPath . -executeMethod IGB.WebHost.EditorTools.Setup.BuildWindows
```

| Method (menu IGB Web Host) | Makes |
|---|---|
| `BuildWindows` | `Build/IGBWebHost-Gamebox.zip`: the container with a package built in. Unzip and run (also mirrored into `GameboxBuild/`) |
| `BuildContainer` | `Build/IGBWebHost-Container.zip`: the container alone, to point at a package |
| `BuildPackage` | `Build/<id>-<version>.zip`: a web game package alone |

Without `HOST_DIR`, the build looks for `../igb-web-host/electron/dist/win-unpacked`; without `CONTENT_DIR`, for `../igb-proto`. `WEBGAMES` (comma separated, the first the entry), `PACKAGE_ID` and `PACKAGE_VERSION` fill in the package's manifest.

**On this branch** the web host package comes from a local checkout, `../igb-web-host` (`Packages/manifest.json`): clone it there, on its `bundle-web-content` branch.

## At a desk

**IGB → Gamebox Editor Controller → Start Gamebox**. Untick *Launch Host* on WebHostScene and run the host yourself:

```
npm run desk
```

That runs in `igb-web-host/electron`, or use `npx electron . --mode=window`. Spout is Windows only, so on a Mac use Desktop output or the host's own window.
