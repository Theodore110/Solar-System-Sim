using System;
using System.Globalization;

namespace SolarSystemSimulator.Physics
{
    /// <summary>
    /// Immutable 3D vector of 64-bit doubles. All simulation state uses this type (SI units),
    /// because 32-bit floats only carry ~7 significant digits: at Neptune's distance
    /// (4.5e12 m) a float cannot even resolve a position change of a few hundred metres.
    ///
    /// Coordinate convention used throughout the project: right-handed, Y is "up"
    /// (ecliptic north), the ecliptic plane is X-Z.
    /// </summary>
    public readonly struct Vector3d : IEquatable<Vector3d>
    {
        public readonly double X;
        public readonly double Y;
        public readonly double Z;

        public Vector3d(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static readonly Vector3d Zero = new Vector3d(0.0, 0.0, 0.0);
        public static readonly Vector3d UnitX = new Vector3d(1.0, 0.0, 0.0);
        public static readonly Vector3d UnitY = new Vector3d(0.0, 1.0, 0.0);
        public static readonly Vector3d UnitZ = new Vector3d(0.0, 0.0, 1.0);

        public double LengthSquared => X * X + Y * Y + Z * Z;

        public double Length => Math.Sqrt(LengthSquared);

        /// <summary>True when none of the components is NaN or infinite.</summary>
        public bool IsFinite =>
            !double.IsNaN(X) && !double.IsInfinity(X) &&
            !double.IsNaN(Y) && !double.IsInfinity(Y) &&
            !double.IsNaN(Z) && !double.IsInfinity(Z);

        /// <summary>Unit-length copy, or <see cref="Zero"/> if this vector has zero length.</summary>
        public Vector3d Normalized()
        {
            double length = Length;
            return length > 0.0 ? this / length : Zero;
        }

        public static double Dot(Vector3d a, Vector3d b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        public static Vector3d Cross(Vector3d a, Vector3d b)
        {
            return new Vector3d(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X);
        }

        public static double Distance(Vector3d a, Vector3d b)
        {
            return (a - b).Length;
        }

        public static Vector3d operator +(Vector3d a, Vector3d b)
        {
            return new Vector3d(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        }

        public static Vector3d operator -(Vector3d a, Vector3d b)
        {
            return new Vector3d(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        public static Vector3d operator -(Vector3d v)
        {
            return new Vector3d(-v.X, -v.Y, -v.Z);
        }

        public static Vector3d operator *(Vector3d v, double s)
        {
            return new Vector3d(v.X * s, v.Y * s, v.Z * s);
        }

        public static Vector3d operator *(double s, Vector3d v)
        {
            return new Vector3d(v.X * s, v.Y * s, v.Z * s);
        }

        public static Vector3d operator /(Vector3d v, double s)
        {
            return new Vector3d(v.X / s, v.Y / s, v.Z / s);
        }

        public static bool operator ==(Vector3d a, Vector3d b)
        {
            return a.Equals(b);
        }

        public static bool operator !=(Vector3d a, Vector3d b)
        {
            return !a.Equals(b);
        }

        public bool Equals(Vector3d other)
        {
            return X == other.X && Y == other.Y && Z == other.Z;
        }

        public override bool Equals(object obj)
        {
            return obj is Vector3d other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(X, Y, Z);
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "({0:G6}, {1:G6}, {2:G6})", X, Y, Z);
        }
    }
}
