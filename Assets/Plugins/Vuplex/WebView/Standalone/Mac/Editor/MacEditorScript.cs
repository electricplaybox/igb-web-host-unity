// Copyright (c) 2026 Vuplex Inc. All rights reserved.
//
// Licensed under the Vuplex Commercial Software Library License, you may
// not use this file except in compliance with the License. You may obtain
// a copy of the License at
//
//     https://vuplex.com/commercial-library-license
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
#if UNITY_EDITOR_OSX
using System.Diagnostics;
using System.IO;
using UnityEditor;
using Vuplex.WebView.Internal;

namespace Vuplex.WebView.Editor {

    [InitializeOnLoad]
    class MacEditorScript {

        static MacEditorScript() {

            _unzipPluginsIfNeeded();

            // This removes the com.apple.quarantine attribute that
            // macOS adds to the VuplexWebViewMac.bundle plugin when it's downloaded
            // from the internet, which prevents the Unity editor from loading it.
            //
            // This is currently needed in order for the Unity
            // editor to load 3rd party plugins, because the Unity editor app doesn't
            // yet include the com.apple.security.cs.disable-library-validation
            // entitlement that's required to be able to load 3rd party bundles
            // with macOS 10.15 Catalina's hardened runtime. Without the
            // com.apple.security.cs.disable-library-validation entitlement,
            // the hardened runtime's library validation prevents an app from
            // loading libraries unless they’re either signed by Apple or signed with the
            // same team ID as the app (i.e. Unity's team ID in this case).
            //
            // References:
            // • https://developer.apple.com/documentation/bundleresources/entitlements/com_apple_security_cs_disable-library-validation
            // • https://bugzilla.mozilla.org/show_bug.cgi?id=1570840
            // • https://bugzilla.mozilla.org/show_bug.cgi?id=1470597
            var pluginPath = EditorUtils.FindDirectory("Assets/Vuplex/WebView/Standalone/Mac/Plugins/VuplexWebViewMac.bundle");
            _executeShellCommand("xattr -d com.apple.quarantine \"" + pluginPath + "\"");

            // // When Unity's Asset Store tools compress and decompress the asset, the executable permission
            // // gets stripped off of the plugin's executables. So, we add the executable permission back
            // // on here using chmod.
            var binaryRelativePaths = new string[] {
                "Contents/Frameworks/Vuplex WebView.app/Contents/MacOS/Vuplex WebView",
                "Contents/Frameworks/Vuplex WebView.app/Contents/Frameworks/Vuplex WebView Helper.app/Contents/MacOS/Vuplex WebView Helper",
                "Contents/Frameworks/Vuplex WebView.app/Contents/Frameworks/Vuplex WebView Helper (GPU).app/Contents/MacOS/Vuplex WebView Helper (GPU)",
                "Contents/Frameworks/Vuplex WebView.app/Contents/Frameworks/Vuplex WebView Helper (Plugin).app/Contents/MacOS/Vuplex WebView Helper (Plugin)",
                "Contents/Frameworks/Vuplex WebView.app/Contents/Frameworks/Vuplex WebView Helper (Renderer).app/Contents/MacOS/Vuplex WebView Helper (Renderer)"
            };
            foreach (var relativePath in binaryRelativePaths) {
                var path = Path.Combine(pluginPath, relativePath);
                _chmod("755 \"" + path + "\"");
            }
        }

        static void _chmod(string arguments) {

            var process = new Process {
                StartInfo = new ProcessStartInfo {
                    FileName = "/bin/chmod",
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = false,
                    CreateNoWindow = true
                }
            };
            process.Start();
            process.WaitForExit();
        }

        static void _executeShellCommand(string command) {

            // Escape quotes
            command = command.Replace("\"","\"\"");
            var process = new Process {
                StartInfo = new ProcessStartInfo {
                    FileName = "/bin/bash",
                    Arguments = "-c \""+ command + "\"",
                    UseShellExecute = false,
                    // This method used to set RedirectStandardOutput = true and return the result of reading
                    // process.StandardOutput.ReadToEnd(), but I discovered that when using this approach to call `unzip`,
                    // it would result in the command inexplicably pausing partway through, causing WaitForExit() to never return.
                    RedirectStandardOutput = false,
                    CreateNoWindow = true
                }
            };
            process.Start();
            process.WaitForExit();
        }

        static void _unzipPluginsIfNeeded() {

            #if !VUPLEX_INTERNAL_PUBLISH
                var macPluginsFolder = EditorUtils.FindDirectory("Assets/Vuplex/WebView/Standalone/Mac/Plugins");
                var zippedPluginsFilePath = Path.Combine(macPluginsFolder, "ZippedMacPlugins.zip");
                if (!File.Exists(zippedPluginsFilePath)) {
                    return;
                }
                WebViewLogger.Log("Unzipping the macOS plugin files contained in ZippedMacPlugins.zip to the Mac Plugins directory... For more details, see this article: <em>https://support.vuplex.com/articles/mac-plugin-files</em>");
                var tempUnzipFolderPath = FileUtil.GetUniqueTempPathInProject();
                Directory.CreateDirectory(tempUnzipFolderPath);
                // Invoke unzip from the shell because .NET's ZipFile.ExtractToDirectory() API doesn't support
                // symlinks and Unity doesn't support the TarFile.ExtractToDirectory() API added in .NET 7.
                _executeShellCommand($"unzip \"{zippedPluginsFilePath}\" -d \"{tempUnzipFolderPath}\"");
                var unzippedPaths = Directory.GetFileSystemEntries(tempUnzipFolderPath);
                foreach (var unzippedPath in unzippedPaths) {
                    var fileOrDirectoryName = Path.GetFileName(unzippedPath);
                    var destinationPath = Path.Combine(macPluginsFolder, fileOrDirectoryName);
                    // It's necessary to delete existing directories first because mv -f won't overwrite them.
                    if (Directory.Exists(destinationPath)) {
                        Directory.Delete(destinationPath, true);
                    }
                    _executeShellCommand($"mv -f \"{unzippedPath}\" \"{macPluginsFolder}\"");
                }
                _executeShellCommand($"rm -f \"{zippedPluginsFilePath}\" \"{zippedPluginsFilePath}.meta\"");
                WebViewLogger.Log($"Successfully unzipped the macOS plugin files to the Mac Plugins folder. For more details, see this article: <em>https://support.vuplex.com/articles/mac-plugin-files</em>");
            #endif
        }
    }
}
#endif
