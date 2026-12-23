using System;
using System.Collections.Generic;
using System.IO;

namespace Edosharp.Data
{
    public class Deck
    {
        public List<uint> Main;
        public List<uint> Extra;
        public List<uint> Side;
        public Deck(List<uint> main, List<uint> extra = null, List<uint> side = null)
        {
            Main = main ?? throw new ArgumentNullException(nameof(main));
            Extra = extra ?? new List<uint>();
            Side = side ?? new List<uint>();
        }

        public static Deck FromYdk(string path)
        {
            var main = new List<uint>();
            var extra = new List<uint>();
            var side = new List<uint>();
            List<uint> current = null;

            foreach (var raw in System.IO.File.ReadLines(path))
            {
                var line = raw.Trim();
                if (line == "#main") current = main;
                else if (line == "#extra") current = extra;
                else if (line == "!side") current = side;
                else if (current != null && uint.TryParse(line, out uint id))
                    current.Add(id);
            }

            return new Deck(main, extra, side);
        }

        public List<uint> ShuffleOrReverse(bool shuffle = true, Random rng = null)
        {
            var copy = new List<uint>(Main);
            if (!shuffle)
            {
                copy.Reverse();
                return copy;
            }
            rng ??= new Random();

            for (int i = copy.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (copy[i], copy[j]) = (copy[j], copy[i]);
            }

            return copy;
        }

        public override string ToString() =>
          $"main {Main.Count}, extra {Extra.Count}, side {Side.Count}";
    }
}