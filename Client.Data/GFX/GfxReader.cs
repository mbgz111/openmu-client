using System.IO.Compression;
using System.Text;

namespace Client.Data.GFX
{
    /// <summary>
    /// Reads an interface layout file of the game data (<c>Data/Interface/GFx/*.ozg</c>): a Scaleform GFx file
    /// (signature <c>CFX</c>/<c>GFX</c>, or plain <c>CWS</c>/<c>FWS</c>) stored with the same encryption as the
    /// other game files. Only the layout is read: display list, sprites, shapes, text fields, buttons and images.
    /// </summary>
    public sealed class GfxReader : BaseReader<GfxFile>
    {
        protected override GfxFile Read(byte[] buffer)
        {
            if (!HasSignature(buffer))
                buffer = ModulusCryptor.ModulusCryptor.Decrypt(buffer);
            if (!HasSignature(buffer))
                throw new InvalidDataException("Not a GFx file.");

            byte[] body;
            if (buffer[0] == (byte)'C')
            {
                using var source = new MemoryStream(buffer, 8, buffer.Length - 8);
                using var inflate = new ZLibStream(source, CompressionMode.Decompress);
                using var target = new MemoryStream();
                inflate.CopyTo(target);
                body = target.ToArray();
            }
            else
            {
                body = buffer.AsSpan(8).ToArray();
            }

            var file = new GfxFile { Version = buffer[3] };
            var bits = new BitReader(body);
            file.Stage = bits.Rect();
            bits.U16(); // frame rate
            bits.U16(); // frame count
            ReadTags(bits, body.Length, file, file.Root);
            return file;
        }

        private static bool HasSignature(byte[] buffer)
        {
            if (buffer.Length < 9)
                return false;
            string signature = Encoding.ASCII.GetString(buffer, 0, 3);
            return signature is "CFX" or "GFX" or "CWS" or "FWS";
        }

        private static void ReadTags(BitReader b, int end, GfxFile file, GfxSprite timeline)
        {
            timeline.Frames.Add(new List<GfxDisplayOp>());
            while (b.Position < end)
            {
                b.Align();
                int header = b.U16();
                int code = header >> 6;
                int length = header & 0x3F;
                if (length == 0x3F)
                    length = (int)b.U32();
                int start = b.Position;
                int tagEnd = start + length;
                if (tagEnd > end)
                    break;

                try
                {
                    if (code == 0)
                    {
                        b.Position = tagEnd;
                        break;
                    }

                    ReadTag(b, code, tagEnd, file, timeline);
                }
                catch (Exception e) when (e is IndexOutOfRangeException or InvalidDataException or ArgumentException)
                {
                    // A tag that is not understood must not lose the rest of the file.
                    file.Errors.Add($"tag {code} at {start}: {e.Message}");
                }

                b.Position = tagEnd;
            }

            // The last ShowFrame leaves an empty frame behind.
            if (timeline.Frames.Count > 1 && timeline.Frames[^1].Count == 0)
                timeline.Frames.RemoveAt(timeline.Frames.Count - 1);
        }

