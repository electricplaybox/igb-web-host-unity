using System;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Vuplex.WebView;

namespace IGB.WebHost.Game
{
	/*
	 * The browser inside Unity for Output.InUnity: Vuplex 3D WebView (the
	 * team's licence, as igb-content-prototypes' WebPageViewer scene uses),
	 * one off-screen web view the size of the three walls. The page sees what
	 * it always has under Vuplex: window.vuplex, the tracking string, clicks.
	 *
	 * Where Vuplex never gives the page its window.vuplex (Windows in a
	 * Parallels VM: every PostMessage throws "vuplex is not defined" in the
	 * page), a stand-in goes in once the page has loaded: messages in by
	 * running script, messages out by a tagged console line.
	 */
	public sealed class VuplexBrowser : IEmbeddedBrowser
	{
		IWebView view;
		bool standIn;   // (the page has our window.vuplex, not Vuplex's)
		public event Action<string> Message;
		public Texture Texture => view?.Texture;

		const string OutTag = "[igb>unity]";
		const string StandIn = @"(function () {
	if (window.vuplex && !window.vuplex.__igb) return 'vuplex';
	if (!window.__igbPost) {
		var listeners = [];
		window.vuplex = {
			__igb: true,
			postMessage: function (m) { console.log('" + OutTag + @"' + (typeof m === 'string' ? m : JSON.stringify(m))); },
			addEventListener: function (type, f) { if (type === 'message') listeners.push(f); },
			removeEventListener: function (type, f) { var i = listeners.indexOf(f); if (i >= 0) listeners.splice(i, 1); }
		};
		window.__igbPost = function (data) { for (var i = 0; i < listeners.length; i++) listeners[i]({ data: data }); };
		window.dispatchEvent(new Event('vuplexready'));
	}
	return 'stand-in';
})()";

		// (registered before any scene loads, so WebHostScene can make one)
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		static void Register() => EmbeddedBrowsers.Factory = () => new VuplexBrowser();

		public async Task Start(string url, int width, int height)
		{
			Web.SetAutoplayEnabled(true);   // (the games' sound starts without a click)
			view = Web.CreateWebView();
			await view.Init(width, height);
			view.MessageEmitted += (sender, e) => Message?.Invoke(e.Value);
			view.ConsoleMessageLogged += (sender, e) =>
			{
				if (e.Message.StartsWith(OutTag)) Message?.Invoke(e.Message.Substring(OutTag.Length));
				else Debug.Log("[WebHost page] " + e.Message);
			};
			view.LoadProgressChanged += async (sender, e) =>
			{
				if (e.Type != ProgressChangeType.Finished) return;
				standIn = false;
				string got = await view.ExecuteJavaScript(StandIn);
				standIn = got != null && got.Contains("stand-in");
				Debug.Log("[WebHost] page messages: " + (standIn ? "our stand-in window.vuplex (Vuplex gave the page none)" : "Vuplex's window.vuplex"));
			};
			view.LoadUrl(url);
		}

		public void Post(string message)
		{
			if (view == null || !view.IsInitialized) return;   // (tracking starts before the webview is ready)
			if (standIn) view.ExecuteJavaScript("window.__igbPost && window.__igbPost(" + JsString(message) + ")");
			else view.PostMessage(message);
		}

		public void Click(Vector2 normalizedPoint) => view?.Click(normalizedPoint);

		static string JsString(string s)
		{
			var b = new StringBuilder(s.Length + 8).Append('"');
			foreach (char c in s)
			{
				switch (c)
				{
					case '"': b.Append("\\\""); break;
					case '\\': b.Append("\\\\"); break;
					case '\n': b.Append("\\n"); break;
					case '\r': b.Append("\\r"); break;
					case (char)0x2028: b.Append("\\u2028"); break;
					case (char)0x2029: b.Append("\\u2029"); break;
					default: if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4")); else b.Append(c); break;
				}
			}
			return b.Append('"').ToString();
		}

		public void Dispose()
		{
			view?.Dispose();
			view = null;
		}
	}
}
