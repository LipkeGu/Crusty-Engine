using System;
using System.Collections.Generic;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using Crusty.Engine.Common;
using Crusty.Engine.Common.Camera;
using Crusty.Engine.Crusty.Models.Interface;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Crusty.Engine.Models
{
	public class Models
	{
		public Dictionary<Model, List<Matrix4>> Instances;

		public Models()
		{
			Instances = new Dictionary<Model, List<Matrix4>>();
		}

		public void Add(Model model, Matrix4 transform)
		{
			Add(model, new List<Matrix4> { transform });
		}

		public void Add(Model model, List<Matrix4> transform)
		{
			if (Instances.ContainsKey(model))
				Instances[model] = transform;
			else
				Instances.Add(model, transform);
		}

		public void Draw(ref GameWorldTime worldTime, ref IList<Light> light, ref Fog fog, ref ICamera camera)
		{
			foreach (var instance in Instances)
			{
				// Kein Hardware-Instancing: die Vertex-Attribut-Divisoren werden beim
				// Upload nicht fuer Per-Instanz-Daten gesetzt. Stattdessen bekommt jede
				// Instanz ihre eigene Modellmatrix und wird einzeln gezeichnet.
				foreach (var transform in instance.Value)
				{
					instance.Key.ModelMatrix = transform;
					instance.Key.Draw(ref worldTime, ref light, ref fog, camera.ProjectionMatrix, camera.ViewMatrix);
				}
			}
		}

		internal void Dispose()
		{
			foreach (var model in Instances)
				model.Key.Dispose();

			Instances.Clear();
		}

		internal void CleanUp()
		{
			foreach (var model in Instances)
				model.Key.CleanUp();
		}

		internal void Update(ITerrain terrain, double deltatime)
		{
			foreach (var model in Instances)
				model.Key.Update(terrain, deltatime, false);
		}
	}
}
