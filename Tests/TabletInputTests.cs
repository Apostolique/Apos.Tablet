using System;
using Xunit;

namespace Apos.Tablet.Tests {
    public class TabletInputTests {
        [Fact]
        public void ZeroIsNotAWindow() {
            Assert.Throws<ArgumentException>(() => TabletInput.Open(0));
        }

        [Theory]
        [InlineData(TabletApi.Auto)]
        [InlineData(TabletApi.Wintab)]
        [InlineData(TabletApi.WindowsInk)]
        public void PointerIsNotAWindow(TabletApi api) {
            if (!OperatingSystem.IsWindows()) return;
            Assert.Throws<ArgumentException>(() => TabletInput.Open(unchecked((nint)0x7FFF12345678), api));
        }
    }
}
