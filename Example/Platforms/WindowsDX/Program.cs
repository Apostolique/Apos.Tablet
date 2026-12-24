using System;
using Apos.Tablet;

namespace GameProject {
    public static class Program {
        [STAThread]
        static void Main() {
            using var game = new GameRoot(TabletInput.Open);
            game.Run();
        }
    }
}
