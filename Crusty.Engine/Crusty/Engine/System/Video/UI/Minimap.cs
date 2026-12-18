using System;
using System.Collections.Generic;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using Crusty.Engine.Models;

namespace Crusty.Engine
{
	/// <summary>
	/// Minimap oben rechts: Hoehenkarte des Terrains (CPU-seitig erzeugt) mit
	/// Kamera-Marker. Wird als 2D-Overlay in NDC gezeichnet - ohne Matrizen,
	/// damit keine Konventionen dazwischenfunken.
	/// </summary>
	public class Minimap : IDisposable
	{
		private readonly Shader _mapShader = new Shader();
		private readonly Shader _markerShader = new Shader();

		private readonly VertexArray _quad = new VertexArray();
		private readonly VertexArray _marker = new VertexArray();

		private int _texId;
		private bool _mapBuilt;
		private float _worldWidth = 1.0f;
		private float _worldHeight = 1.0f;

		/// <summary>Kantenlaenge der Minimap als Anteil der kleineren Fensterdimension.</summary>
		public float SizeFraction { get; set; } = 0.10f;

		/// <summary>Mindest-/Maximalgroesse in Pixeln.</summary>
		public int MinSize { get; set; } = 64;
		public int MaxSize { get; set; } = 320;

		/// <summary>Abstand zum Fensterrand als Anteil der Kartenkante.</summary>
		public float MarginFraction { get; set; } = 0.08f;

		/// <summary>Weltgroesse des Ausschnitts um die Kamera herum (z.B. 256 Einheiten).</summary>
		public float ViewSizeWorld { get; set; } = 256.0f;

		/// <summary>Groesse des Kamera-Pfeils als Anteil der Kartenkante.</summary>
		public float MarkerSize { get; set; } = 0.09f;

		public Minimap()
		{
			_mapShader.Create("Data/Shaders/Minimap.glsl");
			_markerShader.Create("Data/Shaders/MinimapMarker.glsl");

			// Quad in 0..1, Position und TexCoord identisch
			_quad.Create();
			// TexCoords: Zeile 0 der Textur (z=0) soll oben in der Karte liegen.
			_quad.Upload(new List<Vector2>
			{
				new Vector2(0.0f, 0.0f),
				new Vector2(0.0f, 1.0f),
				new Vector2(1.0f, 1.0f),

				new Vector2(0.0f, 0.0f),
				new Vector2(1.0f, 1.0f),
				new Vector2(1.0f, 0.0f),
			});
			_quad.Upload(new List<Vector2>
			{
				new Vector2(0.0f, 1.0f),
				new Vector2(0.0f, 0.0f),
				new Vector2(1.0f, 0.0f),

				new Vector2(0.0f, 1.0f),
				new Vector2(1.0f, 0.0f),
				new Vector2(1.0f, 1.0f),
			});

			// Marker: eigenes VAO mit einem Vertexbuffer (Position)
			_marker.Create();
			_marker.Upload(new List<Vector2>
			{
				new Vector2(0.0f, 0.0f),
				new Vector2(0.0f, 0.0f),
				new Vector2(0.0f, 0.0f),
			});

			GL.GenTextures(1, out _texId);
		}

		/// <summary>Zeichnet die Minimap in die obere rechte Ecke des Fensters.</summary>
		public void Render(Terrain terrain, Vector3 cameraPosition, Vector3 cameraForward, int width, int height)
		{
			if (terrain == null || width <= 0 || height <= 0)
				return;

			// Quadratisch, 10 % der kleineren Fensterdimension
			var mapSize = Math.Clamp((int)(Math.Min(width, height) * SizeFraction), MinSize, MaxSize);
			var margin = Math.Max(4, (int)(mapSize * MarginFraction));

			if (!_mapBuilt)
			{
				BuildHeightTexture(terrain);
				_mapBuilt = true;
			}

			// NDC-Rechteck fuer die obere rechte Ecke.
			// NDC-Y zeigt nach oben: Bildzeile 0 (oben) -> +1.
			var left = (float)(width - mapSize - margin) / width * 2.0f - 1.0f;
			var right = (float)(width - margin) / width * 2.0f - 1.0f;
			var top = 1.0f - (float)margin / height * 2.0f;
			var bottom = 1.0f - (float)(margin + mapSize) / height * 2.0f;

			// Quad-Eckpunkte direkt in NDC (keine Uniforms -> keine Konventionsfallen)
			UpdatePositions(left, bottom, right, top);

			// Ausschnitt: 256x256 Welt-Einheiten um die Kamera
			var worldW = Math.Max(1, terrain.Width);
			var worldH = Math.Max(1, terrain.Height);
			_worldWidth = worldW;
			_worldHeight = worldH;
			var viewSize = Math.Min(ViewSizeWorld, Math.Min(worldW, worldH));

			var du = viewSize / worldW;
			var dv = viewSize / worldH;
			var u0 = Math.Clamp(cameraPosition.X / worldW - du / 2.0f, 0.0f, 1.0f - du);
			var v0 = Math.Clamp(cameraPosition.Z / worldH - dv / 2.0f, 0.0f, 1.0f - dv);

			UpdateTexCoords(u0, v0, du, dv);

			GL.Enable(EnableCap.Blend);
			GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

			// Karte
			GL.ActiveTexture(TextureUnit.Texture0);
			GL.BindTexture(TextureTarget.Texture2D, _texId);

			_quad.Draw(_mapShader);

			GL.BindTexture(TextureTarget.Texture2D, 0);

			// Kamera-Marker (im Ausschnitt)
			DrawCameraMarker(cameraPosition, cameraForward, u0, v0, du, dv, left, bottom, right, top);

			GL.Disable(EnableCap.Blend);
		}

