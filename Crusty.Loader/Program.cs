using System;

namespace Crusty.Loader
{
	class Program
	{
		public static Engine.EngineLayer EngineLayer;

		[STAThread]
		static void Main(string[] args)
		{
			var width = 1280;
			var height = 720;
			var fullscreen = false;
			var debugContext = false;
#if DEBUG
			debugContext = true;
#else
			fullscreen = true;
#endif
			EngineLayer = new Engine.EngineLayer(width, height, "OpenWorld", fullscreen, debugContext);
			EngineLayer.Run();
		}
	}
}
