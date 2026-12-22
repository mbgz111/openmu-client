#nullable enable
using System;
using System.Collections.Generic;
using Client.Data.GFX;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Gfx
{
    /// <summary>
    /// One object placed on the stage of an original interface window: an instance of a sprite, shape, text field
    /// or button of the layout file. The instance names of the file ("_HPbar", "txtValue"...) are the handles the
    /// game code uses to show values in the window.
    /// </summary>
    public sealed class GfxNode
    {
        private readonly GfxMovie _movie;
        private Dictionary<long, GfxNode>? _pool;

        internal GfxNode(GfxMovie movie, GfxCharacter? character, GfxNode? parent)
        {
            _movie = movie;
            Character = character;
            Parent = parent;
        }

        public GfxCharacter? Character { get; }
        public GfxNode? Parent { get; }
        public string? Name { get; internal set; }
        public int Depth { get; internal set; }

        /// <summary>When set, the node is a mask for the siblings up to this depth and is not drawn itself.</summary>
        public int ClipDepth { get; internal set; } = -1;

        public GfxMatrix Matrix { get; set; } = GfxMatrix.Identity;
        public float Alpha { get; set; } = 1f;
        public Color Tint { get; set; } = Color.White;
        public bool Visible { get; set; } = true;

        /// <summary>Text shown by a text field; null shows nothing (the placeholder of the file is not drawn).</summary>
        public string? Text { get; set; }

        public Color? TextColor { get; set; }

        /// <summary>
        /// Shows the text on several lines even when the field of the file is a one-line field (the scripts of the
        /// file switch this on for message texts): line breaks are kept and long lines are wrapped at the field's width.
        /// </summary>
        public bool TextWrap { get; set; }

        /// <summary>
        /// Scaling grid of this instance, for windows whose scripts resize the frame art themselves: the art outside
        /// the grid keeps its size when the instance is stretched. Replaces the grid of the file, if any.
        /// </summary>
        public GfxRect? ScalingGrid { get; set; }

        /// <summary>
        /// Part of the node that is drawn, in its own coordinates (gauges that fill up, lists that scroll).
        /// </summary>
        public GfxRect? Clip { get; set; }

        /// <summary>Drawn after the node's own content, in the node's coordinates (icons, 3D item previews).</summary>
        public Action<GfxDrawContext, GfxNode, GfxMatrix, float>? Painter { get; set; }

        /// <summary>Free slot for the code that drives the window (remembered positions, original scale...).</summary>
        public object? Tag { get; set; }

        public List<GfxNode> Children { get; } = new();
        public int Frame { get; private set; }

        public int FrameCount => Character is GfxSprite sprite ? sprite.FrameCount : 1;

        public float X => Matrix.Tx;
        public float Y => Matrix.Ty;

        public void MoveTo(float x, float y) => Matrix = Matrix.WithTranslation(x, y);

        public void SetScale(float x, float y) => Matrix = Matrix.WithScale(x, y);

        /// <summary>Child by instance name; a dotted path walks down ("mcExpBar._Expbar.mcValue").</summary>
        public GfxNode? Find(string path)
        {
            GfxNode? node = this;
            int start = 0;
            while (node != null && start <= path.Length)
            {
                int dot = path.IndexOf('.', start);
                ReadOnlySpan<char> part = dot < 0 ? path.AsSpan(start) : path.AsSpan(start, dot - start);
                node = node.Child(part);
                if (dot < 0)
                    break;
                start = dot + 1;
            }

            return node;
        }

        /// <summary>First descendant with the instance name, searched level by level.</summary>
        public GfxNode? FindDeep(string name)
        {
            var queue = new Queue<GfxNode>();
            queue.Enqueue(this);
            while (queue.Count > 0)
            {
                GfxNode node = queue.Dequeue();
                foreach (GfxNode child in node.Children)
                {
                    if (child.Name == name)
                        return child;
                    queue.Enqueue(child);
                }
            }

            return null;
        }

        private GfxNode? Child(ReadOnlySpan<char> name)
        {
            foreach (GfxNode child in Children)
            {
                if (child.Name != null && name.SequenceEqual(child.Name))
                    return child;
            }

            return null;
        }

        public bool GotoLabel(string label)
        {
            if (Character is not GfxSprite sprite || !sprite.Labels.TryGetValue(label, out int frame))
                return false;
            GotoFrame(frame);
            return true;
        }

        /// <summary>
        /// Shows a frame of the sprite's timeline. An object that stays at its depth keeps its instance (and so
        /// whatever the game code set on it); its position follows the timeline.
        /// </summary>
        public void GotoFrame(int frame)
        {
            if (Character is not GfxSprite sprite || sprite.FrameCount == 0)
                return;
            frame = Math.Clamp(frame, 0, sprite.FrameCount - 1);
            if (frame == Frame && Children.Count > 0)
                return;
            Frame = frame;
            Build(sprite, frame);
        }

        internal void Build(GfxSprite sprite, int frame)
        {
            _pool ??= new Dictionary<long, GfxNode>();
            var byDepth = new SortedDictionary<int, GfxNode>();
            for (int f = 0; f <= frame && f < sprite.Frames.Count; f++)
            {
                foreach (GfxDisplayOp op in sprite.Frames[f])
                {
                    if (op.Remove)
                    {
                        byDepth.Remove(op.Depth);
                        continue;
                    }

                    byDepth.TryGetValue(op.Depth, out GfxNode? node);
                    if (op.CharacterId >= 0 && (node == null || node.Character?.Id != op.CharacterId))
                    {
                        GfxNode? previous = node;
                        long key = ((long)op.Depth << 32) | (uint)op.CharacterId;
                        if (!_pool.TryGetValue(key, out node))
                        {
                            node = _movie.Instantiate(op.CharacterId, this);
                            _pool[key] = node;
                        }

                        node.Depth = op.Depth;
                        node.Matrix = previous != null && op.Move ? previous.Matrix : GfxMatrix.Identity;
                        node.TimelineAlpha = previous != null && op.Move ? previous.TimelineAlpha : 1f;
                        node.Name = previous != null && op.Move ? previous.Name : null;
                        node.ClipDepth = -1;
                        byDepth[op.Depth] = node;
                    }

                    if (node == null)
                        continue;
                    if (op.Matrix.HasValue)
                        node.Matrix = op.Matrix.Value;
                    if (op.ColorTransform != null)
                        node.TimelineAlpha = Math.Clamp(op.ColorTransform.Multiply[3] / 256f, 0f, 1f);
                    if (op.Name != null)
                        node.Name = op.Name;
                    if (op.ClipDepth >= 0)
                        node.ClipDepth = op.ClipDepth;
                    if (op.Visible == 0)
                        node.Visible = false;
                }
            }

            Children.Clear();
            Children.AddRange(byDepth.Values);
        }

        /// <summary>Alpha given by the timeline (fades drawn by the artist), multiplied with <see cref="Alpha"/>.</summary>
        internal float TimelineAlpha { get; set; } = 1f;

        /// <summary>Transform from the node's coordinates to the movie's stage.</summary>
        public GfxMatrix StageMatrix()
        {
            GfxMatrix matrix = Matrix;
            for (GfxNode? node = Parent; node != null; node = node.Parent)
                matrix = GfxMatrix.Multiply(node.Matrix, matrix);
            return matrix;
        }

        /// <summary>Box of the node's own art in its own coordinates (shapes and text fields of the visible children).</summary>
        public bool TryGetLocalBounds(out GfxRect bounds)
        {
            float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
            Accumulate(this, GfxMatrix.Identity, ref left, ref top, ref right, ref bottom);
            bounds = new GfxRect(left, top, right, bottom);
            return right >= left && bottom >= top;
        }

        private static void Accumulate(GfxNode node, in GfxMatrix matrix, ref float left, ref float top, ref float right, ref float bottom)
        {
            GfxRect? box = node.Character switch
            {
                GfxShape shape => shape.Bounds,
                GfxEditText text => text.Bounds,
                _ => null
            };

            if (box.HasValue)
            {
                (float x0, float y0) = matrix.Apply(box.Value.Left, box.Value.Top);
                (float x1, float y1) = matrix.Apply(box.Value.Right, box.Value.Bottom);
                left = Math.Min(left, Math.Min(x0, x1));
                right = Math.Max(right, Math.Max(x0, x1));
                top = Math.Min(top, Math.Min(y0, y1));
                bottom = Math.Max(bottom, Math.Max(y0, y1));
            }

            foreach (GfxNode child in node.Children)
            {
                if (child.Visible)
                    Accumulate(child, GfxMatrix.Multiply(matrix, child.Matrix), ref left, ref top, ref right, ref bottom);
            }
        }
    }
}
