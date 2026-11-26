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
#if UNITY_STANDALONE_OSX
#pragma warning disable CS0618
using System.IO;
using UnityEditor;
using UnityEditor.OSXStandalone;
using UnityEditor.Build;
using UnityEditor.Callbacks;
using UnityEngine.Rendering;
using Vuplex.WebView.Internal;

namespace Vuplex.WebView.Editor {

    public class MacBuildScript : IPreprocessBuild {

        public int callbackOrder { get => 0; }

        public void OnPreprocessBuild(BuildTarget buildTarget, string buildPath) {

            if (buildTarget != BuildTarget.StandaloneOSX) {
                return;
            }
            #if !UNITY_EDITOR_OSX
                // When building on Windows, verify that ZippedMacPlugins.zip has been unzipped first.
                var macPluginsFolder = EditorUtils.FindDirectory("Assets/Vuplex/WebView/Standalone/Mac/Plugins");
                var zippedPluginsFilePath = Path.Combine(macPluginsFolder, "ZippedMacPlugins.zip");
                if (File.Exists(zippedPluginsFilePath)) {
                    throw new BuildFailedException("3D WebView's Mac plugin files are still contained inside its ZippedMacPlugins.zip file. In order to build for macOS, please first open the project on a Mac so that the macOS Unity editor unzips the file. For more details, please see this article: https://support.vuplex.com/articles/mac-plugin-files");
                }
            #endif
            #if !VUPLEX_DISABLE_GRAPHICS_API_WARNING
                var selectedGraphicsApi = PlayerSettings.GetGraphicsAPIs(buildTarget)[0];
                var error = VXUtils.GetGraphicsApiErrorMessage(selectedGraphicsApi, new GraphicsDeviceType[] { GraphicsDeviceType.Metal });
                if (error != null) {
                    throw new BuildFailedException(error);
                }
            #endif
            #if UNITY_2020_2_OR_NEWER
                // UnityEditor.OSXStandalone.UserBuildSettings.architecture was added in 2020.2.
                var arch = UserBuildSettings.architecture;
                if (arch != OSArchitecture.ARM64) {
                    WebViewLogger.LogWarning("Unity's \"Architecture\" build setting for macOS is currently set to support Intel-based Macs. 3D WebView's default Chromium browser engine backend doesn't support Intel-based Macs, so when running on an Intel-based Mac, 3D WebView automatically falls back to using its WebKit browser engine backend instead of Chromium. For more details, please see this article: <em>https://support.vuplex.com/articles/standalone-browser-engines#apple-intel</em>");
                }
            #endif
        }

        [PostProcessBuild]
        public static void OnPostProcessBuild(BuildTarget target, string pathToBuiltProject) {

            if (target != BuildTarget.StandaloneOSX) {
                return;
            }
            // Delete all of the .meta files added by Unity because they cause a codesign mismatch
            // which causes app notarization to fail.
            var metaFiles = Directory.GetFiles(pathToBuiltProject, "*.meta", SearchOption.AllDirectories);
            foreach (var file in metaFiles) {
                File.Delete(file);
            }
        }
    }
}
#endif
