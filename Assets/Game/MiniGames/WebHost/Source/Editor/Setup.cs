using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace IGB.WebHost.EditorTools
{
	// Builds the gamebox's Adventure.exe with the web host packed in, from the
	// menu (IGB Web Host) or the command line:
	//   Unity -batchmode -quit -projectPath . -executeMethod IGB.WebHost.EditorTools.Setup.BuildWindows
	// The host (IGBWebHost.exe and everything beside it: the Windows build of
	// igb-web-host/electron, from its GitHub workflow) goes into
	// StreamingAssets/IGBWebHost first; it's taken from HOST_DIR if set, or
	// ../igb-web-host/electron/dist/win-unpacked.
	public static class Setup
	{
		static string[] Scenes() => EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

		[MenuItem("IGB Web Host/Build for Windows (gamebox)")]
		public static void BuildWindows()
		{
			if (!CopyHost()) { if (Application.isBatchMode) EditorApplication.Exit(1); return; }
			Build(BuildTarget.StandaloneWindows64, "Build/Windows/" + PlayerSettings.productName + ".exe");
		}

		// The Mac build (a desk, not the gamebox: no Spout there, so the chooser offers
		// Electron's window and Vuplex). The Mac host (igb-web-host/electron: npm run
		// dist-mac -> dist/mac-arm64/IGBWebHost.app, or MAC_HOST) is copied into the
		// built app afterwards with ditto, keeping its links and signature-able layout,
		// and the whole app is signed ad hoc so it runs on Apple silicon.
		//   Unity -batchmode -quit -projectPath . -executeMethod IGB.WebHost.EditorTools.Setup.BuildMac
		[MenuItem("IGB Web Host/Build for Mac (desk)")]
		public static void BuildMac()
		{
			string host = Environment.GetEnvironmentVariable("MAC_HOST");
			if (string.IsNullOrEmpty(host)) host = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "igb-web-host", "electron", "dist", "mac-arm64", "IGBWebHost.app"));
			if (!Directory.Exists(host))
			{
				Debug.LogError($"[WebHost] no Mac host at {host}: npm run dist-mac in igb-web-host/electron, or set MAC_HOST");
				if (Application.isBatchMode) EditorApplication.Exit(1);
				return;
			}
			// (the Windows host in StreamingAssets stays out of the Mac app)
			string win = Path.Combine(Application.streamingAssetsPath, "IGBWebHost"), aside = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "IGBWebHost-win-aside"));
			bool moved = false;
			if (Directory.Exists(win))
			{
				if (Directory.Exists(aside)) Directory.Delete(aside, true);
				Directory.CreateDirectory(Path.GetDirectoryName(aside));
				Directory.Move(win, aside);
				if (File.Exists(win + ".meta")) File.Move(win + ".meta", aside + ".meta");
				moved = true;
				AssetDatabase.Refresh();
			}
			string app = Path.GetFullPath("Build/Mac/IGB Web Host.app");
			bool ok;
			try { ok = Build(BuildTarget.StandaloneOSX, app); }
			finally
			{
				if (moved)
				{
					Directory.Move(aside, win);
					if (File.Exists(aside + ".meta")) File.Move(aside + ".meta", win + ".meta");
					AssetDatabase.Refresh();
				}
			}
			if (!ok) return;
			string into = Path.Combine(app, "Contents", "Resources", "Data", "StreamingAssets", "IGBWebHost");
			Directory.CreateDirectory(into);
			Run("/usr/bin/ditto", $"\"{host}\" \"{Path.Combine(into, "IGBWebHost.app")}\"");
			Run("/usr/bin/xattr", $"-cr \"{app}\"");
			Run("/usr/bin/codesign", $"--force --deep --sign - \"{app}\"");
			Debug.Log($"[WebHost] Mac app ready: {app}");
		}

		static void Run(string exe, string args)
		{
			var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true });
			string err = p.StandardError.ReadToEnd();
			p.WaitForExit();
			if (p.ExitCode != 0) Debug.LogError($"[WebHost] {exe} {args}: {err}");
		}

		// the host into StreamingAssets/IGBWebHost (fresh each time)
		static bool CopyHost()
		{
			string from = Environment.GetEnvironmentVariable("HOST_DIR");
			if (string.IsNullOrEmpty(from)) from = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "igb-web-host", "electron", "dist", "win-unpacked"));
			if (!File.Exists(Path.Combine(from, "IGBWebHost.exe")))
			{
				Debug.LogError($"[WebHost] no host build at {from} (IGBWebHost.exe): get it from the igb-web-host workflow, or set HOST_DIR");
				return false;
			}
			string to = Path.Combine(Application.streamingAssetsPath, "IGBWebHost");
			if (Directory.Exists(to)) Directory.Delete(to, true);
			Copy(from, to);
			// (no games packed in for now: they come from the hub online, or a folder on the pod)
			string packed = Path.Combine(to, "resources", "content");
			if (Directory.Exists(packed)) Directory.Delete(packed, true);
			Debug.Log($"[WebHost] host copied: {from} -> {to}");
			AssetDatabase.Refresh();
			return true;
		}

		static void Copy(string from, string to)
		{
			Directory.CreateDirectory(to);
			foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
			foreach (var d in Directory.GetDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d)));
		}

		static bool Build(BuildTarget target, string path)
		{
			var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
			{
				scenes = Scenes(),
				locationPathName = path,
				target = target,
				options = BuildOptions.None,
			});
			Debug.Log($"[WebHost] {target} build: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, {Scenes().Length} scenes -> {path}");
			if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
			if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded && target == BuildTarget.StandaloneWindows64) Mirror(System.IO.Path.GetDirectoryName(path), "GameboxBuild");
			return report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
		}
	
		// The Windows build, whole, into GameboxBuild/ (kept in the repo, in LFS): replaced each time, without the debug-only folder
		static void Mirror(string from, string to)
		{
			if (System.IO.Directory.Exists(to)) System.IO.Directory.Delete(to, true);
			CopyTree(from, to);
			Debug.Log($"[WebHost] build mirrored into {to}/");
		}

		static void CopyTree(string from, string to)
		{
			System.IO.Directory.CreateDirectory(to);
			foreach (var f in System.IO.Directory.GetFiles(from)) if (System.IO.Path.GetFileName(f) != ".DS_Store") System.IO.File.Copy(f, System.IO.Path.Combine(to, System.IO.Path.GetFileName(f)), true);
			foreach (var d in System.IO.Directory.GetDirectories(from)) if (!d.EndsWith("_DoNotShip")) CopyTree(d, System.IO.Path.Combine(to, System.IO.Path.GetFileName(d)));
		}
}
}
