using System;
using Newtonsoft.Json.Linq;

namespace OniBridge.Queries
{
    /// <summary>Obdélník políček oříznutý na aktivní asteroid.</summary>
    internal struct Region
    {
        public int X, Y, W, H;

        /// <summary>Načte x, y, w, h. Co přesahuje asteroid, se ořízne.</summary>
        public static Region Parse(JObject args)
        {
            int x = Args.Int(args, "x"), y = Args.Int(args, "y"), w = Args.Int(args, "w"), h = Args.Int(args, "h");
            if (w < 1 || h < 1)
                throw new BridgeException("Výřez musí mít kladnou šířku a výšku.");
            var world = ClusterManager.Instance.activeWorld;
            long left = Math.Max(x, world.WorldOffset.x), bottom = Math.Max(y, world.WorldOffset.y);
            long right = Math.Min((long)x + w, world.WorldOffset.x + world.WorldSize.x);
            long top = Math.Min((long)y + h, world.WorldOffset.y + world.WorldSize.y);
            if (left >= right || bottom >= top)
                throw new BridgeException("Výřez je celý mimo aktivní asteroid.");
            return new Region { X = (int)left, Y = (int)bottom, W = (int)(right - left), H = (int)(top - bottom) };
        }

        public bool Contains(int x, int y) => x >= X && y >= Y && x < X + W && y < Y + H;
    }
}
