using Godot;

namespace OctoShoots.Game.Util;

public static class Conv
{
	public static Vector3 G(this System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

	public static System.Numerics.Vector3 N(this Vector3 v) => new(v.X, v.Y, v.Z);

	public static Vector3 Lerp(System.Numerics.Vector3 a, System.Numerics.Vector3 b, float t) =>
		System.Numerics.Vector3.Lerp(a, b, t).G();

}
