using OpenTK.Mathematics;

namespace Crusty.Engine.Models
{
	/// <summary>Kleiner Wuerfel zur Anzeige von A*-Wegpunkten (Marker.glsl).</summary>
	public class PathMarker : Cube
	{
		public PathMarker(float size) : base("Marker", size, Vector3.Zero, Vector3.Zero, Vector3.One)
		{
		}
	}
}
