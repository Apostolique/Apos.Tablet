using Xunit;

namespace Apos.Tablet.Tests {
    public class WintabMathTests {
        [Theory]
        [InlineData(0, -1920f)]
        [InlineData(5000, 960f)]
        [InlineData(10000, 3840f)]
        public void XCoversEveryMonitor(int value, float expected) {
            Assert.Equal(expected, WintabMath.ToScreen(value, 10000, -1920, 5760), 3);
        }

        [Theory]
        [InlineData(0, 1080f)]
        [InlineData(10000, -1080f)]
        public void YCountsDownFromTheTop(int value, float expected) {
            Assert.Equal(expected, WintabMath.ToScreenFlipped(value, 10000, -1080, 2160), 3);
        }

        [Fact]
        public void PositionsKeepFractionsOfAPixel() {
            Assert.Equal(0.192f, WintabMath.ToScreen(1, 10000, 0, 1920), 3);
        }

        [Theory]
        [InlineData(0, 900, 0f, 0f)]        // Upright
        [InlineData(0, 300, 0f, -60f)]      // Leaning away
        [InlineData(900, 300, 60f, 0f)]     // Leaning right
        [InlineData(1800, 300, 0f, 60f)]    // Leaning toward the user
        [InlineData(2700, 300, -60f, 0f)]   // Leaning left
        [InlineData(900, -300, 60f, 0f)]    // Flipped to the eraser
        public void OrientationBecomesTilt(int azimuth, int altitude, float x, float y) {
            var tilt = WintabMath.ToTilt(azimuth, altitude);
            Assert.Equal(x, tilt.X, 3);
            Assert.Equal(y, tilt.Y, 3);
        }
    }
}