        private static void ReadTag(BitReader b, int code, int tagEnd, GfxFile file, GfxSprite timeline)
        {
            switch (code)
            {
                case 1: // ShowFrame
                    timeline.Frames.Add(new List<GfxDisplayOp>());
                    break;

                case 4:
                case 26:
                case 70:
                    timeline.Frames[^1].Add(ReadPlace(b, code));
                    break;

                case 5:
                case 28:
                    if (code == 5)
                        b.U16();
                    timeline.Frames[^1].Add(new GfxDisplayOp { Remove = true, Depth = b.U16() });
                    break;

                case 43: // FrameLabel
                    timeline.Labels[b.String()] = timeline.Frames.Count - 1;
                    break;

                case 2:
                case 22:
                case 32:
                case 83:
                    {
                        int version = code switch { 2 => 1, 22 => 2, 32 => 3, _ => 4 };
                        var shape = new GfxShape { Id = b.U16(), Bounds = b.Rect() };
                        if (version == 4)
                        {
                            b.Rect();
                            b.U8();
                        }

                        ReadShape(b, version, shape);
                        file.Characters[shape.Id] = shape;
                        break;
                    }

                case 39: // DefineSprite
                    {
                        var sprite = new GfxSprite { Id = b.U16() };
                        b.U16();
                        ReadTags(b, tagEnd, file, sprite);
                        file.Characters[sprite.Id] = sprite;
                        break;
                    }

                case 37: // DefineEditText
                    {
                        var text = new GfxEditText { Id = b.U16(), Bounds = b.Rect() };
                        b.Align();
                        int f1 = b.U8();
                        int f2 = b.U8();
                        text.Multiline = (f1 & 0x20) != 0;
                        text.WordWrap = (f1 & 0x40) != 0;
                        text.Html = (f2 & 0x02) != 0;
                        if ((f1 & 0x01) != 0)
                            text.FontId = b.U16();
                        if ((f2 & 0x80) != 0)
                            b.String();
                        if ((f1 & 0x01) != 0)
                            text.Height = b.U16() / 20f;
                        if ((f1 & 0x04) != 0)
                        {
                            text.R = b.U8();
                            text.G = b.U8();
                            text.B = b.U8();
                            text.A = b.U8();
                        }

                        if ((f1 & 0x02) != 0)
                            b.U16();
                        if ((f2 & 0x20) != 0)
                        {
                            text.Align = b.U8();
                            text.LeftMargin = b.U16() / 20f;
                            text.RightMargin = b.U16() / 20f;
                            text.Indent = b.U16() / 20f;
                            text.Leading = b.S16() / 20f;
                        }

                        text.Variable = b.String();
                        if ((f1 & 0x80) != 0)
                            text.Text = b.String();
                        file.Characters[text.Id] = text;
                        break;
                    }

                case 34: // DefineButton2
                    {
                        var button = new GfxButton { Id = b.U16() };
                        b.U8();
                        b.U16();
                        while (true)
                        {
                            int flags = b.U8();
                            if (flags == 0)
                                break;
                            var record = new GfxButtonRecord
                            {
                                States = flags & 0x0F,
                                CharacterId = b.U16(),
                                Depth = b.U16(),
                                Matrix = b.Matrix(),
                                ColorTransform = b.ColorTransform()
                            };
                            button.Records.Add(record);
                            if ((flags & 0x10) != 0)
                                break; // filter list: not read, the remaining records are lost
                            if ((flags & 0x20) != 0)
                                b.U8();
                        }

                        file.Characters[button.Id] = button;
                        break;
                    }

                case 11:
                case 33:
                    {
                        int id = b.U16();
                        file.Characters[id] = new GfxOther { Id = id, Tag = code };
                        break;
                    }

                case 56: // ExportAssets
                    {
                        int count = b.U16();
                        for (int i = 0; i < count; i++)
                        {
                            int id = b.U16();
                            file.Exports[b.String()] = id;
                        }

                        break;
                    }

                case 57:
                case 71: // ImportAssets
                    {
                        string url = b.String();
                        if (code == 71)
                        {
                            b.U8();
                            b.U8();
                        }

                        int count = b.U16();
                        for (int i = 0; i < count; i++)
                        {
                            int id = b.U16();
                            file.Characters[id] = new GfxImport { Id = id, Url = url, Name = b.String() };
                        }

                        break;
                    }

                case 78: // DefineScalingGrid
                    {
                        int id = b.U16();
                        file.ScalingGrids[id] = b.Rect();
                        break;
                    }

                case 1001:
                case 1009: // GFx: external image
                    {
                        int id = code == 1009 ? (int)(b.U32() & 0xFFFF) : b.U16();
                        var image = new GfxImage { Id = id, Format = b.U16(), Width = b.U16(), Height = b.U16() };
                        if (code == 1009)
                            image.ExportName = b.PascalString();
                        image.FileName = b.PascalString();
                        file.Images[id] = image;
                        break;
                    }

                case 1008: // GFx: rectangle of an atlas image
                    {
                        var sub = new GfxSubImage { Id = b.U16(), ImageId = b.U16() };
                        sub.Left = b.U16();
                        sub.Top = b.U16();
                        sub.Right = b.U16();
                        sub.Bottom = b.U16();
                        file.Characters[sub.Id] = sub;
                        break;
                    }
            }
        }

        private static GfxDisplayOp ReadPlace(BitReader b, int code)
        {
            var op = new GfxDisplayOp();
            if (code == 4)
            {
                op.CharacterId = b.U16();
                op.Depth = b.U16();
                op.Matrix = b.Matrix();
                return op;
            }

            int flags = b.U8();
            int flags2 = code == 70 ? b.U8() : 0;
            op.Depth = b.U16();
            if ((flags2 & 0x08) != 0 || ((flags2 & 0x10) != 0 && (flags & 0x02) != 0))
                b.String();
            op.Move = (flags & 0x01) != 0;
            if ((flags & 0x02) != 0)
                op.CharacterId = b.U16();
            if ((flags & 0x04) != 0)
                op.Matrix = b.Matrix();
            if ((flags & 0x08) != 0)
                op.ColorTransform = b.ColorTransform();
            if ((flags & 0x10) != 0)
                b.U16();
            if ((flags & 0x20) != 0)
                op.Name = b.String();
            if ((flags & 0x40) != 0)
                op.ClipDepth = b.U16();
            if ((flags2 & 0x01) != 0)
                return op; // filter list: not read, the fields after it are lost
            if ((flags2 & 0x02) != 0)
                op.BlendMode = b.U8();
            if ((flags2 & 0x04) != 0)
                b.U8();
            if ((flags2 & 0x20) != 0)
                op.Visible = b.U8();
            return op;
        }