		/// <summary>Hoehenkarte des Terrains als Textur (RGBA, runtergerechnet).</summary>
		private void BuildHeightTexture(Terrain terrain)
		{
			const int resolution = 256;

			var width = Math.Max(1, terrain.Width);
			var height = Math.Max(1, terrain.Height);

			float min = float.MaxValue;
			float max = float.MinValue;
			foreach (var row in terrain.Heights.Values)
			{
				foreach (var h in row.Values)
				{
					if (h < min) min = h;
					if (h > max) max = h;
				}
			}
			if (min > max)
			{
				min = 0;
				max = 1;
			}

			var pixels = new byte[resolution * resolution * 4];
			for (var y = 0; y < resolution; y++)
			{
				for (var x = 0; x < resolution; x++)
				{
					var tx = Math.Clamp((int)((double)x / resolution * width), 0, width - 1);
					var tz = Math.Clamp((int)((double)y / resolution * height), 0, height - 1);

					var h = terrain.QueryHeightAt(tx, tz);
					var value = (float)Math.Clamp((h - min) / Math.Max(0.0001f, max - min), 0.0f, 1.0f);

					var idx = (y * resolution + x) * 4;
					pixels[idx + 0] = (byte)(40 + value * 215);
					pixels[idx + 1] = (byte)(70 + value * 185);
					pixels[idx + 2] = (byte)(120 - value * 60);
					pixels[idx + 3] = 255;
				}
			}

			GL.BindTexture(TextureTarget.Texture2D, _texId);
			GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, resolution, resolution, 0,
				PixelFormat.Rgba, PixelType.UnsignedByte, pixels);
			GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)All.Linear);
			GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)All.Linear);
			GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
			GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
			GL.BindTexture(TextureTarget.Texture2D, 0);
		}

		/// <summary>Quad-Eckpunkte in NDC (oben rechts) setzen.</summary>
		private void UpdatePositions(float left, float bottom, float right, float top)
		{
			var pos = new List<Vector2>
			{
				new Vector2(left, bottom),
				new Vector2(left, top),
				new Vector2(right, top),
				new Vector2(left, bottom),
				new Vector2(right, top),
				new Vector2(right, bottom),
			};

			_quad.VertexBuffers[0].Update(pos);
		}

		/// <summary>TexCoords auf das Ausschnitt-Fenster (u0/v0 + Groesse du/dv) setzen.</summary>
		private void UpdateTexCoords(float u0, float v0, float du, float dv)
		{
			// Vertexreihenfolge des Quads: (0,0) (0,1) (1,1) (0,0) (1,1) (1,0)
			var uv = new List<Vector2>
			{
				new Vector2(u0, v0),
				new Vector2(u0, v0 + dv),
				new Vector2(u0 + du, v0 + dv),
				new Vector2(u0, v0),
				new Vector2(u0 + du, v0 + dv),
				new Vector2(u0 + du, v0),
			};

			_quad.VertexBuffers[1].Update(uv);
		}

		/// <summary>Kamera-Marker (Dreieck) im Minimap-Quadrat (Ausschnitt u0/v0/du/dv).</summary>
		private void DrawCameraMarker(Vector3 cameraPosition, Vector3 cameraForward,
			float u0, float v0, float du, float dv,
			float left, float bottom, float right, float top)
		{
			// Weltposition -> 0..1 innerhalb des Ausschnitts
			var u = (float)((cameraPosition.X / Math.Max(1, _worldWidth) - u0) / du);
			var v = (float)((cameraPosition.Z / Math.Max(1, _worldHeight) - v0) / dv);

			var forward = new Vector2(cameraForward.X, cameraForward.Z);
			if (forward.LengthSquared > 0.0001f)
				forward = forward.Normalized();
			else
				forward = new Vector2(1.0f, 0.0f);

			var sideways = new Vector2(-forward.Y, forward.X);
			var size = Math.Clamp(MarkerSize, 0.02f, 0.25f);

			var tip = new Vector2(u, v) + forward * size * 1.8f;
			var leftWing = new Vector2(u, v) - forward * size + sideways * size;
			var rightWing = new Vector2(u, v) - forward * size - sideways * size;

			// Kartenausschnitt -> NDC
			var p0 = new Vector2(left + tip.X * (right - left), bottom + tip.Y * (top - bottom));
			var p1 = new Vector2(left + leftWing.X * (right - left), bottom + leftWing.Y * (top - bottom));
			var p2 = new Vector2(left + rightWing.X * (right - left), bottom + rightWing.Y * (top - bottom));

			// Vertexbuffer des Markers aktualisieren (Positionen liegen in NDC)
			_marker.VertexBuffers[0].Update(new List<Vector2> { p0, p1, p2 });

			_markerShader.Use();
			_marker.Draw(_markerShader);
			_markerShader.Unuse();
		}

		public void Dispose()
		{
			GL.DeleteTexture(_texId);
			_quad.Dispose();
			_marker.Dispose();
			_mapShader.Dispose();
			_markerShader.Dispose();
		}
	}
}
