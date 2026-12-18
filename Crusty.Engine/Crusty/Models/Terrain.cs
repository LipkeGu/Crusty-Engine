using Crusty.Engine.Common;
using Crusty.Engine.Crusty.Models.Interface;
using OpenTK;
using System;
using System.Collections.Generic;
using StbImageSharp;
using System.IO;
using System.Xml;
using System.Xml.Linq;
using OpenTK.Mathematics;

namespace Crusty.Engine.Models
{
	public class Terrain : Model, ITerrain
	{
		public int Width { get; set; } = 0;
		public int Height { get; set; } = 0;

		public string NormalMap { get; set; }

		public string HeightMap { get; set; }



		public Dictionary<int, Dictionary<int, float>> Heights
			= new Dictionary<int, Dictionary<int, float>>();

		public Terrain(string heightMap, string normmap) : base("Terrain",
			new Vector3(0.0f, 0.0f, 0.0f), new Vector3(0.0f), new Vector3(1f, 1f, 1f))
		{
			NormalMap = normmap;
			HeightMap = heightMap;
			Width = 1024;
			Height = 1024;

			var normalmap = ImageResult.FromMemory(File.ReadAllBytes(NormalMap), ColorComponents.RedGreenBlueAlpha);
			if (normalmap == null)
				throw new Exception($"Could not decode normal map: {NormalMap}");
			var heightmap = ImageResult.FromMemory(File.ReadAllBytes(HeightMap), ColorComponents.RedGreenBlueAlpha);
			if (heightmap == null)
				throw new Exception($"Could not decode height map: {HeightMap}");

			Width = heightmap.Width;
			Height = heightmap.Height;

			for (var z = 0; z < Height; z++)
			{
				if (!Heights.ContainsKey(z))
					Heights.Add(z, new Dictionary<int, float>());

				for (var x = 0; x < Width; x++)
				{
					// StbImageSharp liefert RGBA in Data[] (4 Bytes pro Pixel).
					var idx = (z * Width + x) * 4;
					var nr = normalmap.Data[idx];
					var ng = normalmap.Data[idx + 1];
					var nb = normalmap.Data[idx + 2];
					var height = heightmap.Data[idx + 2];

					Normals.Add(new Vector3(nr, ng, nb));
					Vertices.Add(new Vector3(x, Heights[z][x] = height, z));
				}
			}

			BuildIndices();

			UploadToVertexArray();
		}

		/// <summary>Terrain aus Perlin-Rauschen statt aus einer Hoehenkarte.</summary>
		public Terrain(int size, float amplitude, float frequency, int seed = 824693249)
			: base("Terrain", new Vector3(0.0f), new Vector3(0.0f), new Vector3(1f, 1f, 1f))
		{
			Width = size;
			Height = size;

			var noise = new PerlinNoise(seed);

			// fBm aus mehreren Oktaven: einzelnes Perlin-Rauschen ist zu flach
			// (~-0.4..0.5). Normiert liefert Fbm wieder etwa -1..1.
			const int octaves = 5;
			const double persistence = 0.5;
			const double lacunarity = 2.0;

			for (var z = 0; z < Height; z++)
			{
				Heights.Add(z, new Dictionary<int, float>());
				for (var x = 0; x < Width; x++)
				{
					double sum = 0, amp = 1, norm = 0, freq = 1;
					for (var o = 0; o < octaves; o++)
					{
						sum += noise.Noise(x * frequency * freq, 0.0, z * frequency * freq) * amp;
						norm += amp;
						amp *= persistence;
						freq *= lacunarity;
					}
					var n = sum / norm;
					Heights[z][x] = (float)((n + 1.0) * 0.5) * amplitude;
				}
			}


			// Normalen aus der Hoehenfunktion (zentrale Differenz)
			for (var z = 0; z < Height; z++)
			{
				for (var x = 0; x < Width; x++)
				{
					var height = Heights[z][x];
					var hL = HeightAt(x - 1, z);
					var hR = HeightAt(x + 1, z);
					var hD = HeightAt(x, z - 1);
					var hU = HeightAt(x, z + 1);

					Normals.Add(Vector3.Normalize(new Vector3(hL - hR, 2.0f, hD - hU)));
					Vertices.Add(new Vector3(x, height, z));
				}
			}

			BuildIndices();

			UploadToVertexArray();
		}

		private float HeightAt(int x, int z)
		{
			x = Math.Clamp(x, 0, Width - 1);
			z = Math.Clamp(z, 0, Height - 1);
			return Heights[z][x];
		}

		private void BuildIndices()
		{
			for (var i = 0; i < Height - 1; i++)
				for (var j = 0; j < Width - 1; j++)
				{
					var i0 = j + i * Width;
					var i1 = i0 + 1;
					var i2 = i0 + Width;
					var i3 = i2 + 1;

					Indices.Add(i0);
					Indices.Add(i2);
					Indices.Add(i1);
					Indices.Add(i1);
					Indices.Add(i2);
					Indices.Add(i3);
				}
		}

		public void Import()
		{
			var xml = new XmlDocument();
			xml.Load("Data/Terrains/Export.xml");
			var tiles = xml.GetElementsByTagName("Tile");

			foreach (XmlNode tile in tiles)
			{
				var vec = Functions.CreateVec3(tile.Attributes["x"].Value,
					tile.Attributes["y"].Value, tile.Attributes["z"].Value);

				Vertices.Add(vec);

				if (!Heights.ContainsKey((int)vec.Z))
					Heights.Add((int)vec.Z, new Dictionary<int, float>());

				Heights[(int)vec.Z][(int)vec.X] = vec.Y;
			}
		}

		public void Export(string name)
		{
			var terrain = new XElement("Terrain");

			foreach (var vertice in Vertices)
				terrain.Add(new XElement("Tile", new XAttribute("x", vertice.X), new XAttribute("y", vertice.Y), new XAttribute("z", vertice.Z)));

			Directory.CreateDirectory("Data/Terrains");
			XElement terraisn = new XElement("Engine", new XElement("Terrains", terrain));
			terraisn.Save("Data/Terrains/Export.xml", SaveOptions.OmitDuplicateNamespaces);
		}

		public float QueryHeightAt(int x, int z)
		{
			var terrainZ = z;
			var terrainX = x;

			var gridSquareSize = Width / (Heights.Count - 1);

			var tileX = terrainX / gridSquareSize;
			var tileZ = terrainZ / gridSquareSize;

			float xCoord = (terrainX % gridSquareSize) / gridSquareSize;
			float zCoord = (terrainZ % gridSquareSize) / gridSquareSize;

			var newHeight = 0.0f;

			if (tileX < 0 || tileX + 1 >= Heights.Count || tileZ < 0 || tileZ + 1 >= Heights.Count)
				return newHeight;

			if (xCoord <= (1 - zCoord))
			{
				newHeight = Vector3.BaryCentric(
					new Vector3(0, Heights[tileZ][tileX], 0),
					new Vector3(1, Heights[tileZ][tileX + 1], 0),
					new Vector3(0, Heights[tileZ + 1][tileX], 1),
					xCoord, zCoord).Y;
			}
			else
			{
				newHeight = Vector3.BaryCentric(new Vector3(1, Heights[tileZ][tileX + 1], 0),
					new Vector3(1, Heights[tileZ + 1][tileX + 1], 1),
					new Vector3(0, Heights[tileZ + 1][tileX], 1),
					xCoord, zCoord).Y;
			}

			return newHeight;
		}
	}
}
