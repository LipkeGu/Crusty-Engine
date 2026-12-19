using System;
using System.Collections.Generic;
using ImGuiNET;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using Crusty.Engine.Models;

namespace Crusty.Engine
{
	/// <summary>
	/// Minimap als ImGui-Fenster: 256x256-Ausschnitt der Hoehenkarte um die
	/// Kamera, als Textur erzeugt (CPU-seitig) und per ImGui.Image gezeichnet.
	/// </summary>
	public class Minimap : IDisposable
	{
		private readonly int _textureId;
		private readonly byte[] _pixels;

		private float[] _heights = Array.Empty<float>();
		private int _worldW = 1;
		private int _worldH = 1;
		private float _minHeight;
		private float _maxHeight;
		private bool _cacheBuilt;

		/// <summary>Aufloesung der Minimap-Textur (Pixel).</summary>
		public int Resolution { get; set; } = 256;

		/// <summary>Groesse des angezeigten Ausschnitts in Welt-Einheiten.</summary>
		public float ViewSizeWorld { get; set; } = 256.0f;

		/// <summary>Groesse des ImGui-Bildes in Pixeln.</summary>
		public float ImageSize { get; set; } = 200.0f;

		/// <summary>Groesse des Kamera-Pfeils als Anteil der Kartenkante.</summary>
		public float MarkerSize { get; set; } = 0.09f;

		/// <summary>Kleinster Ausschnitt (Welt-Einheiten) - hoechster Zoom.</summary>
		public float MinViewSize { get; set; } = 32.0f;

		/// <summary>Groesster Ausschnitt (Welt-Einheiten) - ganze Karte.</summary>
		public float MaxViewSize { get; set; } = 1024.0f;

		/// <summary>Zoom pro Mausrad-Schritt (kleinere Zahl = schneller).</summary>
		public float ZoomStep { get; set; } = 0.85f;

