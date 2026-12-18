using System.Collections.Generic;

namespace Client.Data.GFX
{
    /// <summary>
    /// 2D affine transform of a display object: x' = A*x + C*y + Tx, y' = B*x + D*y + Ty (translation in pixels).
    /// </summary>
    public readonly struct GfxMatrix
    {
        public static readonly GfxMatrix Identity = new(1f, 0f, 0f, 1f, 0f, 0f);

        public readonly float A, B, C, D, Tx, Ty;

        public GfxMatrix(float a, float b, float c, float d, float tx, float ty)
        {
            A = a; B = b; C = c; D = d; Tx = tx; Ty = ty;
        }

        /// <summary>Transform that applies <paramref name="inner"/> first and <paramref name="outer"/> second.</summary>
        public static GfxMatrix Multiply(in GfxMatrix outer, in GfxMatrix inner) => new(
            outer.A * inner.A + outer.C * inner.B,
            outer.B * inner.A + outer.D * inner.B,
            outer.A * inner.C + outer.C * inner.D,
            outer.B * inner.C + outer.D * inner.D,
            outer.A * inner.Tx + outer.C * inner.Ty + outer.Tx,
            outer.B * inner.Tx + outer.D * inner.Ty + outer.Ty);

        public (float X, float Y) Apply(float x, float y) => (A * x + C * y + Tx, B * x + D * y + Ty);

        public GfxMatrix WithScale(float a, float d) => new(a, B, C, d, Tx, Ty);

        public GfxMatrix WithTranslation(float tx, float ty) => new(A, B, C, D, tx, ty);

        public bool IsAxisAligned => System.MathF.Abs(B) < 1e-4f && System.MathF.Abs(C) < 1e-4f;
    }

    /// <summary>Rectangle in pixels (left, top, right, bottom).</summary>
    public readonly struct GfxRect
    {
        public readonly float Left, Top, Right, Bottom;

        public GfxRect(float left, float top, float right, float bottom)
        {
            Left = left; Top = top; Right = right; Bottom = bottom;
        }

        public float Width => Right - Left;
        public float Height => Bottom - Top;
    }

    /// <summary>Multiply/add colour transform; components in the order red, green, blue, alpha (256 = 1.0).</summary>
    public sealed class GfxColorTransform
    {
        public readonly int[] Multiply = { 256, 256, 256, 256 };
        public readonly int[] Add = { 0, 0, 0, 0 };
    }

    public enum GfxFillKind
    {
        Solid,
        Gradient,
        Bitmap
    }

    /// <summary>One fill of a shape together with the box (shape space, pixels) of the edges drawn with it.</summary>
    public sealed class GfxFill
    {
        public GfxFillKind Kind;
        public byte Type;
        public byte R, G, B, A;

        /// <summary>Character id of the bitmap (a <see cref="GfxSubImage"/>) or an image id.</summary>
        public int BitmapId;

        /// <summary>Bitmap pixel to shape space, already divided by the 20 twips of a pixel.</summary>
        public GfxMatrix Matrix = GfxMatrix.Identity;

        public bool Repeats => Type == 0x40 || Type == 0x42;
        public bool Smoothed => Type == 0x40 || Type == 0x41;

        public GfxRect Box;
    }

    public abstract class GfxCharacter
    {
        public int Id;
    }

    public sealed class GfxShape : GfxCharacter
    {
        public GfxRect Bounds;
        public List<GfxFill> Fills = new();
    }

    /// <summary>PlaceObject / RemoveObject entry of a frame.</summary>
    public sealed class GfxDisplayOp
    {
        public bool Remove;
        public int Depth;
        public bool Move;
        public int CharacterId = -1;
        public GfxMatrix? Matrix;
        public GfxColorTransform ColorTransform;
        public string Name;
        public int ClipDepth = -1;
        public int Visible = -1;
        public int BlendMode;
    }

    public sealed class GfxSprite : GfxCharacter
    {
        public List<List<GfxDisplayOp>> Frames = new();
        public Dictionary<string, int> Labels = new();

        public int FrameCount => Frames.Count;
    }

    public sealed class GfxEditText : GfxCharacter
    {
        public GfxRect Bounds;
        public int FontId = -1;
        public float Height = 12f;
        public byte R = 255, G = 255, B = 255, A = 255;

        /// <summary>0 left, 1 right, 2 centre, 3 justify.</summary>
        public int Align;

        public float LeftMargin, RightMargin, Indent, Leading;
        public bool Multiline, WordWrap, Html;
        public string Variable = string.Empty;
        public string Text;
    }

    public sealed class GfxButtonRecord
    {
        /// <summary>Bit 0 up, bit 1 over, bit 2 down, bit 3 hit test.</summary>
        public int States;
        public int CharacterId;
        public int Depth;
        public GfxMatrix Matrix;
        public GfxColorTransform ColorTransform;
    }

    public sealed class GfxButton : GfxCharacter
    {
        public List<GfxButtonRecord> Records = new();
    }

    /// <summary>Rectangle of an atlas image, in the nominal pixel size the atlas was exported at.</summary>
    public sealed class GfxSubImage : GfxCharacter
    {
        public int ImageId;
        public int Left, Top, Right, Bottom;
    }

    /// <summary>Character imported from another file (the shared font library).</summary>
    public sealed class GfxImport : GfxCharacter
    {
        public string Url;
        public string Name;
    }

    /// <summary>Static text or anything else the interface does not need to draw.</summary>
    public sealed class GfxOther : GfxCharacter
    {
        public int Tag;
    }

    /// <summary>External image of the file (a .dds stored beside it as .ozd).</summary>
    public sealed class GfxImage
    {
        public int Id;
        public int Format;
        public int Width, Height;
        public string ExportName = string.Empty;
        public string FileName = string.Empty;
    }

    /// <summary>
    /// Layout of one interface window read from a Scaleform GFx file: display list, sprites, shapes with their
    /// bitmap fills, text fields, buttons and the atlas images. The scripts inside the file are not read.
    /// </summary>
    public sealed class GfxFile
    {
        public int Version;
        public GfxRect Stage;
        public Dictionary<int, GfxCharacter> Characters = new();
        public Dictionary<int, GfxImage> Images = new();
        public Dictionary<string, int> Exports = new();
        public Dictionary<int, GfxRect> ScalingGrids = new();

        /// <summary>Main timeline.</summary>
        public GfxSprite Root = new();

        public List<string> Errors = new();
    }
}
