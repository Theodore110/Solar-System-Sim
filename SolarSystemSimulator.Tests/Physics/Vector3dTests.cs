using System;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.Physics
{
    public class Vector3dTests
    {
        [Fact]
        public void Arithmetic_BehavesComponentWise()
        {
            var a = new Vector3d(1, 2, 3);
            var b = new Vector3d(4, -5, 6);

            Assert.Equal(new Vector3d(5, -3, 9), a + b);
            Assert.Equal(new Vector3d(-3, 7, -3), a - b);
            Assert.Equal(new Vector3d(2, 4, 6), a * 2.0);
            Assert.Equal(new Vector3d(2, 4, 6), 2.0 * a);
            Assert.Equal(new Vector3d(0.5, 1, 1.5), a / 2.0);
            Assert.Equal(new Vector3d(-1, -2, -3), -a);
        }

        [Fact]
        public void DotProduct_OfOrthogonalAxes_IsZero_AndOfSelfIsLengthSquared()
        {
            Approx.Absolute(0.0, Vector3d.Dot(Vector3d.UnitX, Vector3d.UnitY), 0.0);
            var v = new Vector3d(3, 4, 12);
            Approx.Absolute(169.0, Vector3d.Dot(v, v), 0.0);
        }

        [Fact]
        public void CrossProduct_FollowsRightHandRule()
        {
            Assert.Equal(Vector3d.UnitZ, Vector3d.Cross(Vector3d.UnitX, Vector3d.UnitY));
            Assert.Equal(Vector3d.UnitX, Vector3d.Cross(Vector3d.UnitY, Vector3d.UnitZ));
            Assert.Equal(Vector3d.UnitY, Vector3d.Cross(Vector3d.UnitZ, Vector3d.UnitX));
            Assert.Equal(-Vector3d.UnitZ, Vector3d.Cross(Vector3d.UnitY, Vector3d.UnitX));
        }

        [Fact]
        public void Length_AndDistance_UsePythagoras()
        {
            var v = new Vector3d(3, 4, 12);
            Approx.Absolute(13.0, v.Length, 1e-12);
            Approx.Absolute(13.0, Vector3d.Distance(v, Vector3d.Zero), 1e-12);
        }

        [Fact]
        public void Normalized_HasUnitLength_AndZeroVectorStaysZero()
        {
            Approx.Absolute(1.0, new Vector3d(3, 4, 12).Normalized().Length, 1e-15);
            Assert.Equal(Vector3d.Zero, Vector3d.Zero.Normalized());
        }

        [Fact]
        public void IsFinite_DetectsNaNAndInfinity()
        {
            Assert.True(new Vector3d(1, 2, 3).IsFinite);
            Assert.False(new Vector3d(double.NaN, 0, 0).IsFinite);
            Assert.False(new Vector3d(0, double.PositiveInfinity, 0).IsFinite);
        }

        [Fact]
        public void Equality_ComparesAllComponents()
        {
            Assert.True(new Vector3d(1, 2, 3) == new Vector3d(1, 2, 3));
            Assert.True(new Vector3d(1, 2, 3) != new Vector3d(1, 2, 4));
        }
    }
}
