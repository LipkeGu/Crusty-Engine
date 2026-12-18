using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using Crusty.Engine.Crusty.Models.Interface;

namespace Crusty.Engine.Common
{
	/// <summary>
	/// A*-Wegsuche auf dem Terrain-Raster (8 Nachbarn, Oktil-Distanz).
	/// Zellen mit zu grossem Hoehensprung gelten als nicht begehbar.
	/// </summary>
	public static class AStar
	{
		private static readonly (int dx, int dz, float cost)[] Neighbors =
		{
			(1, 0, 1.0f), (-1, 0, 1.0f), (0, 1, 1.0f), (0, -1, 1.0f),
			(1, 1, 1.41421356f), (1, -1, 1.41421356f), (-1, 1, 1.41421356f), (-1, -1, 1.41421356f),
		};

		/// <summary>Liefert die Wegpunkte (x,z auf dem Raster, y = Terrainhoehe), leer wenn kein Weg.</summary>
		public static List<Vector3> FindPath(ITerrain terrain, Vector3 start, Vector3 goal, float maxStepHeight = 6.0f)
		{
			var path = new List<Vector3>();
			if (terrain == null)
				return path;

			var width = terrain.Width;
			var height = terrain.Height;
			if (width <= 0 || height <= 0)
				return path;

			var sx = Math.Clamp((int)MathF.Floor(start.X), 0, width - 1);
			var sz = Math.Clamp((int)MathF.Floor(start.Z), 0, height - 1);
			var gx = Math.Clamp((int)MathF.Floor(goal.X), 0, width - 1);
			var gz = Math.Clamp((int)MathF.Floor(goal.Z), 0, height - 1);

			// Knoten-Id = z * width + x
			var startNode = sz * width + sx;
			var goalNode = gz * width + gx;

			if (startNode == goalNode)
			{
				path.Add(new Vector3(sx + 0.5f, terrain.QueryHeightAt(sx, sz), sz + 0.5f));
				return path;
			}

			var gScore = new Dictionary<int, float> { [startNode] = 0.0f };
			var cameFrom = new Dictionary<int, int>();
			var open = new PriorityQueue<int, float>();
			open.Enqueue(startNode, Heuristic(sx, sz, gx, gz));

			while (open.Count > 0)
			{
				var current = open.Dequeue();
				if (current == goalNode)
					return Reconstruct(cameFrom, current, terrain, width);

				var cx = current % width;
				var cz = current / width;
				var ch = terrain.QueryHeightAt(cx, cz);
				var cScore = gScore[current];

				foreach (var (dx, dz, cost) in Neighbors)
				{
					var nx = cx + dx;
					var nz = cz + dz;
					if (nx < 0 || nz < 0 || nx >= width || nz >= height)
						continue;

					var nh = terrain.QueryHeightAt(nx, nz);
					var heightDiff = MathF.Abs(nh - ch);
					if (heightDiff > maxStepHeight)
						continue;

					var neighbor = nz * width + nx;
					var tentative = cScore + cost + heightDiff * 0.1f;

					if (gScore.TryGetValue(neighbor, out var known) && tentative >= known)
						continue;

					gScore[neighbor] = tentative;
					cameFrom[neighbor] = current;
					open.Enqueue(neighbor, tentative + Heuristic(nx, nz, gx, gz));
				}
			}

			return path; // kein Weg
		}

		private static float Heuristic(int x, int z, int gx, int gz)
		{
			var dx = Math.Abs(x - gx);
			var dz = Math.Abs(z - gz);
			return Math.Max(dx, dz) + 0.41421356f * Math.Min(dx, dz);
		}

		private static List<Vector3> Reconstruct(Dictionary<int, int> cameFrom, int current, ITerrain terrain, int width)
		{
			var path = new List<Vector3>();
			var node = current;

			while (true)
			{
				var x = node % width;
				var z = node / width;
				path.Add(new Vector3(x + 0.5f, terrain.QueryHeightAt(x, z), z + 0.5f));

				if (!cameFrom.TryGetValue(node, out var previous))
					break;
				node = previous;
			}

			path.Reverse();
			return path;
		}
	}
}