		public Minimap()
		{
			_pixels = new byte[256 * 256 * 4];
			GL.GenTextures(1, out _textureId);

			GL.BindTexture(TextureTarget.Texture2D, _textureId);
			GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)All.Linear);
			GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)All.Linear);
			GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
			GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
			GL.BindTexture(TextureTarget.Texture2D, 0);
		}

		/// <summary>Textur aktualisieren (Ausschnitt um die Kamera, inkl. Marker).</summary>
		public void Update(Terrain terrain, Vector3 cameraPosition, Vector3 cameraForward)
		{
			if (terrain == null)
				return;

			if (!_cacheBuilt)
			{
				BuildHeightCache(terrain);
				_cacheBuilt = true;
			}

			var res = Math.Clamp(Resolution, 32, 512);
			if (_pixels.Length != res * res * 4)
			{
				// Auflösung geaendert -> neuer Puffer
				return;
			}

			MaxViewSize = Math.Max(MinViewSize, Math.Min(_worldW, _worldH));

			var viewSize = Math.Min(ViewSizeWorld, Math.Min(_worldW, _worldH));
			if (viewSize <= 0)
				return;

			var cropX = Math.Clamp(cameraPosition.X - viewSize / 2.0f, 0.0f, _worldW - viewSize);
			var cropZ = Math.Clamp(cameraPosition.Z - viewSize / 2.0f, 0.0f, _worldH - viewSize);

			// Hoehenkarte in die Pixel schreiben (Farbe nach Hoehe)
			for (var py = 0; py < res; py++)
			{
				var wz = cropZ + (py + 0.5f) / res * viewSize;
				var iz = Math.Clamp((int)wz, 0, _worldH - 1);

				for (var px = 0; px < res; px++)
				{
					var wx = cropX + (px + 0.5f) / res * viewSize;
					var ix = Math.Clamp((int)wx, 0, _worldW - 1);

					var h = _heights[iz * _worldW + ix];
					var v = Math.Clamp((h - _minHeight) / Math.Max(0.0001f, _maxHeight - _minHeight), 0.0f, 1.0f);

					var i = (py * res + px) * 4;
					_pixels[i + 0] = (byte)(40 + v * 215);
					_pixels[i + 1] = (byte)(70 + v * 185);
					_pixels[i + 2] = (byte)(120 - v * 60);
					_pixels[i + 3] = 255;
				}
			}

			// Kamera-Pfeil in die Pixel malen
			DrawMarker(cameraPosition, cameraForward, cropX, cropZ, viewSize, res);

			// Textur hochladen
			GL.BindTexture(TextureTarget.Texture2D, _textureId);
			GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, res, res, 0,
				PixelFormat.Rgba, PixelType.UnsignedByte, _pixels);
			GL.BindTexture(TextureTarget.Texture2D, 0);
		}

		/// <summary>ImGui-Inhalt: das Bild (wird vom Window-Wrapper innerhalb Begin/End aufgerufen).</summary>
		public void DrawImGui()
		{
			var io = ImGui.GetIO();
			ImGui.SetWindowPos(
				new System.Numerics.Vector2(io.DisplaySize.X - ImageSize - 24.0f, 24.0f),
				ImGuiCond.FirstUseEver);
			ImGui.SetWindowSize(
				new System.Numerics.Vector2(ImageSize + 16.0f, ImageSize + 32.0f),
				ImGuiCond.FirstUseEver);

			// Bild fuellt das Fenster (quadratisch) -> Fenster ist resizable
			var avail = ImGui.GetContentRegionAvail();
			var size = Math.Max(32.0f, Math.Min(avail.X, avail.Y));
			ImGui.Image(new IntPtr(_textureId), new System.Numerics.Vector2(size, size));

			// Zoom per Mausrad ueber der Karte
			if (ImGui.IsItemHovered())
			{
				var wheel = io.MouseWheel;
				if (wheel > 0)
					ViewSizeWorld = Math.Clamp(ViewSizeWorld * ZoomStep, MinViewSize, MaxViewSize);
				else if (wheel < 0)
					ViewSizeWorld = Math.Clamp(ViewSizeWorld / ZoomStep, MinViewSize, MaxViewSize);
			}

			// Ausschnitt-Groesse als Schieberegler
			var viewSize = ViewSizeWorld;
			if (ImGui.SliderFloat("Ausschnitt", ref viewSize, MinViewSize, MaxViewSize, "%.0f Einheiten"))
				ViewSizeWorld = viewSize;
		}

		private void BuildHeightCache(Terrain terrain)
		{
			_worldW = Math.Max(1, terrain.Width);
			_worldH = Math.Max(1, terrain.Height);
			_heights = new float[_worldW * _worldH];

			_minHeight = float.MaxValue;
			_maxHeight = float.MinValue;

			for (var z = 0; z < _worldH; z++)
			{
				var row = terrain.Heights.TryGetValue(z, out var r) ? r : null;
				for (var x = 0; x < _worldW; x++)
				{
					var h = row != null && row.TryGetValue(x, out var value) ? value : 0.0f;
					_heights[z * _worldW + x] = h;
					if (h < _minHeight) _minHeight = h;
					if (h > _maxHeight) _maxHeight = h;
				}
			}

			if (_minHeight > _maxHeight)
			{
				_minHeight = 0.0f;
				_maxHeight = 1.0f;
			}
		}

		/// <summary>Dreiecks-Pfeil (rot) im Pixelpuffer an der Kameraposition.</summary>
		private void DrawMarker(Vector3 cameraPosition, Vector3 cameraForward,
			float cropX, float cropZ, float viewSize, int res)
		{
			var cx = (cameraPosition.X - cropX) / viewSize * res;
			var cy = (cameraPosition.Z - cropZ) / viewSize * res;

			// Richtung in Bildraum: x rechts, z nach unten (Py waechst mit z)
			var fwd = new Vector2(cameraForward.X, cameraForward.Z);
			if (fwd.LengthSquared > 0.0001f)
				fwd = fwd.Normalized();
			else
				fwd = new Vector2(1.0f, 0.0f);

			var side = new Vector2(-fwd.Y, fwd.X);
			var size = Math.Clamp(MarkerSize, 0.02f, 0.25f) * res;

			var tip = new Vector2(cx, cy) + fwd * size * 1.8f;
			var wingA = new Vector2(cx, cy) - fwd * size + side * size;
			var wingB = new Vector2(cx, cy) - fwd * size - side * size;

			var minX = (int)Math.Floor(Math.Min(tip.X, Math.Min(wingA.X, wingB.X)));
			var maxX = (int)Math.Ceiling(Math.Max(tip.X, Math.Max(wingA.X, wingB.X)));
			var minY = (int)Math.Floor(Math.Min(tip.Y, Math.Min(wingA.Y, wingB.Y)));
			var maxY = (int)Math.Ceiling(Math.Max(tip.Y, Math.Max(wingA.Y, wingB.Y)));

			minX = Math.Max(0, minX);
			minY = Math.Max(0, minY);
			maxX = Math.Min(res - 1, maxX);
			maxY = Math.Min(res - 1, maxY);

			for (var y = minY; y <= maxY; y++)
			{
				for (var x = minX; x <= maxX; x++)
				{
					var p = new Vector2(x + 0.5f, y + 0.5f);
					if (!InTriangle(p, tip, wingA, wingB))
						continue;

					var i = (y * res + x) * 4;
					_pixels[i + 0] = 255;
					_pixels[i + 1] = 64;
					_pixels[i + 2] = 38;
					_pixels[i + 3] = 255;
				}
			}
		}

		private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
		{
			static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
				=> (p1.X - p3.X) * (p2.Y - p3.Y) - (p2.X - p3.X) * (p1.Y - p3.Y);

			var d1 = Sign(p, a, b);
			var d2 = Sign(p, b, c);
			var d3 = Sign(p, c, a);

			var hasNeg = (d1 < 0) || (d2 < 0) || (d3 < 0);
			var hasPos = (d1 > 0) || (d2 > 0) || (d3 > 0);

			return !(hasNeg && hasPos);
		}

		public void Dispose()
		{
			GL.DeleteTexture(_textureId);
		}
	}
}
