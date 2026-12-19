using ImGuiNET;
using Crusty.Engine.UI;
using OpenTK;
using OpenTK.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Input;
using System;
using System.Collections.Generic;
using System.Drawing;
using OpenTK.Mathematics;
using OpenTK.Windowing;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.Common;
using Window = Crusty.Engine.UI.Window;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Crusty.Engine
{
	public class EngineLayer : GameWindow, IDisposable
	{
		private ImGuiController ImGuiController;
		private Minimap Minimap;
		public static Dictionary<string, IControl> GUIWIndows = new Dictionary<string, IControl>();

		public static CrustyEngine Engine { get; set; }

		private Vector2 lastPost;
		private double deltaTime = 0;
		bool hideCursor = true;
		bool firstMouse = true;

		FrameBuffer FrameBuffer;

		public static int GLVerMajor = 4;
		public static int GLVerMinor = 3;

		private int Width => ClientSize.X;
		private int Height => ClientSize.Y;

		private void openGL_GUI_Content()
		{
			ImGui.LabelText(GL.GetString(StringName.Renderer), "Renderer: ");
			ImGui.LabelText(GL.GetString(StringName.Vendor), "Vendor: ");
			ImGui.LabelText(GL.GetString(StringName.Version), "Version: ");
			ImGui.LabelText(string.Format("{0}x{1}", Width, Height), "Auflösung: ");
		}

		// OpenTK 4 hat GraphicsMode/DisplayDevice/GraphicsContextFlags abgeschafft:
		// Fenster- und Kontextwunsch liegen in GameWindowSettings/NativeWindowSettings.
		public EngineLayer(int width, int height, string title, bool fullscreen = false, bool debugContext = false)
			: base(new GameWindowSettings { UpdateFrequency = 60.0 },
				   new NativeWindowSettings
				   {
					   ClientSize = new Vector2i(width, height),
					   Title = title,
					   APIVersion = new Version(GLVerMajor, GLVerMinor),
					   Profile = ContextProfile.Core,
					   Flags = debugContext
						   ? ContextFlags.ForwardCompatible | ContextFlags.Debug
						   : ContextFlags.ForwardCompatible,
					   WindowState = fullscreen ? WindowState.Fullscreen : WindowState.Normal
				   })
		{
			lastPost = new Vector2(ClientSize.X / 2f, ClientSize.Y / 2f);
			CursorState = CursorState.Grabbed;

			GUIWIndows.Add("main0", new Window("OpenGL Info", openGL_GUI_Content));
			var minimapWindow = new Window("Minimap", () => Minimap?.DrawImGui())
			{
				// kein AlwaysAutoResize -> Fenster ist frei skalierbar
				Flags = ImGuiWindowFlags.AlwaysUseWindowPadding
			};
			GUIWIndows.Add("minimap", minimapWindow);

			GUIWIndows.Add("main1", new Window("Crusty Engine", () =>
			{
				var mRay = Engine.Camera.RayPosition;
				ImGui.LabelText(string.Format("X: {0} Y: {1} Z: {2}", mRay.X, mRay.Y, mRay.Z), "MouseRay: ");
				ImGui.LabelText(string.Format("{0} (MS: {1})", Math.Round(UpdateFrequency,1), Math.Round(UpdateTime * 1000,2)), "FPS");
				ImGui.Checkbox("Render Scene", ref Engine.Enabled);
				ImGui.ColorPicker4("ClearColor", ref Engine.Video.RendererState.ClearColor);
			}));

			Engine = new CrustyEngine();
		}

		public override void Dispose()
		{
			Engine.Dispose();
			FrameBuffer.Dispose();
			Minimap?.Dispose();
			base.Dispose();
		}

		protected override void OnKeyDown(KeyboardKeyEventArgs e)
		{
			if (e.Key == Keys.Escape)
				Close();
			else if (e.Key == Keys.F10)
			{
				if (hideCursor)
				{
					CursorState = CursorState.Normal;
					hideCursor = false;
				}
				else
				{
					hideCursor = true;
					CursorState = CursorState.Grabbed;
				}

				// Positions-Delta neu synchronisieren, sonst springt die Kamera
				firstMouse = true;
			}
			else
				Engine.OnKeyDown(e.Key, e.Alt, e.Shift);

			base.OnKeyDown(e);
		}

		protected override void OnKeyUp(KeyboardKeyEventArgs e)
		{
			Engine.OnKeyUp(e.Key, e.Alt, e.Shift);
			base.OnKeyUp(e);
		}

		protected override void OnLoad()
		{
			GL.ClearColor(Color4.Black);
			Engine.Initialize(Width, Height);

			MousePosition = new Vector2(ClientSize.X / 2f, ClientSize.Y / 2f);
			ImGuiController = new ImGuiController(Width, Height);
			FrameBuffer = new FrameBuffer(Width, Height);
			Minimap = new Minimap();
			base.OnLoad();
		}

		protected override void OnMouseLeave()
		{
			base.OnMouseLeave();
		}

		protected override void OnMouseMove(MouseMoveEventArgs e)
		{
			if (firstMouse)
			{
				lastPost = new Vector2(e.Position.X, e.Position.Y);
				firstMouse = false;
			}
			else
			{
				var deltaX = e.Position.X - lastPost.X;
				var deltaY = e.Position.Y - lastPost.Y;

				lastPost = new Vector2(e.Position.X, e.Position.Y);
				// Kamera dreht nur bei gegriffenem Cursor (F10 = Cursor frei)
				Engine.OnMouseMove(new CursorPosition(deltaX, deltaY), new CursorPosition(e.Position.X, e.Position.Y), hideCursor);
			}


			base.OnMouseMove(e);
		}

		protected override void OnMouseUp(MouseButtonEventArgs e)
		{
			Engine.OnMouseUp(e.IsPressed, new CursorPosition(MousePosition.X, MousePosition.Y), e.Button);
			base.OnMouseUp(e);
		}

		protected override void OnMouseDown(MouseButtonEventArgs e)
		{
			Engine.OnMouseDown(e.IsPressed, new CursorPosition(MousePosition.X, MousePosition.Y), e.Button);
			base.OnMouseDown(e);
		}

		protected override void OnMouseWheel(MouseWheelEventArgs e)
		{
			base.OnMouseWheel(e);
		}

		protected override void OnRenderFrame(FrameEventArgs e)
		{
			deltaTime = e.Time;
			FrameBuffer.Render(Engine.Render, deltaTime, Engine.Enabled);

			// Minimap-Textur aktualisieren (Muster 256x256 um die Kamera)
			Minimap?.Update(Engine.Terrain, Engine.CameraPosition, Engine.CameraForward);

			foreach (var item in GUIWIndows.Values)
				item.Draw();
			
			ImGuiController.Render();

			SwapBuffers();

			base.OnRenderFrame(e);
		}

		protected override void OnResize(ResizeEventArgs e)
		{
			if (Width <= 0 || Height <= 0)
				return;

			GL.Viewport(0, 0, Width, Height);
			
			FrameBuffer.OnResize(Width, Height);
			Engine.OnResize(Width, Height);
			ImGuiController.WindowResized(Width, Height);
			base.OnResize(e);
		}

		protected override void OnUnload()
		{
			Engine.OnUnload();

			base.OnUnload();
		}

		protected override void OnUpdateFrame(FrameEventArgs e)
		{
			Engine.Update(e.Time);
			ImGuiController.Update(this, (float)e.Time);
			base.OnUpdateFrame(e);
		}
	}
}
