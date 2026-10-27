using System;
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
	 */
	public sealed class VuplexBrowser : IEmbeddedBrowser
	{
		IWebView view;
		public event Action<string> Message;
		public Texture Texture => view?.Texture;

		// (registered before any scene loads, so WebHostScene can make one)
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		static void Register() => EmbeddedBrowsers.Factory = () => new VuplexBrowser();

		public async Task Start(string url, int width, int height)
		{
			Web.SetAutoplayEnabled(true);   // (the games' sound starts without a click)
			view = Web.CreateWebView();
			await view.Init(width, height);
			view.MessageEmitted += (sender, e) => Message?.Invoke(e.Value);
			view.ConsoleMessageLogged += (sender, e) => Debug.Log("[WebHost page] " + e.Message);
			view.LoadUrl(url);
		}

		public void Post(string message) => view?.PostMessage(message);
		public void Click(Vector2 normalizedPoint) => view?.Click(normalizedPoint);

		public void Dispose()
		{
			view?.Dispose();
			view = null;
		}
	}
}
