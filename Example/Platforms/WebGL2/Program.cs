using System;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Apos.Tablet;
using GameProject;
using MonoGame.Runtime.Browser.WebGL2;

[assembly: SupportedOSPlatform("browser")]

// The game can't wait for it, so it has to be open before the game starts.
ITablet tablet = await TabletInput.OpenBrowserAsync("canvas");

await BrowserGame.RunAsync(new GameRoot((_, _) => tablet) {
    // The canvas is in device pixels while the tablet is in CSS pixels.
    PixelScale = () => (float)JSHost.GlobalThis.GetPropertyAsDouble("devicePixelRatio"),
    // A sleep would block the page.
    InactiveSleepTime = TimeSpan.Zero
});