        private static List<GfxFill> ReadFillStyles(BitReader b, int version)
        {
            int count = b.U8();
            if (count == 0xFF && version >= 2)
                count = b.U16();
            var fills = new List<GfxFill>(count);
            for (int i = 0; i < count; i++)
                fills.Add(ReadFillStyle(b, version));
            return fills;
        }

        private static GfxFill ReadFillStyle(BitReader b, int version)
        {
            var fill = new GfxFill { Type = b.U8() };
            switch (fill.Type)
            {
                case 0x00:
                    fill.Kind = GfxFillKind.Solid;
                    fill.R = b.U8();
                    fill.G = b.U8();
                    fill.B = b.U8();
                    fill.A = version >= 3 ? b.U8() : (byte)255;
                    break;

                case 0x10:
                case 0x12:
                case 0x13:
                    {
                        fill.Kind = GfxFillKind.Gradient;
                        b.Matrix();
                        b.Align();
                        b.UB(4);
                        int stops = b.UB(4);
                        for (int i = 0; i < stops; i++)
                        {
                            b.U8();
                            byte r = b.U8(), g = b.U8(), bl = b.U8();
                            byte a = version >= 3 ? b.U8() : (byte)255;
                            if (i == 0)
                            {
                                // A gradient is drawn as its first colour.
                                fill.R = r;
                                fill.G = g;
                                fill.B = bl;
                                fill.A = a;
                            }
                        }

                        if (fill.Type == 0x13)
                            b.S16();
                        break;
                    }

                case 0x40:
                case 0x41:
                case 0x42:
                case 0x43:
                    {
                        fill.Kind = GfxFillKind.Bitmap;
                        fill.BitmapId = b.U16();
                        GfxMatrix m = b.Matrix();
                        fill.Matrix = new GfxMatrix(m.A / 20f, m.B / 20f, m.C / 20f, m.D / 20f, m.Tx, m.Ty);
                        break;
                    }

                default:
                    throw new InvalidDataException($"fill type {fill.Type:X2}");
            }

            return fill;
        }

        private static void SkipLineStyles(BitReader b, int version)
        {
            int count = b.U8();
            if (count == 0xFF)
                count = b.U16();
            for (int i = 0; i < count; i++)
            {
                if (version < 4)
                {
                    b.U16();
                    b.U8();
                    b.U8();
                    b.U8();
                    if (version >= 3)
                        b.U8();
                    continue;
                }

                b.U16();
                b.Align();
                b.UB(2);
                int join = b.UB(2);
                int hasFill = b.UB(1);
                b.UB(3);
                b.UB(5);
                b.UB(1);
                b.UB(2);
                b.Align();
                if (join == 2)
                    b.U16();
                if (hasFill != 0)
                {
                    ReadFillStyle(b, version);
                }
                else
                {
                    b.U8();
                    b.U8();
                    b.U8();
                    b.U8();
                }
            }
        }

