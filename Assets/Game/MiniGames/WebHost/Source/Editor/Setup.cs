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

		static void Build(BuildTarget target, string path)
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
		}
	}
}
