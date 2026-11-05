using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace IGB.WebHost.EditorTools
{
	// The gamebox builds, from the menu (IGB Web Host) or the command line:
	//   Unity -batchmode -quit -projectPath . -executeMethod IGB.WebHost.EditorTools.Setup.<method>
	//
	//   BuildWindows    the container with a web game package built in: one zip, Build/IGBWebHost-Gamebox.zip
	//                   (also mirrored into GameboxBuild/)
	//   BuildContainer  the container alone, Build/IGBWebHost-Container.zip: it plays the package
	//                   webhost.json (the pod's config) or -webhost-package points it at
	//   BuildPackage    a web game package alone, Build/<id>-<version>.zip
	//
	// A web game package (see WebGamePackage in com.igb.webhost) is made from:
	//   HOST_DIR         the host (IGBWebHost.exe and all beside it: igb-web-host's workflow artifact);
	//                    default ../igb-web-host/electron/dist/win-unpacked
	//   CONTENT_DIR      the web games (the hub: index.html, core, games, ...); default ../igb-proto
	//   WEBGAMES         the games in it, comma separated, the first the entry; default red-light-green-light
	//   PACKAGE_ID, PACKAGE_VERSION   default igb-web-games, the date and time
	public static class Setup
	{
		const string PACKAGE = "WebGamePackage";   // (WebGamePackage.EMBEDDED: under StreamingAssets)

		static string[] Scenes() => EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
		static string Exe(string folder) => folder + "/" + PlayerSettings.productName + ".exe";

		[MenuItem("IGB Web Host/Build for Windows (gamebox, package built in)")]
		public static void BuildWindows()
		{
			string build = "Build/Windows";
			if (!Build(Exe(build))) return;
			if (!MakePackage(Path.Combine(StreamingAssets(build), PACKAGE), PackageId(), PackageVersion())) { Fail(); return; }
			Mirror(build, "GameboxBuild");
			Zip("GameboxBuild", "Build/IGBWebHost-Gamebox.zip");
		}

		[MenuItem("IGB Web Host/Build container only")]
		public static void BuildContainer()
		{
			string build = "Build/Container";
			if (!Build(Exe(build))) return;
			Zip(build, "Build/IGBWebHost-Container.zip");
		}

		[MenuItem("IGB Web Host/Build web game package")]
		public static void BuildPackage()
		{
			string id = PackageId(), version = PackageVersion();
			string folder = $"Build/Package/{id}-{version}";
			if (!MakePackage(folder, id, version)) { Fail(); return; }
			Zip(folder, $"Build/{id}-{version}.zip");
		}

		static string Env(string name, string fallback)
		{
			string v = Environment.GetEnvironmentVariable(name);
			return string.IsNullOrEmpty(v) ? fallback : v;
		}

		static string PackageId() => Env("PACKAGE_ID", "igb-web-games");
		static string PackageVersion() => Env("PACKAGE_VERSION", DateTime.Now.ToString("yyyy.MM.dd-HHmm"));

		static string StreamingAssets(string build) => Path.Combine(build, PlayerSettings.productName + "_Data", "StreamingAssets");

		static void Fail() { if (Application.isBatchMode) EditorApplication.Exit(1); }

		// A web game package at `to` (fresh): package.json, host/, content/
		static bool MakePackage(string to, string id, string version)
		{
			string sibling = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
			string hostFrom = Env("HOST_DIR", Path.Combine(sibling, "igb-web-host", "electron", "dist", "win-unpacked"));
			string contentFrom = Env("CONTENT_DIR", Path.Combine(sibling, "igb-proto"));
			if (!File.Exists(Path.Combine(hostFrom, "IGBWebHost.exe"))) { Debug.LogError($"[WebHost] no host build at {hostFrom} (IGBWebHost.exe): get it from the igb-web-host workflow, or set HOST_DIR"); return false; }
			if (!File.Exists(Path.Combine(contentFrom, "index.html"))) { Debug.LogError($"[WebHost] no web games at {contentFrom} (index.html): clone the hub there, or set CONTENT_DIR"); return false; }

			if (Directory.Exists(to)) Directory.Delete(to, true);
			CopyTree(hostFrom, Path.Combine(to, "host"));
			string packed = Path.Combine(to, "host", "resources", "content");   // (the host's own packed games, if any: the package's are used)
			if (Directory.Exists(packed)) Directory.Delete(packed, true);
			CopyTree(contentFrom, Path.Combine(to, "content"));

			var games = Env("WEBGAMES", "red-light-green-light").Split(',').Select(g => g.Trim()).Where(g => g.Length > 0).ToArray();
			var manifest = new JObject
			{
				["format"] = 1,
				["id"] = id,
				["version"] = version,
				["games"] = new JArray(games),
				["entry"] = games.FirstOrDefault() ?? "",
				["host"] = "host/IGBWebHost.exe",
				["content"] = "content",
			};
			File.WriteAllText(Path.Combine(to, "package.json"), manifest.ToString());
			Debug.Log($"[WebHost] web game package {manifest["id"]} {manifest["version"]} ({string.Join(", ", games)}) -> {to}");
			return true;
		}

		static bool Build(string path)
		{
			// (the host used to be copied into the project's StreamingAssets: gone, or every build would carry it)
			string old = Path.Combine(Application.streamingAssetsPath, "IGBWebHost");
			if (Directory.Exists(old)) { Directory.Delete(old, true); File.Delete(old + ".meta"); AssetDatabase.Refresh(); }

			var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
			{
				scenes = Scenes(),
				locationPathName = path,
				target = BuildTarget.StandaloneWindows64,
				options = BuildOptions.None,
			});
			bool ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
			Debug.Log($"[WebHost] Windows build: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, {Scenes().Length} scenes -> {path}");
			if (!ok) Fail();
			if (ok && !CopyConfig(Path.GetDirectoryName(path))) { Fail(); return false; }
			// (no package left over from an earlier build: the container's is only ever the one just made)
			string stale = Path.Combine(StreamingAssets(Path.GetDirectoryName(path)), PACKAGE);
			if (ok && Directory.Exists(stale)) Directory.Delete(stale, true);
			return ok;
		}

		// The SDK's config next to the exe, as the build tool's CopyConfigDataBuildAction does: BuildPlayer alone skips
		// it, and without InitialConfig.json (which adds the pod's c:/epb/games/config) and the flavour folders
		// (DefaultFlavor/GameConfig.json ...) a build panics on missing config
		static bool CopyConfig(string buildFolder)
		{
			string guid = AssetDatabase.FindAssets("t:GameboxInit").FirstOrDefault();
			if (guid == null) { Debug.LogError("[WebHost] no GameboxInit asset: can't find the config to copy"); return false; }

			var init = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
			string configDir = new SerializedObject(init).FindProperty("_baseConfigDirectory")?.stringValue;
			if (string.IsNullOrEmpty(configDir) || !Directory.Exists(configDir)) { Debug.LogError($"[WebHost] GameboxInit's config folder '{configDir}' doesn't exist"); return false; }

			int copied = 0;
			foreach (var file in Directory.EnumerateFiles(configDir, "*.json", SearchOption.AllDirectories))
			{
				string target = Path.Combine(buildFolder, Path.GetRelativePath(configDir, file));
				Directory.CreateDirectory(Path.GetDirectoryName(target));
				File.Copy(file, target, true);
				copied++;
			}

			Debug.Log($"[WebHost] {copied} config files from {configDir} -> {buildFolder}");
			return copied > 0;
		}

		// The Windows build, whole, into GameboxBuild/ (kept in the repo, in LFS): replaced each time, without the debug-only folder
		static void Mirror(string from, string to)
		{
			if (Directory.Exists(to)) Directory.Delete(to, true);
			CopyTree(from, to);
			Debug.Log($"[WebHost] build mirrored into {to}/");
		}

		// A folder, whole, without what never ships: the debug-only folder, dot files and folders (.git, .DS_Store, ...), node_modules
		static bool Ships(string path)
		{
			string name = Path.GetFileName(path);
			return !name.StartsWith(".") && !name.EndsWith("_DoNotShip") && name != "node_modules";
		}

		static void CopyTree(string from, string to)
		{
			Directory.CreateDirectory(to);
			foreach (var f in Directory.GetFiles(from).Where(Ships)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
			foreach (var d in Directory.GetDirectories(from).Where(Ships)) CopyTree(d, Path.Combine(to, Path.GetFileName(d)));
		}

		// A folder's contents into a zip (what ships only), the folder's files at the zip's top
		static void Zip(string from, string zipPath)
		{
			if (File.Exists(zipPath)) File.Delete(zipPath);
			string root = Path.GetFullPath(from);
			using (var zip = new ZipArchive(File.Create(zipPath), ZipArchiveMode.Create))
				AddTree(zip, root, root);
			Debug.Log($"[WebHost] {from} zipped: {zipPath} ({new FileInfo(zipPath).Length / (1024 * 1024)} MB)");
		}

		static void AddTree(ZipArchive zip, string root, string folder)
		{
			foreach (var f in Directory.GetFiles(folder).Where(Ships))
			{
				var entry = zip.CreateEntry(f.Substring(root.Length + 1).Replace('\\', '/'), System.IO.Compression.CompressionLevel.Optimal);
				using (var to = entry.Open())
				using (var file = File.OpenRead(f))
					file.CopyTo(to);
			}
			foreach (var d in Directory.GetDirectories(folder).Where(Ships)) AddTree(zip, root, d);
		}
	}
}
