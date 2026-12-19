using OpenTK;
using System;
using Crusty.Engine.Common;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Crusty.Engine.Models;
using OpenTK.Input;
using Crusty.Engine.Common.Camera;
using Crusty.Engine.Crusty.Models.Interface;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Crusty.Engine
{
	public class CrustyEngine : IDisposable
	{
		public Input Input { get; private set; } = new Input();
		public Video Video { get; private set; } = new Video();

		public bool Enabled = true;

		GameWorldTime WorldTime = new GameWorldTime();
		EngineWorld EngineWorld;

		public ICamera Camera;

		/// <summary>Terrain der Welt (fuer die Minimap).</summary>
		public Models.Terrain Terrain => EngineWorld?.Terrain as Models.Terrain;

		/// <summary>Welposition der Kamera.</summary>
		public Vector3 CameraPosition => (Camera as Camera)?.Position ?? Vector3.Zero;

		/// <summary>Blickrichtung der Kamera.</summary>
		public Vector3 CameraForward => (Camera as Camera)?.Front ?? Vector3.UnitZ;

		public void PreloadModels(ref ITerrain terrain)
		{
			var path = Path.Combine(Directory.GetCurrentDirectory(), Path.Combine("Data", "Models"));
			var files = new DirectoryInfo(path).GetFiles("*.ini", SearchOption.AllDirectories).ToList();

			for (var i = 0; i < files.Count; i++)
			{
				var modelInfo = new Ini.INIFile(files[i].FullName);
				if (!modelInfo.Open())
					continue;

				var transforms = new List<Matrix4>();
				var name = modelInfo.GetValue("Global", "Name");
				var num_Pos = modelInfo.GetValue("Global", "Positions");
				var numPositions = int.Parse(num_Pos);

				// Optionale Groesse aus der ini (z.B. "Scale=100"), Default 1.
				var modelScale = new Vector3(1);
				var scaleText = modelInfo.GetSectionKeys("Global").Contains("Scale")
					? modelInfo.GetValue("Global", "Scale")
					: "";
				if (float.TryParse(scaleText, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsedScale) && parsedScale > 0f)
					modelScale = new Vector3(parsedScale);

				for (var iP = 0; iP < numPositions; iP++)
				{
					var positionParts = modelInfo.GetValue("Positions", string.Format("Position{0}", iP)).Split(";");
					var modelPosition = Functions.CreateVec3(positionParts[0], positionParts[1], positionParts[2]);

					modelPosition.Y = terrain.QueryHeightAt((int)modelPosition.X, (int)modelPosition.Z);

					var transform = Functions.CreateTransformationMatrix(modelPosition,
						new Vector3(0.0f), modelScale);

					transforms.Add(transform);
				}

				EngineWorld.Models.Add(new OBJLoader(name), transforms);
			}
		}

		public void OnKeyUp(Keys key, bool altPressed, bool shiftPressed)
		{
			Input.SetState(key, false, altPressed, shiftPressed);
		}

		public void Initialize(int width, int height)
		{
			Input.InputMouseButtonDown += (sender, e) => { };

			Input.InputKeyDown += (sender, e) =>
			{
				var camSpeed = e.ShiftPressed ? 90.525f : 50.525f;
				if (!e.Pressed)
					return;

				switch (e.Key)
				{
					case Keys.W:
						Camera.Move_Forward(camSpeed * e.DeltaTIme);
						break;
					case Keys.S:
						Camera.Move_Backward(camSpeed / (camSpeed / 2) * e.DeltaTIme);
						break;
					case Keys.A:
						Camera.Move_Left((camSpeed / 1.5f) * e.DeltaTIme);
						break;
					case Keys.D:
						Camera.Move_Right((camSpeed / 1.5f) * e.DeltaTIme);
						break;
					default:
						break;
				}
			};

			Input.Initialize();
			EngineWorld = new EngineWorld();
			WorldTime = new GameWorldTime();

			var terrain = EngineWorld.Terrain;
			PreloadModels(ref terrain);

			Camera = new Camera(new Vector3(EngineWorld.Terrain.Width / 2, 6.0f, EngineWorld.Terrain.Height / 2));
			Camera.OnResize(width, height, EngineWorld.Skybox.Size * 1.5f);
		}

		public void OnKeyDown(Keys key, bool altPressed, bool shiftPressed)
		{
			Input.SetState(key, true, altPressed, shiftPressed);
		}

		public void Update(double deltatime)
		{
			Input.Update(deltatime);

			EngineWorld.Update(deltatime, Input.RayPosition);
			WorldTime.Update();

			Camera.Update(EngineWorld.Terrain, deltatime);
		}

		public void OnMouseMove(CursorPosition cursorDelta, CursorPosition cursorPosition, bool rotateCamera = true)
		{
			// Kamera nur drehen, wenn der Cursor gegriffen ist (F10 schaltet ihn frei)
			if (rotateCamera)
				Camera.OnMouseMove(cursorDelta);

			// Bildschirmposition -> Sichtstrahl -> Auftreffpunkt auf dem Terrain.
			var direction = Functions.Unproject(cursorPosition, Camera.Width, Camera.Height,
				Camera.ProjectionMatrix, Camera.ViewMatrix);
			var cameraPosition = (Camera as Camera)?.Position ?? Vector3.Zero;

			if (EngineWorld.RayCastTerrain(cameraPosition, direction, out var hit))
				Camera.RayPosition = hit;
			else
				Camera.RayPosition = cameraPosition + direction * 10.0f;


			Input.SetMousePosition(Camera.RayPosition, cursorPosition);
		}

		private Model _pathMarker;
		private Vector3? _pathStart;

		/// <summary>Rechnet den Klick auf einen Terrainpunkt und startet ggf. die A*-Suche.</summary>
		public void OnMouseDown(bool pressed, CursorPosition position, MouseButton button)
		{
			Input.SetState(button, position, Camera.RayPosition, pressed);

			if (!pressed)
				return;

			var direction = Functions.Unproject(position, Camera.Width, Camera.Height,
				Camera.ProjectionMatrix, Camera.ViewMatrix);
			var cameraPosition = (Camera as Camera)?.Position ?? Vector3.Zero;

			if (!EngineWorld.RayCastTerrain(cameraPosition, direction, out var hit))
				return;

			Camera.RayPosition = hit;

			if (button == MouseButton.Left)
				_pathStart = hit;
			else if (button == MouseButton.Right && _pathStart.HasValue)
				ShowPath(_pathStart.Value, hit);
		}

		private void ShowPath(Vector3 start, Vector3 goal)
		{
			var path = AStar.FindPath(EngineWorld.Terrain, start, goal);
			Console.WriteLine($"[D] A*: {path.Count} waypoints ({start.X:F0},{start.Z:F0}) -> ({goal.X:F0},{goal.Z:F0})");

			if (path.Count == 0)
				return;

			_pathMarker ??= new PathMarker(0.6f);

			var transforms = new List<Matrix4>();
			var stride = Math.Max(1, path.Count / 60);
			for (var i = 0; i < path.Count; i += stride)
				transforms.Add(Functions.CreateTransformationMatrix(path[i] + new Vector3(0.0f, 0.6f, 0.0f), Vector3.Zero, Vector3.One));

			EngineWorld.Models.Add(_pathMarker, transforms);
		}

		public void OnMouseUp(bool pressed, CursorPosition position, MouseButton button)
		{
			Input.SetState(button, position, Camera.RayPosition, pressed);
		}

		public void OnResize(int width, int height)
		{
			Camera.OnResize(width, height, EngineWorld.Skybox.Size * 1.5f);
		}

		public void Render(double deltaTime, bool renderScene)
		{
			Video.BeginRender();

			GL.Enable(EnableCap.DepthTest);
			GL.Enable(EnableCap.StencilTest);

			if (renderScene)
				EngineWorld.Render(deltaTime, ref WorldTime, ref Camera);

			GL.Disable(EnableCap.DepthTest);
			GL.Disable(EnableCap.StencilTest);
		}

		public void Dispose()
		{
			EngineWorld.Dispose();
		}

		public void OnUnload()
		{
			Input.Stop();
			EngineWorld.Models.CleanUp();
		}
	}
}
