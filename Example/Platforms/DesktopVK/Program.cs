using System;
using Apos.Tablet;

namespace GameProject {
    public static class Program {
        [STAThread]
        static void Main() {
            using var game = new GameRoot((handle, api) => {
                nint window = NativeWindow.FromSdl(handle);
                return window != 0 ? TabletInput.Open(window, api) : null;
            });
            game.Run();
        }
    }
}