        /// <summary>
        /// Reads the edges only to learn which fills are used and the box each one covers: the interface is made
        /// of rectangles filled with pieces of the atlas, so the box is all that has to be drawn.
        /// </summary>
        private static void ReadShape(BitReader b, int version, GfxShape shape)
        {
            var all = ReadFillStyles(b, version);
            SkipLineStyles(b, version);
            b.Align();
            int fillBits = b.UB(4), lineBits = b.UB(4);
            int x = 0, y = 0, fill0 = 0, fill1 = 0, fillBase = 0;
            var boxes = new Dictionary<int, int[]>();

            void Touch(int px, int py)
            {
                for (int k = 0; k < 2; k++)
                {
                    int fill = k == 0 ? fill0 : fill1;
                    if (fill == 0)
                        continue;
                    int index = fillBase + fill - 1;
                    if (!boxes.TryGetValue(index, out int[] box))
                    {
                        boxes[index] = new[] { px, py, px, py };
                        continue;
                    }

                    box[0] = Math.Min(box[0], px);
                    box[1] = Math.Min(box[1], py);
                    box[2] = Math.Max(box[2], px);
                    box[3] = Math.Max(box[3], py);
                }
            }

            while (true)
            {
                if (b.UB(1) == 0)
                {
                    int flags = b.UB(5);
                    if (flags == 0)
                        break;
                    if ((flags & 1) != 0)
                    {
                        int n = b.UB(5);
                        x = b.SB(n);
                        y = b.SB(n);
                    }

                    if ((flags & 2) != 0)
                        fill0 = b.UB(fillBits);
                    if ((flags & 4) != 0)
                        fill1 = b.UB(fillBits);
                    if ((flags & 8) != 0)
                        b.UB(lineBits);
                    if ((flags & 16) != 0)
                    {
                        b.Align();
                        var more = ReadFillStyles(b, version);
                        SkipLineStyles(b, version);
                        b.Align();
                        fillBase = all.Count;
                        all.AddRange(more);
                        fillBits = b.UB(4);
                        lineBits = b.UB(4);
                        fill0 = fill1 = 0;
                    }

                    Touch(x, y);
                }
                else if (b.UB(1) != 0)
                {
                    int n = b.UB(4) + 2;
                    Touch(x, y);
                    if (b.UB(1) != 0)
                    {
                        x += b.SB(n);
                        y += b.SB(n);
                    }
                    else if (b.UB(1) != 0)
                    {
                        y += b.SB(n);
                    }
                    else
                    {
                        x += b.SB(n);
                    }

                    Touch(x, y);
                }
                else
                {
                    int n = b.UB(4) + 2;
                    Touch(x, y);
                    x += b.SB(n);
                    y += b.SB(n);
                    Touch(x, y);
                    x += b.SB(n);
                    y += b.SB(n);
                    Touch(x, y);
                }
            }

            b.Align();
            for (int i = 0; i < all.Count; i++)
            {
                if (!boxes.TryGetValue(i, out int[] box))
                    continue;
                GfxFill fill = all[i];
                fill.Box = new GfxRect(box[0] / 20f, box[1] / 20f, box[2] / 20f, box[3] / 20f);
                shape.Fills.Add(fill);
            }
        }

        private sealed class BitReader
        {
            private readonly byte[] _data;
            private int _bit;

            public BitReader(byte[] data) => _data = data;

            public int Position { get; set; }

            public void Align()
            {
                if (_bit == 0)
                    return;
                _bit = 0;
                Position++;
            }

            public int UB(int count)
            {
                int value = 0;
                for (int i = 0; i < count; i++)
                {
                    value = (value << 1) | ((_data[Position] >> (7 - _bit)) & 1);
                    if (++_bit == 8)
                    {
                        _bit = 0;
                        Position++;
                    }
                }

                return value;
            }

            public int SB(int count)
            {
                if (count == 0)
                    return 0;
                int value = UB(count);
                if ((value & (1 << (count - 1))) != 0)
                    value -= 1 << count;
                return value;
            }

            private float FB(int count) => SB(count) / 65536f;

            public byte U8()
            {
                Align();
                return _data[Position++];
            }

            public ushort U16()
            {
                Align();
                ushort value = (ushort)(_data[Position] | (_data[Position + 1] << 8));
                Position += 2;
                return value;
            }

            public short S16() => unchecked((short)U16());

            public uint U32()
            {
                Align();
                uint value = BitConverter.ToUInt32(_data, Position);
                Position += 4;
                return value;
            }

            public string String()
            {
                Align();
                int end = Array.IndexOf(_data, (byte)0, Position);
                if (end < 0)
                    throw new InvalidDataException("unterminated string");
                string value = Encoding.UTF8.GetString(_data, Position, end - Position);
                Position = end + 1;
                return value;
            }

            public string PascalString()
            {
                int length = U8();
                string value = Encoding.UTF8.GetString(_data, Position, length);
                Position += length;
                return value;
            }

            public GfxRect Rect()
            {
                Align();
                int n = UB(5);
                int xMin = SB(n), xMax = SB(n), yMin = SB(n), yMax = SB(n);
                Align();
                return new GfxRect(xMin / 20f, yMin / 20f, xMax / 20f, yMax / 20f);
            }

            public GfxMatrix Matrix()
            {
                Align();
                float a = 1f, d = 1f, bb = 0f, c = 0f;
                if (UB(1) != 0)
                {
                    int n = UB(5);
                    a = FB(n);
                    d = FB(n);
                }

                if (UB(1) != 0)
                {
                    int n = UB(5);
                    bb = FB(n);
                    c = FB(n);
                }

                int t = UB(5);
                int tx = SB(t), ty = SB(t);
                Align();
                return new GfxMatrix(a, bb, c, d, tx / 20f, ty / 20f);
            }

            public GfxColorTransform ColorTransform()
            {
                Align();
                bool hasAdd = UB(1) != 0, hasMultiply = UB(1) != 0;
                int n = UB(4);
                var transform = new GfxColorTransform();
                if (hasMultiply)
                {
                    for (int i = 0; i < 4; i++)
                        transform.Multiply[i] = SB(n);
                }

                if (hasAdd)
                {
                    for (int i = 0; i < 4; i++)
                        transform.Add[i] = SB(n);
                }

                Align();
                return transform;
            }
        }
    }
}
