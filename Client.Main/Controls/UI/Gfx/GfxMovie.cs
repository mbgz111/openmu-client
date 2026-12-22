#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Content;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Gfx
{
    /// <summary>
    /// A window of the original interface, loaded from its layout file in <c>Data/Interface/GFx</c> and drawn
    /// with the game's own atlases. The scripts of the file are not run: the game code moves the named objects.
    /// </summary>
    public sealed class GfxMovie
    {
        private const string Folder = "Interface/GFx";

        /// <summary>
        /// Virtual UI units per stage pixel for every window of the original interface: one screen pixel per stage
        /// pixel on a 900-line screen (the virtual screen is 720 lines high).
        /// </summary>
        public const float InterfaceScale = 0.8f;

        private static readonly ConcurrentDictionary<string, Task<GfxFile?>> Files = new(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, string>? _folderIndex;
        private static readonly object FolderLock = new();

        private readonly Dictionary<int, string> _imagePaths = new();
        private readonly Dictionary<int, Texture2D?> _textures = new();

        private GfxMovie(string name, GfxFile file)
        {
            Name = name;
            File = file;
            Root = new GfxNode(this, file.Root, null);
            Root.Build(file.Root, 0);
            foreach ((int id, GfxImage image) in file.Images)
                _imagePaths[id] = Folder + "/" + Path.ChangeExtension(image.FileName, ".ozd");
        }

        public string Name { get; }
        public GfxFile File { get; }
        public GfxNode Root { get; }

        /// <summary>
        /// Plain coloured rectangles of the file are not drawn: in most windows they only mark where the scripts
        /// put an icon or catch the mouse.
        /// </summary>
        public bool HideSolidFills { get; set; } = true;

        public float StageWidth => File.Stage.Width;
        public float StageHeight => File.Stage.Height;

        /// <summary>True when the layout file exists in the game data.</summary>
        public static bool Exists(string name) => ResolveFile(name + ".ozg") != null;

        /// <summary>
        /// Loads a window by the name of its file without extension ("main", "InventoryFrame"). Returns null when
        /// the game data does not contain it.
        /// </summary>
        public static async Task<GfxMovie?> LoadAsync(string name)
        {
            GfxFile? file = await Files.GetOrAdd(name, static key => Task.Run(() => ReadFile(key))).ConfigureAwait(false);
            if (file == null)
                return null;

            var movie = new GfxMovie(name, file);
            var loads = new List<Task>();
            foreach (string path in movie._imagePaths.Values)
                loads.Add(TextureLoader.Instance.Prepare(path));
            try
            {
                await Task.WhenAll(loads).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // A missing atlas leaves its pieces undrawn; the rest of the window still works.
            }

            return movie;
        }

        private static async Task<GfxFile?> ReadFile(string name)
        {
            string? path = ResolveFile(name + ".ozg");
            if (path == null)
                return null;
            try
            {
                return await new GfxReader().Load(path).ConfigureAwait(false);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or ApplicationException)
            {
                Console.WriteLine($"[Gfx] {name}: {e.Message}");
                return null;
            }
        }

        private static string? ResolveFile(string fileName)
        {
            lock (FolderLock)
            {
                if (_folderIndex == null)
                {
                    _folderIndex = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    string? folder = ResolveFolder(Constants.DataPath, "Interface", "GFx");
                    if (folder != null)
                    {
                        foreach (string file in Directory.EnumerateFiles(folder))
                            _folderIndex[Path.GetFileName(file)] = file;
                    }
                }

                return _folderIndex.TryGetValue(fileName, out string? found) ? found : null;
            }
        }

        private static string? ResolveFolder(string root, params string[] parts)
        {
            string current = root;
            foreach (string part in parts)
            {
                if (!Directory.Exists(current))
                    return null;
                string? next = null;
                foreach (string directory in Directory.EnumerateDirectories(current))
                {
                    if (string.Equals(Path.GetFileName(directory), part, StringComparison.OrdinalIgnoreCase))
                    {
                        next = directory;
                        break;
                    }
                }

                if (next == null)
                    return null;
                current = next;
            }

            return current;
        }

        internal GfxNode Instantiate(int characterId, GfxNode parent)
        {
            File.Characters.TryGetValue(characterId, out GfxCharacter? character);
            var node = new GfxNode(this, character, parent);
            switch (character)
            {
                case GfxSprite sprite:
                    node.Build(sprite, 0);
                    break;

                case GfxButton button:
                    foreach (GfxButtonRecord record in button.Records)
                    {
                        if ((record.States & 1) == 0)
                            continue;
                        GfxNode child = Instantiate(record.CharacterId, node);
                        child.Depth = record.Depth;
                        child.Matrix = record.Matrix;
                        node.Children.Add(child);
                    }

                    node.Children.Sort(static (a, b) => a.Depth.CompareTo(b.Depth));
                    break;
            }

            return node;
        }

        /// <summary>Child of the stage by instance name or dotted path.</summary>
        public GfxNode? Find(string path) => Root.Find(path);

        /// <summary>Character exported under a linkage name ("MuButton_mainFrame04"), as a new free node.</summary>
        public GfxNode? CreateExported(string exportName) =>
            File.Exports.TryGetValue(exportName, out int id) ? Instantiate(id, Root) : null;

        /// <summary>
        /// Adds a new instance of an exported character to a node, on top of its children, as the scripts of the
        /// files do for list rows. Changing the frame of <paramref name="parent"/> afterwards drops it.
        /// </summary>
        public GfxNode? Attach(GfxNode parent, string exportName, string? name, float x, float y)
        {
            if (!File.Exports.TryGetValue(exportName, out int id))
                return null;
            GfxNode node = Instantiate(id, parent);
            node.Name = name;
            node.Depth = parent.Children.Count > 0 ? parent.Children[^1].Depth + 1 : 1;
            node.Matrix = new GfxMatrix(1f, 0f, 0f, 1f, x, y);
            parent.Children.Add(node);
            return node;
        }

        /// <summary>Atlas piece behind a bitmap id of a fill: the texture, its rectangle and its nominal size.</summary>
        internal bool TryGetBitmap(int bitmapId, out Texture2D? texture, out RectangleF source, out Vector2 size)
        {
            texture = null;
            source = default;
            size = default;

            int imageId;
            GfxSubImage? sub = null;
            if (File.Characters.TryGetValue(bitmapId, out GfxCharacter? character) && character is GfxSubImage found)
            {
                sub = found;
                imageId = found.ImageId;
            }
            else
            {
                imageId = bitmapId;
            }

            if (!File.Images.TryGetValue(imageId, out GfxImage? image))
                return false;
            texture = Texture(imageId);
            if (texture == null || image.Width <= 0 || image.Height <= 0)
                return false;

            // The atlas can be stored larger or smaller than the size its rectangles are given in.
            float fx = texture.Width / (float)image.Width, fy = texture.Height / (float)image.Height;
            if (sub != null)
            {
                source = new RectangleF(sub.Left * fx, sub.Top * fy, (sub.Right - sub.Left) * fx, (sub.Bottom - sub.Top) * fy);
                size = new Vector2(sub.Right - sub.Left, sub.Bottom - sub.Top);
            }
            else
            {
                source = new RectangleF(0, 0, texture.Width, texture.Height);
                size = new Vector2(image.Width, image.Height);
            }

            return size.X > 0 && size.Y > 0;
        }

        /// <summary>Texture of an image exported under a name ("guege_hp-nopack").</summary>
        public Texture2D? ExportedTexture(string exportName) =>
            File.Exports.TryGetValue(exportName, out int id) && File.Images.ContainsKey(id) ? Texture(id) : null;

        private Texture2D? Texture(int imageId)
        {
            if (_textures.TryGetValue(imageId, out Texture2D? texture) && texture is { IsDisposed: false })
                return texture;
            if (!_imagePaths.TryGetValue(imageId, out string? path))
                return null;
            texture = TextureLoader.Instance.GetTexture2D(path);
            _textures[imageId] = texture;
            return texture;
        }

        /// <summary>
        /// Draws the window. <paramref name="transform"/> places the stage in virtual UI units (scale and offset).
        /// </summary>
        public void Draw(SpriteBatch spriteBatch, in GfxMatrix transform, float alpha = 1f)
        {
            using var context = new GfxDrawContext(this, spriteBatch);
            context.DrawNode(Root, transform, alpha, null);
        }

        /// <summary>Box of a node on screen (virtual UI units) for a stage placed with <paramref name="transform"/>.</summary>
        public static Rectangle BoundsOf(GfxNode node, in GfxMatrix transform)
        {
            if (!node.TryGetLocalBounds(out GfxRect local))
                return Rectangle.Empty;
            GfxMatrix matrix = GfxMatrix.Multiply(transform, node.StageMatrix());
            (float x0, float y0) = matrix.Apply(local.Left, local.Top);
            (float x1, float y1) = matrix.Apply(local.Right, local.Bottom);
            float left = MathF.Min(x0, x1), top = MathF.Min(y0, y1);
            return new Rectangle((int)MathF.Floor(left), (int)MathF.Floor(top),
                (int)MathF.Ceiling(MathF.Abs(x1 - x0)), (int)MathF.Ceiling(MathF.Abs(y1 - y0)));
        }
    }

    public readonly struct RectangleF
    {
        public readonly float X, Y, Width, Height;

        public RectangleF(float x, float y, float width, float height)
        {
            X = x; Y = y; Width = width; Height = height;
        }

        public float Right => X + Width;
        public float Bottom => Y + Height;

        public static RectangleF FromCorners(float x0, float y0, float x1, float y1) =>
            new(MathF.Min(x0, x1), MathF.Min(y0, y1), MathF.Abs(x1 - x0), MathF.Abs(y1 - y0));

        public RectangleF Intersect(in RectangleF other)
        {
            float left = MathF.Max(X, other.X), top = MathF.Max(Y, other.Y);
            float right = MathF.Min(Right, other.Right), bottom = MathF.Min(Bottom, other.Bottom);
            return new RectangleF(left, top, MathF.Max(0f, right - left), MathF.Max(0f, bottom - top));
        }

        public Rectangle ToRectangle() =>
            new((int)MathF.Round(X), (int)MathF.Round(Y), (int)MathF.Round(Width), (int)MathF.Round(Height));
    }
}
