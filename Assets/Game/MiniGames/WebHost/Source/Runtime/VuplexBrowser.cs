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
	 *
	 * Vuplex's own texture is the page top row first (its prefabs' meshes turn
	 * it the right way up), so it's copied each frame into one that's upright
	 * for Unity, and that's what Texture gives.
	 */
	public sealed class VuplexBrowser : IEmbeddedBrowser
	{
		IWebView view;
		RenderTexture upright;
		Flipper flipper;
		public event Action<string> Message;
		public Texture Texture => upright;

		// (registered before any scene loads, so WebHostScene can make one)
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		static void Register() => EmbeddedBrowsers.Factory = () => new VuplexBrowser();

		public async Task Start(string url, int width, int height)
		{
			Web.SetAutoplayEnabled(true);   // (the games' sound starts without a click)
			var created = Web.CreateWebView();
			view = created;
			await created.Init(width, height);
			if (view != created) { created.Dispose(); return; }   // (disposed, or started again, while it was starting)
			view.MessageEmitted += (sender, e) => Message?.Invoke(e.Value);
			view.ConsoleMessageLogged += (sender, e) => Debug.Log("[WebHost page] " + e.Message);

			upright = new RenderTexture(width, height, 0) { name = "WebHost page" };
			flipper = new GameObject("WebHost page flipper") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Flipper>();
			flipper.Tick = Flip;

			view.LoadUrl(url);
		}

		// the page, upside down, into upright
		void Flip()
		{
			if (view?.Texture != null && upright != null) Graphics.Blit(view.Texture, upright, new Vector2(1, -1), new Vector2(0, 1));
		}

		public void Post(string message) => view?.PostMessage(message);
		public void Click(Vector2 normalizedPoint) => view?.Click(normalizedPoint);

		public void Dispose()
		{
			if (flipper != null) UnityEngine.Object.Destroy(flipper.gameObject);
			flipper = null;
			if (upright != null) { upright.Release(); UnityEngine.Object.Destroy(upright); }
			upright = null;
			view?.Dispose();
			view = null;
		}

		// (VuplexBrowser isn't a MonoBehaviour: this gives it a LateUpdate)
		sealed class Flipper : MonoBehaviour
		{
			public Action Tick;
			void LateUpdate() => Tick?.Invoke();
		}
	}
}
