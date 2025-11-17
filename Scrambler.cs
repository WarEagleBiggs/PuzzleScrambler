using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

class Program
{
    static void Main()
    {
        // ==settings==
        int gridX = 64; // should be 4,8,16
        int gridY = 64;
        int targetSide = 4096;   // upscale target size (make this larger if you want bigger puzzles)
        double mirrorChance = 0.25;

        // ==paths==
        var projectRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
        var puzzlesDir  = Path.Combine(projectRoot, "PUZZLES");
        var outputDir   = Path.Combine(puzzlesDir, "OUTPUT");
        Directory.CreateDirectory(puzzlesDir);
        Directory.CreateDirectory(outputDir);

        // ==collect images==
        string[] exts = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff", ".webp", ".qoi" };
        var inputs = Directory.EnumerateFiles(puzzlesDir)
            .Where(p => exts.Contains(Path.GetExtension(p).ToLower()))
            .ToList();

        var rng = new Random();

        foreach (var inPath in inputs)
        {
            try
            {
                using var original = Image.Load<Rgba32>(inPath);

                if (gridX != gridY) gridY = gridX;
                int multiple = Lcm(8, Lcm(gridX, gridY));

                // ==determine upscale==
                int ow = original.Width, oh = original.Height;
                int longerSide = Math.Max(ow, oh);

                // upscale until longer side >= targetSide
                float scale = (float)targetSide / longerSide;
                if (scale < 1f) scale = 1f; // don't downscale — only upscale or keep same

                int nw = (int)MathF.Ceiling(ow * scale);
                int nh = (int)MathF.Ceiling(oh * scale);
                using var resized = original.Clone(x => x.Resize(nw, nh));

                // ==crop square==
                int side = Math.Min(nw, nh);
                side = (side / multiple) * multiple; // snap to grid multiple
                int offX = (nw - side) / 2;
                int offY = (nh - side) / 2;
                var cropRect = new Rectangle(offX, offY, side, side);
                using var src = resized.Clone(x => x.Crop(cropRect));

                // ==tile sizes==
                int tileSize = side / gridX;
                int outW = tileSize * gridX;
                int outH = tileSize * gridY;

                // ==cut tiles==
                var tiles = new List<Image<Rgba32>>(gridX * gridY);
                for (int r = 0; r < gridY; r++)
                {
                    for (int c = 0; c < gridX; c++)
                    {
                        var rect = new Rectangle(c * tileSize, r * tileSize, tileSize, tileSize);
                        tiles.Add(src.Clone(x => x.Crop(rect)));
                    }
                }

                // ==permute==
                var order = Enumerable.Range(0, tiles.Count).ToList();
                Shuffle(order, rng);

                // ==compose==
                using var canvas = new Image<Rgba32>(outW, outH);
                for (int i = 0; i < tiles.Count; i++)
                {
                    using var tile = tiles[i];

                    if (rng.NextDouble() < mirrorChance)
                        tile.Mutate(x => x.Flip(FlipMode.Horizontal));

                    int angle = rng.Next(4) * 90;
                    tile.Mutate(x => x.Rotate(angle));

                    int pos = order[i];
                    int dstRow = pos / gridX;
                    int dstCol = pos % gridX;

                    var pt = new Point(dstCol * tileSize, dstRow * tileSize);
                    canvas.Mutate(x => x.DrawImage(tile, pt, 1f));
                }

                // ==save==
                string name = Path.GetFileNameWithoutExtension(inPath);
                string ext  = Path.GetExtension(inPath);
                string outSolPath = Path.Combine(outputDir, $"{name}_Solution{ext}");
                string outScrPath = Path.Combine(outputDir, $"{name}_scrambled_{gridX},{gridY}{ext}");
                src.Save(outSolPath);
                canvas.Save(outScrPath);

                Console.WriteLine($"ok: {Path.GetFileName(inPath)} -> OUTPUT: {Path.GetFileName(outScrPath)} & {Path.GetFileName(outSolPath)}  [{gridX}x{gridY}, tile {tileSize}px, side {side}px]");
            }
            catch
            {
                Console.WriteLine($"skip: {Path.GetFileName(inPath)}");
            }
        }

        Console.WriteLine("done.");
    }

    // ==utils==
    static void Shuffle<T>(IList<T> list, Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    static int Gcd(int a, int b)
    {
        while (b != 0) { int t = a % b; a = b; b = t; }
        return Math.Abs(a);
    }

    static int Lcm(int a, int b)
    {
        if (a == 0 || b == 0) return 0;
        return Math.Abs(a / Gcd(a, b) * b);
    }
}
