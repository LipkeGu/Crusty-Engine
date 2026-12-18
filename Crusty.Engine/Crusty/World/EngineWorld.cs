using Crusty.Engine.Common;
using Crusty.Engine.Common.Camera;
using Crusty.Engine.Crusty.Models.Interface;
using Crusty.Engine.Models;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTK.Mathematics;

namespace Crusty.Engine
{
	public class EngineWorld : IDisposable
	{
		public SkyBox Skybox { get; private set; }

		Fog fog = new Fog();

		public Models.Models Models { get; private set; } = new Models.Models();

		IList<Light> Lights;

		public ITerrain Terrain { get; private set; }

		public EngineWorld()
		{
			// Prozedurales Terrain aus Perlin-Rauschen (Groesse, Amplitude, Frequenz, Seed)
			Terrain = new Terrain(1024, 400.0f, 0.004f);
			Skybox = new SkyBox(Terrain.Width);
			
			Lights = new List<Light>
			{
				new Light(new Vector3(Terrain.Width / 2, (Skybox.Size) / 2, Terrain.Height / 2), new Vector3(1.0f)),
				new Light(new Vector3(0, (Skybox.Size)  / 2 , 0), new Vector3(1.0f))
			};

			GL.Enable(EnableCap.CullFace);
			GL.CullFace(CullFaceMode.Back);
			GL.Disable(EnableCap.CullFace);

			GL.Enable(EnableCap.DepthTest);
			GL.DepthFunc(DepthFunction.Lequal);
			GL.Disable(EnableCap.DepthTest);
		}

		public void Update(double deltatime, Vector3 rayPosition)
		{
			Skybox.Update(null, deltatime);
			Terrain.Update(deltatime);

			Models.Update(Terrain, deltatime);

			Lights.LastOrDefault().Position = rayPosition;
			foreach (var light in Lights)
				light.Update(deltatime);
		}

		public bool IsInWorld(float x, float z)
			=> x >= 0 && x < Terrain.Width && z >= 0 && z < Terrain.Height;

		/// <summary>
		/// Sichtstrahl gegen das Terrain: entlang der Richtung vorrücken, bis der
		/// Strahl unter die Terrainhoehe faellt; dann per Bisektion verfeinern.
		/// </summary>
		public bool RayCastTerrain(Vector3 origin, Vector3 direction, out Vector3 hit)
		{
			hit = Vector3.Zero;

			var maxDistance = Math.Max(Terrain.Width, Terrain.Height) * 2.0f;
			const float step = 1.0f;
			var previous = origin;

			for (var t = step; t < maxDistance; t += step)
			{
				var p = origin + direction * t;
				if (!IsInWorld(p.X, p.Z))
					return false;

				var height = Terrain.QueryHeightAt((int)p.X, (int)p.Z);
				if (p.Y <= height)
				{
					var low = previous;
					var high = p;
					for (var i = 0; i < 16; i++)
					{
						var mid = (low + high) * 0.5f;
						if (mid.Y <= Terrain.QueryHeightAt((int)mid.X, (int)mid.Z))
							high = mid;
						else
							low = mid;
					}
					hit = high;
					return true;
				}

				previous = p;
			}

			return false;
		}

		public void Render(double deltaTime, ref GameWorldTime gameWorldTime, ref ICamera camera)
		{
			GL.Enable(EnableCap.DepthTest);
			Skybox.Draw(ref gameWorldTime, ref Lights, ref fog, camera.ProjectionMatrix, camera.ViewMatrix, true);

			GL.Enable(EnableCap.CullFace);
			Terrain.Draw(ref gameWorldTime, ref Lights, ref fog, camera.ProjectionMatrix, camera.ViewMatrix);
			GL.Disable(EnableCap.CullFace);

			foreach (var light in Lights)
				light.Draw(ref gameWorldTime, ref Lights, ref fog, camera.ProjectionMatrix, camera.ViewMatrix, false);

			Models.Draw(ref gameWorldTime, ref Lights, ref fog, ref camera);

			GL.Disable(EnableCap.DepthTest);
		}

		public void Dispose()
		{
			Skybox.CleanUp();
			Terrain.CleanUp();
		}
	}
}
