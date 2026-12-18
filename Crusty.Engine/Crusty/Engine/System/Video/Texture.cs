using System;
using System.Collections.Generic;
using System.IO;
using OpenTK.Graphics.OpenGL4;
using StbImageSharp;

namespace Crusty.Engine
{
	public class Texture : IDisposable
	{
		public int Id { get; private set; } = 0;

		private TextureTarget textureTarget;

		public float LODBias { get; private set; } = -0.4f; 

		public Texture(List<string> filenames)
		{
			var _id = 0;
			GL.GenTextures(1, out _id);
			Id = _id;

			textureTarget = TextureTarget.TextureCubeMap;

			for (var i = 0; i < filenames.Count; i++)
				if (!File.Exists(filenames[i]))
				{
					Console.WriteLine("[E] Could not find Texture: {0}", filenames[i]);
					return;
				}

			CreateCube(filenames);
		}

		public Texture(string filename)
		{
			var _id = 0;
			GL.GenTextures(1, out _id);
			Id = _id;

			textureTarget = TextureTarget.Texture2D;

			if (!File.Exists(filename))
			{
				Console.WriteLine("[E] Could not find Texture: {0}", filename);
				return;
			}

			Bind();

			Create(filename);

			UnBind();
		}

		private void CreateCube(List<string> filenames)
		{
			Bind();

			for (var i = 0; i < filenames.Count; i++)
				Create(filenames[i], TextureTarget.TextureCubeMap, i);

			UnBind();
		}

		private void Create(string filename, TextureTarget textureTarget = TextureTarget.Texture2D, int index = 0)
		{
			// System.Drawing.Bitmap ist ab .NET 6 Windows-only -> StbImageSharp.
			// StbImageSharp liefert RGBA; fuer OpenGL wird der Kanal getauscht.
			ImageResult image = ImageResult.FromMemory(File.ReadAllBytes(filename), ColorComponents.RedGreenBlueAlpha);
			if (image == null)
				throw new Exception($"Could not decode texture: {filename}");

			int width = image.Width;
			int height = image.Height;
			byte[] pixels = image.Data;

			__setTextureFormat(index, width, height, pixels);
		}

		private void __setTextureFormat(int index, int width, int height, byte[] pixels)
		{
			int texMinFilterValue = (int)All.Nearest;
			int texMagFilterValue = (int)All.Nearest;

			switch (textureTarget)
			{
				case TextureTarget.TextureCubeMap:
					texMinFilterValue = (int)All.LinearMipmapLinear;
					texMagFilterValue = (int)All.LinearMipmapLinear;
					break;
				case TextureTarget.Texture2D:
				default:
					texMinFilterValue = (int)All.Linear;
					texMagFilterValue = (int)All.Linear;
					break;
			}

			GL.TexParameter(textureTarget, TextureParameterName.TextureMinFilter, texMinFilterValue);
			GL.TexParameter(textureTarget, TextureParameterName.TextureMagFilter, texMagFilterValue);
			GL.TexParameter(textureTarget, TextureParameterName.TextureLodBias, LODBias);
			GL.TexParameter(textureTarget, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
			GL.TexParameter(textureTarget, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);

			var GLPixelFormat = OpenTK.Graphics.OpenGL4.PixelFormat.Bgra;
			var InternalPixelFormat = PixelInternalFormat.Rgba;

			// StbImageSharp liefert RGBA. OpenGL erwartet bei Bgra-Format die
			// Bytefolge B,G,R,A -> also R und B tauschen.
			if (pixels != null)
			{
				for (int i = 0; i + 3 < pixels.Length; i += 4)
				{
					(byte r, byte g, byte b, byte a) = (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]);
					pixels[i] = b;
					pixels[i + 2] = r;
				}
			}

			switch (textureTarget)
			{
				case TextureTarget.TextureCubeMap:
					GL.TexParameter(textureTarget, TextureParameterName.TextureWrapR, (int)TextureWrapMode.Repeat);
					GL.TexImage2D(TextureTarget.TextureCubeMapPositiveX + index, 0, InternalPixelFormat, width, height,
						0, GLPixelFormat, PixelType.UnsignedByte, pixels);
					GL.GenerateMipmap(GenerateMipmapTarget.TextureCubeMap);
					break;
				default:
				case TextureTarget.Texture2D:
					GL.TexImage2D(textureTarget, 0, InternalPixelFormat, width, height,
						0, GLPixelFormat, PixelType.UnsignedByte, pixels);
					GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
					break;
			}
		}

		public void Bind(int slot = 0)
		{
			GL.ActiveTexture(TextureUnit.Texture0 + slot);
			GL.BindTexture(textureTarget, Id);
		}

		public void UnBind()
		{
			GL.BindTexture(textureTarget, 0);
		}

		public void CleanUp()
		{
			UnBind();
			GL.DeleteTexture(Id);
		}

		public void Dispose()
		{
			CleanUp();
		}
	}
}
