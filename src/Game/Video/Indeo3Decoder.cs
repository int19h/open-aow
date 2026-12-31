// Changed for OpenAoW on 2026-12-22: adapted from libavcodec/indeo3.c of FFmpeg 7.1 and
// rewritten in C#. The original is under the GNU Lesser General Public License, version 2.1 or later.
// The notice below names the GNU General Public License, version 3, in its place, as section 3 of that
// license allows. It is unchanged apart from that.

// Indeo Video v3 compatible decoder
// Copyright (c) 2009 - 2011 Maxim Poliakovski
//
// This file is part of FFmpeg.
//
// FFmpeg is free software; you can redistribute it and/or
// modify it under the terms of the GNU General Public
// License as published by the Free Software Foundation; either
// version 3 of the License, or (at your option) any later version.
//
// FFmpeg is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the GNU
// General Public License for more details.
//
// You should have received a copy of the GNU General Public
// License along with FFmpeg; if not, write to the Free Software
// Foundation, Inc., 51 Franklin Street, Fifth Floor, Boston, MA 02110-1301 USA

using System.Buffers.Binary;
using Aow.Rtl;

namespace Aow.Game.Video;

/// <summary>Decodes Indeo Video 3 (IV31 and IV32), the codec of the intro film. A picture is a tree of
/// cells, and a cell is a copy from the previous picture, a set of deltas to the previous picture or a
/// set of deltas to the line above it. Data that breaks the format throws
/// <see cref="InvalidDataException"/>.</summary>
internal sealed class Indeo3Decoder
{
    // The four codes of the cell tree.
    private const int SplitRows = 0;
    private const int SplitColumns = 1;
    private const int NoMotionOrCopy = 2;
    private const int MotionOrDeltas = 3;

    private const int MaximumDepth = 20;
    private const int FileHeaderLength = 16;

    // The four letters FRMH.
    private const uint FrameHeaderSignature = 0x4652_4D48;
    private const int PictureHeaderLength = 48;

    // The fields of the picture header before the height: version, flags, length, table offset, a reserved
    // byte and a checksum. The length among them tells whether the rest is there.
    private const int FieldsBeforeSizeLength = 12;

    // The descriptions of the format know no other version.
    private const int BitstreamVersion = 32;

    // The length of the data of a frame that holds no picture. It ends before the plane offsets.
    private const int EmptyPictureLength = 16;

    // No plane starts in this many bytes at the end of the data, as FFmpeg checks it.
    private const int PlaneEndMargin = 16;

    // The sizes of a picture that the format allows.
    private const int MinimumPictureSize = 16;
    private const int MaximumPictureWidth = 640;
    private const int MaximumPictureHeight = 480;

    // Cells are measured in blocks of this many pixels in width and in height.
    private const int BlockSize = 4;
    private const int BlockMask = BlockSize - 1;

    // A block is coded in this many lines. In a tall block each one stands for two lines of pixels.
    private const int CodedLinesPerBlock = 4;

    // A cell names its vector with one byte.
    private const int MaximumMotionVectorCount = 256;

    // A vector is a signed byte for y and one for x.
    private const int MotionVectorLength = 2;

    // A code byte below this one stands for deltas. The bytes above it are the values of BlockCode,
    // and the byte itself has no meaning.
    private const int FirstBlockCode = 248;

    // The code of a repeat and the line it goes up to have this sum, so 0xFF goes up to line 2.
    private const int RepeatCodeAndLineSum = 257;

    // The byte behind BlockCode.Run: a count of blocks in five bits and one flag. The two bits above stay zero.
    private const int RunCountMask = 0b0001_1111;
    private const int RunSkipFlag = 0b0010_0000;
    private const int RunLimit = 64;

    /// <summary>A decoded value has seven bits, so there are this many.</summary>
    internal const int PixelValueCount = 128;

    /// <summary>One color stands for a square of pixels. The shift turns a pixel position into the
    /// position of its color.</summary>
    internal const int ColorShift = 2;

    /// <summary>The width and the height in pixels of the square that one color stands for.</summary>
    internal const int ColorSquareSize = 1 << ColorShift;

    // One frame decodes into the picture the other one is predicted from, as its header says.
    private int _current;

    private readonly Plane _luma;
    private readonly Plane _blue;
    private readonly Plane _red;

    public Indeo3Decoder(int width, int height)
    {
        if (width is < MinimumPictureSize or > MaximumPictureWidth || height is < MinimumPictureSize or > MaximumPictureHeight
            || (width & BlockMask) != 0 || (height & BlockMask) != 0)
        {
            throw Damaged($"a picture of {width} by {height}");
        }

        Width = width;
        Height = height;
        _luma = new(width, height, stripWidth: 40);
        int colorWidth = ((width / ColorSquareSize) + BlockMask) & ~BlockMask;
        int colorHeight = ((height / ColorSquareSize) + BlockMask) & ~BlockMask;
        _blue = new(colorWidth, colorHeight, stripWidth: 10);
        _red = new(colorWidth, colorHeight, stripWidth: 10);
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>A row of the picture's brightness. The values have seven bits.</summary>
    public ReadOnlySpan<byte> LumaRow(int y) => _luma.Row(_current, y);

    /// <summary>A row of the blue difference, one value for four by four pixels. The value 64 is no color.</summary>
    public ReadOnlySpan<byte> BlueRow(int y) => _blue.Row(_current, y);

    /// <summary>A row of the red difference, one value for four by four pixels. The value 64 is no color.</summary>
    public ReadOnlySpan<byte> RedRow(int y) => _red.Row(_current, y);

    /// <summary>Decodes the next frame of the film.</summary>
    /// <returns>False when the frame holds no picture, so the last one stays.</returns>
    public bool Decode(ReadOnlySpan<byte> frame)
    {
        if (frame.Length < FileHeaderLength + FieldsBeforeSizeLength)
        {
            throw Damaged("a frame without a header");
        }

        uint number = BinaryPrimitives.ReadUInt32LittleEndian(frame);
        uint reserved = BinaryPrimitives.ReadUInt32LittleEndian(frame[4..]);
        uint checksum = BinaryPrimitives.ReadUInt32LittleEndian(frame[8..]);
        uint length = BinaryPrimitives.ReadUInt32LittleEndian(frame[12..]);
        if ((number ^ reserved ^ length ^ FrameHeaderSignature) != checksum)
        {
            throw Damaged("a wrong checksum");
        }

        ReadOnlySpan<byte> picture = frame[FileHeaderLength..];
        int version = BinaryPrimitives.ReadUInt16LittleEndian(picture);
        if (version != BitstreamVersion)
        {
            throw Damaged($"codec version {version}");
        }

        int flags = BinaryPrimitives.ReadUInt16LittleEndian(picture[2..]);
        long dataLength = (BinaryPrimitives.ReadUInt32LittleEndian(picture[4..]) + 7L) / 8;
        if (dataLength == EmptyPictureLength)
        {
            return false;
        }

        dataLength = Math.Min(dataLength, picture.Length);
        if (dataLength < PictureHeaderLength + PlaneEndMargin)
        {
            throw Damaged("a frame without a picture");
        }

        picture = picture[..(int)dataLength];
        const int eightBitPixels = 1 << 1;
        const int halfPixelMotion = 0b0011 << 4;

        // The bit that names the picture this frame decodes into.
        const int bufferShift = 9;
        if ((flags & (eightBitPixels | halfPixelMotion)) != 0)
        {
            throw Damaged($"picture flags {flags:X4}");
        }

        int height = BinaryPrimitives.ReadUInt16LittleEndian(picture[12..]);
        int width = BinaryPrimitives.ReadUInt16LittleEndian(picture[14..]);
        if (width != Width || height != Height)
        {
            throw Damaged($"a frame of {width} by {height} in a film of {Width} by {Height}");
        }

        uint luma = BinaryPrimitives.ReadUInt32LittleEndian(picture[16..]);
        uint red = BinaryPrimitives.ReadUInt32LittleEndian(picture[20..]);
        uint blue = BinaryPrimitives.ReadUInt32LittleEndian(picture[24..]);
        ReadOnlySpan<byte> alternateTables = picture[32..PictureHeaderLength];
        int tableOffset = picture[8];

        _current = (flags >> bufferShift) & 1;
        DecodePlane(_luma, data: PlaneData(picture, start: luma, red, blue), tableOffset, alternateTables);
        DecodePlane(_blue, data: PlaneData(picture, start: blue, luma, red), tableOffset, alternateTables);
        DecodePlane(_red, data: PlaneData(picture, start: red, luma, blue), tableOffset, alternateTables);
        return true;
    }

    private static InvalidDataException Damaged(string what) => new($"The Indeo 3 data has {what}.");

    // The planes have no fixed order. A plane ends where the next one starts.
    private static ReadOnlySpan<byte> PlaneData(ReadOnlySpan<byte> picture, uint start, uint other1, uint other2)
    {
        if (start < PictureHeaderLength || start >= picture.Length - PlaneEndMargin)
        {
            throw Damaged($"a plane at byte {start}");
        }

        uint end = (uint)picture.Length;
        if (other1 > start && other1 < end)
        {
            end = other1;
        }

        if (other2 > start && other2 < end)
        {
            end = other2;
        }

        return picture[(int)start..(int)end];
    }

    private void DecodePlane(Plane plane, ReadOnlySpan<byte> data, int tableOffset, ReadOnlySpan<byte> alternateTables)
    {
        if (data.Length < 4)
        {
            throw Damaged("a plane without a header");
        }

        uint vectorCount = BinaryPrimitives.ReadUInt32LittleEndian(data);
        data = data[4..];
        if (vectorCount > MaximumMotionVectorCount || vectorCount * MotionVectorLength > data.Length)
        {
            throw Damaged($"{vectorCount} motion vectors");
        }

        int vectorLength = (int)vectorCount * MotionVectorLength;
        CellReader reader = new(data[..vectorLength], data: data[vectorLength..], alternateTables, tableOffset);
        Cell whole = new(X: 0, Y: 0, plane.Width / BlockSize, plane.Height / BlockSize, IsInDeltaTree: false, Motion: null);
        ReadTree(plane, ref reader, cell: whole, depth: MaximumDepth);
    }

    // Reads the codes of one cell until the cell is drawn. A split draws its first part and goes on with
    // the rest. Every step reads bits and every split makes a cell smaller, so damaged data ends.
    private void ReadTree(Plane plane, ref CellReader reader, Cell cell, int depth)
    {
        if (depth == 0)
        {
            throw Damaged("a cell tree that is too deep");
        }

        while (true)
        {
            int code = reader.ReadCode();
            switch (code)
            {
                case SplitRows:
                    {
                        int first = SplitLength(cell.Height);
                        if (first >= cell.Height)
                        {
                            throw Damaged("a split of one row");
                        }

                        ReadTree(plane, ref reader, cell: cell with { Height = first }, depth: depth - 1);
                        cell = cell with { Y = cell.Y + first, Height = cell.Height - first };
                        break;
                    }

                case SplitColumns:
                    {
                        int first = cell.Width > plane.StripWidth
                            ? (cell.Width <= plane.StripWidth * 2 ? 1 : 2) * plane.StripWidth
                            : SplitLength(cell.Width);
                        if (first >= cell.Width)
                        {
                            throw Damaged("a split of one column");
                        }

                        ReadTree(plane, ref reader, cell: cell with { Width = first }, depth: depth - 1);
                        cell = cell with { X = cell.X + first, Width = cell.Width - first };
                        break;
                    }

                case NoMotionOrCopy when !cell.IsInDeltaTree:
                    cell = cell with { IsInDeltaTree = true, Motion = null };
                    break;

                case NoMotionOrCopy:
                    // The second code is 0 or 1. FFmpeg draws both alike, and the intro film has no 1.
                    if (reader.ReadCode() > 1)
                    {
                        throw Damaged("an unknown copy code");
                    }

                    CopyCell(plane, cell);
                    return;

                case MotionOrDeltas when !cell.IsInDeltaTree:
                    cell = cell with { IsInDeltaTree = true, Motion = reader.ReadMotion() };
                    break;

                case MotionOrDeltas:
                    DrawCell(plane, ref reader, cell);
                    return;

                default:
                    throw new System.Diagnostics.UnreachableException("A code has two bits.");
            }
        }
    }

    // Half of the length, rounded to an even count of blocks. Two blocks split into one and one.
    private static int SplitLength(int length) => length > 2 ? (length + 2) / 4 * 2 : 1;

    // The start of the pixels a cell with motion is predicted from, in the other picture.
    private static int MotionSource(Plane plane, in Cell cell, MotionVector motion)
    {
        int x = (cell.X * BlockSize) + motion.X;
        int y = (cell.Y * BlockSize) + motion.Y;
        // The line above the picture is part of the buffer, so a vector can reach it.
        return y < -1 || x < 0 || y + (cell.Height * BlockSize) > plane.Height || x + (cell.Width * BlockSize) > plane.Width
            ? throw Damaged("motion from outside the picture")
            : plane.Offset(x, y);
    }

    private void CopyCell(Plane plane, in Cell cell)
    {
        if (cell.Motion is not { } motion)
        {
            throw Damaged("a copy without motion");
        }

        byte[] target = plane.Pixels(_current);
        byte[] source = plane.Pixels(_current ^ 1);
        int targetOffset = plane.Offset(cell.X * BlockSize, cell.Y * BlockSize);
        int sourceOffset = MotionSource(plane, cell, motion);
        for (int row = 0; row < cell.Height * BlockSize; row++)
        {
            source.AsSpan(sourceOffset, length: cell.Width * BlockSize).CopyTo(target.AsSpan(targetOffset));
            targetOffset += plane.Pitch;
            sourceOffset += plane.Pitch;
        }
    }

    private void DrawCell(Plane plane, ref CellReader reader, in Cell cell)
    {
        int descriptor = reader.ReadByte();
        int mode = descriptor >> 4;
        int table = descriptor & 0xF;
        bool isPredictedInPlace = mode >= CellMode.Doubled && cell.Motion is not null;

        byte[] target = plane.Pixels(_current);
        int targetOffset = plane.Offset(cell.X * BlockSize, cell.Y * BlockSize);
        byte[] reference = target;
        int referenceOffset = targetOffset - plane.Pitch;
        if (isPredictedInPlace)
        {
            CopyCell(plane, cell);
        }
        else if (cell.Motion is { } motion)
        {
            reference = plane.Pixels(_current ^ 1);
            referenceOffset = MotionSource(plane, cell, motion);
        }

        int oddTable, evenTable;
        if (mode is CellMode.SingleAlternate or CellMode.TallAlternate)
        {
            int pair = reader.AlternateTables[table];
            oddTable = (pair >> 4) + reader.TableOffset;
            evenTable = (pair & 0xF) + reader.TableOffset;
        }
        else
        {
            table += reader.TableOffset;
            oddTable = evenTable = table;
        }

        if (oddTable >= Indeo3Tables.TableCount || evenTable >= Indeo3Tables.TableCount)
        {
            throw Damaged($"delta tables {oddTable} and {evenTable}");
        }

        if (table >= Indeo3Tables.FirstRequantizedTable && !isPredictedInPlace)
        {
            ReadOnlySpan<byte> requantized = Indeo3Tables.Requantized(table);
            foreach (ref byte pixel in reference.AsSpan(referenceOffset, length: cell.Width * BlockSize))
            {
                pixel = requantized[pixel];
            }
        }

        BlockShape? shape = (mode, cell.Motion) switch
        {
            (CellMode.Single or CellMode.SingleAlternate, _) => BlockShape.Single,
            (CellMode.Tall or CellMode.TallAlternate, null) => BlockShape.TallLines,
            (CellMode.Doubled, null) => BlockShape.Doubled,
            (CellMode.Doubled, not null) => BlockShape.DoubledInPlace,
            (CellMode.TallInPlace, not null) => BlockShape.TallInPlace,
            _ => null
        };
        BlockPainter painter = new(target, reference, plane.Pitch, isTopOfPicture: cell.Y == 0, keepsSkipped: cell.Motion is null,
            shape: shape ?? throw Damaged($"cell mode {mode}"));
        DrawBlocks(painter, ref reader, cell, targetOffset, referenceOffset, evenTable, oddTable);
    }

    private static void DrawBlocks(in BlockPainter painter, ref CellReader reader, in Cell cell, int targetOffset, int referenceOffset, int evenTable, int oddTable)
    {
        // The lines of a block take the two tables in turn, the even one first.
        Indeo3Tables.DeltaTable evenDeltas = Indeo3Tables.Deltas(evenTable);
        Indeo3Tables.DeltaTable oddDeltas = Indeo3Tables.Deltas(oddTable);
        int columns = painter.IsDoubleWidth ? 2 : 1;
        int rows = painter.IsDoubleHeight ? 2 : 1;
        if (cell.Width % columns != 0 || cell.Height % rows != 0)
        {
            throw Damaged("a cell that its blocks do not fill");
        }

        int linePitch = painter.Pitch * rows;
        int repeatedBlocks = 0;
        bool isSkipping = false;
        for (int y = 0; y < cell.Height; y += rows)
        {
            for (int x = 0; x < cell.Width; x += columns)
            {
                int offset = (y * BlockSize * painter.Pitch) + (x * BlockSize);
                int target = targetOffset + offset;
                int reference = referenceOffset + offset;
                bool isTop = y == 0;
                if (repeatedBlocks > 0)
                {
                    repeatedBlocks--;
                    painter.Repeat(target, referenceOffset: reference, lineCount: CodedLinesPerBlock, isTop, isSkipping);
                    continue;
                }

                for (int line = 0; line < CodedLinesPerBlock;)
                {
                    Indeo3Tables.DeltaTable deltas = (line & 1) == 0 ? evenDeltas : oddDeltas;
                    int code = reader.ReadByte();
                    int lineCount = 1;
                    if (code < FirstBlockCode)
                    {
                        int left, right;
                        if (code < deltas.PairCount)
                        {
                            right = code;
                            left = reader.ReadByte();
                            if (left >= deltas.PairCount)
                            {
                                throw Damaged($"delta {left}");
                            }
                        }
                        else
                        {
                            (left, right) = int.DivRem(code - deltas.PairCount, deltas.QuadBase);
                            if (((line & 1) == 0 ? evenTable : oddTable) >= Indeo3Tables.FirstSwappedTable)
                            {
                                (left, right) = (right, left);
                            }
                        }

                        painter.AddDeltas(target, referenceOffset: reference, deltas, left, right, isTop: isTop && line == 0);
                    }
                    else
                    {
                        bool isWholeBlock = false;
                        switch (code)
                        {
                            case BlockCode.SkipTwo:
                                isSkipping = true;
                                repeatedBlocks = 1;
                                isWholeBlock = true;
                                break;
                            case BlockCode.Skip:
                                isWholeBlock = true;
                                break;
                            case BlockCode.Run:
                                int run = reader.ReadByte();
                                repeatedBlocks = (run & RunCountMask) - 1;
                                if (run >= RunLimit || repeatedBlocks < 0)
                                {
                                    throw Damaged($"block count {run}");
                                }

                                isSkipping = (run & RunSkipFlag) != 0;
                                lineCount = CodedLinesPerBlock - line;
                                painter.Repeat(target, referenceOffset: reference, lineCount, isTop: isTop && line == 0, isSkipping);
                                break;
                            case BlockCode.RepeatTwo:
                                isSkipping = false;
                                repeatedBlocks = 1;
                                lineCount = CodedLinesPerBlock - line;
                                painter.Repeat(target, referenceOffset: reference, lineCount, isTop: isTop && line == 0, isSkipping: false);
                                break;
                            case BlockCode.RepeatToLine4 or BlockCode.RepeatToLine3 or BlockCode.RepeatToLine2:
                                lineCount = RepeatCodeAndLineSum - code - line;
                                if (lineCount <= 0)
                                {
                                    throw Damaged("a repeat that ends before it starts");
                                }

                                painter.Repeat(target, referenceOffset: reference, lineCount, isTop: isTop && line == 0, isSkipping: false);
                                break;
                            default:
                                throw Damaged($"code {code}");
                        }

                        if (isWholeBlock)
                        {
                            if (line != 0)
                            {
                                throw Damaged("a skip inside a block");
                            }

                            lineCount = CodedLinesPerBlock;
                            painter.SkipBlock(target, referenceOffset: reference, isTop);
                        }
                    }

                    line += lineCount;
                    target += linePitch * lineCount;
                    reference += linePitch * lineCount;
                }
            }
        }
    }

    // How a cell is coded, the upper half of its first byte. The alternate modes take their two delta tables
    // from the pairs in the picture header. Any other mode is damage.
    private static class CellMode
    {
        public const int Single = 0;
        public const int SingleAlternate = 1;
        public const int Tall = 3;
        public const int TallAlternate = 4;

        // From this mode on, a cell with motion is copied first and its deltas are added to the copy.
        public const int Doubled = 10;
        public const int TallInPlace = 11;
    }

    // The code bytes that skip or repeat in place of adding deltas. A repeated line takes its reference as it is.
    private static class BlockCode
    {
        // Skip this block and the next one.
        public const int SkipTwo = 0xF9;

        // Skip this block.
        public const int Skip = 0xFA;

        // Repeat or skip a count of blocks, this one included. The next byte holds the count.
        public const int Run = 0xFB;

        // Repeat the rest of this block and the next one.
        public const int RepeatTwo = 0xFC;

        // Repeat up to a line of this block, that line included.
        public const int RepeatToLine4 = 0xFD;
        public const int RepeatToLine3 = 0xFE;
        public const int RepeatToLine2 = 0xFF;
    }

    // How the four lines of a block cover its pixels.
    private enum BlockShape
    {
        // Four by four pixels, one code line for one pixel line.
        Single,

        // Four by eight pixels. The second line of a pair is coded, the first is the average of its neighbors.
        TallLines,

        // Eight by eight pixels, as TallLines with every pixel doubled in width.
        Doubled,

        // Eight by eight pixels over the prediction that is already in place.
        DoubledInPlace,

        // Four by eight pixels over the prediction that is already in place.
        TallInPlace
    }

    // A part of a plane in blocks of four by four pixels.
    private readonly record struct Cell(int X, int Y, int Width, int Height, bool IsInDeltaTree, MotionVector? Motion);

    private readonly record struct MotionVector(int X, int Y);

    // Draws the lines of the blocks of one cell. Pixels have seven bits, so four of them add as one
    // integer and a mask removes what a sum carries into its neighbor.
    private readonly ref struct BlockPainter(Span<byte> target, ReadOnlySpan<byte> reference, int pitch, bool isTopOfPicture, bool keepsSkipped, BlockShape shape)
    {
        private readonly Span<byte> _target = target;
        private readonly ReadOnlySpan<byte> _reference = reference;

        private const uint PixelMask = 0b0111_1111_0111_1111_0111_1111_0111_1111;

        public int Pitch { get; } = pitch;

        public bool IsDoubleWidth => shape is BlockShape.Doubled or BlockShape.DoubledInPlace;

        public bool IsDoubleHeight => shape != BlockShape.Single;

        private bool IsInPlace => shape is BlockShape.DoubledInPlace or BlockShape.TallInPlace;

        public void AddDeltas(int targetOffset, int referenceOffset, Indeo3Tables.DeltaTable deltas, int left, int right, bool isTop)
        {
            switch (shape)
            {
                case BlockShape.Single:
                    Write(targetOffset, pixels: ReadPair(_reference, offset: referenceOffset, deltas, left, right));
                    break;
                case BlockShape.TallLines:
                    {
                        uint line = ReadPair(_reference, offset: referenceOffset, deltas, left, right);
                        Write(targetOffset + Pitch, pixels: line);
                        Write(targetOffset, pixels: isTop && isTopOfPicture ? line : Average(Read(_reference, offset: referenceOffset), below: line));
                        break;
                    }

                case BlockShape.Doubled:
                    AddDoubled(targetOffset, referenceOffset, delta: deltas.DoubledPairs[left], isTop);
                    AddDoubled(targetOffset + BlockSize, referenceOffset: referenceOffset + BlockSize, delta: deltas.DoubledPairs[right], isTop);
                    break;
                case BlockShape.DoubledInPlace:
                    for (int row = 0; row < 2; row++)
                    {
                        Write(targetOffset, pixels: Add(Read(_target, offset: targetOffset), delta: deltas.DoubledPairs[left]));
                        Write(targetOffset + BlockSize, pixels: Add(Read(_target, offset: targetOffset + BlockSize), delta: deltas.DoubledPairs[right]));
                        targetOffset += Pitch;
                    }

                    break;
                case BlockShape.TallInPlace:
                    Write(targetOffset, pixels: ReadPair(_target, offset: targetOffset, deltas, left, right));
                    Write(targetOffset + Pitch, pixels: ReadPair(_target, offset: targetOffset + Pitch, deltas, left, right));
                    break;
                default:
                    throw new System.Diagnostics.UnreachableException();
            }
        }

        // Repeats the reference. A cell without motion leaves the skipped blocks of a run as they are.
        public void Repeat(int targetOffset, int referenceOffset, int lineCount, bool isTop, bool isSkipping)
        {
            if (shape == BlockShape.Doubled || !(isSkipping && keepsSkipped))
            {
                Fill(targetOffset, referenceOffset, lineCount, isTop);
            }
        }

        public void SkipBlock(int targetOffset, int referenceOffset, bool isTop)
        {
            if (!keepsSkipped)
            {
                Fill(targetOffset, referenceOffset, lineCount: CodedLinesPerBlock, isTop);
            }
        }

        private void Fill(int targetOffset, int referenceOffset, int lineCount, bool isTop)
        {
            if (IsInPlace)
            {
                return;
            }

            if (shape == BlockShape.Doubled)
            {
                FillDoubled(targetOffset, referenceOffset, lineCount, isTop);
                FillDoubled(targetOffset + BlockSize, referenceOffset: referenceOffset + BlockSize, lineCount, isTop);
                return;
            }

            // The rows go one after the other: without motion each row reads the one above it.
            int rowCount = IsDoubleHeight ? lineCount * 2 : lineCount;
            for (int row = 0; row < rowCount; row++)
            {
                Write(targetOffset, pixels: Read(_reference, offset: referenceOffset));
                targetOffset += Pitch;
                referenceOffset += Pitch;
            }
        }

        private void FillDoubled(int targetOffset, int referenceOffset, int lineCount, bool isTop)
        {
            uint above = Read(_reference, offset: referenceOffset);
            uint line = isTop ? Double(above) : above;
            Write(targetOffset, pixels: isTop ? Average(above, below: line) : line);
            for (int row = 1; row < lineCount * 2; row++)
            {
                Write(targetOffset + (row * Pitch), pixels: line);
            }
        }

        private void AddDoubled(int targetOffset, int referenceOffset, int delta, bool isTop)
        {
            uint above = Read(_reference, offset: referenceOffset);
            uint line = Add(isTop ? Double(above) : above, delta);
            Write(targetOffset + Pitch, pixels: line);
            Write(targetOffset, pixels: isTop && isTopOfPicture ? line : Average(above, below: line));
        }

        // Every even pixel stands for itself and its right neighbor.
        private static uint Double(uint pixels)
        {
            pixels &= 0x00FF_00FF;
            return pixels | (pixels << 8);
        }

        private static uint Average(uint above, uint below) => ((above + below) >> 1) & PixelMask;

        private static uint Add(uint pixels, int delta) => unchecked(pixels + (uint)delta) & PixelMask;

        // The two halves add apart, so the left pair does not carry into the right one.
        private static uint ReadPair(ReadOnlySpan<byte> pixels, int offset, Indeo3Tables.DeltaTable deltas, int left, int right)
        {
            uint four = Read(pixels, offset);
            uint low = unchecked(four + (uint)deltas.Pairs[left]).TruncateToUInt16();
            uint high = unchecked((four >> 16) + (uint)deltas.Pairs[right]) << 16;
            return (low | high) & PixelMask;
        }

        private static uint Read(ReadOnlySpan<byte> pixels, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(pixels.Slice(offset, length: 4));

        private void Write(int offset, uint pixels) => BinaryPrimitives.WriteUInt32LittleEndian(_target.Slice(offset, length: 4), value: pixels);
    }

    // The two pictures of one plane. Each has one line more above it, which the first cells of a picture
    // without motion start from.
    private sealed class Plane
    {
        // The line above the picture has the middle of the values, which is gray and no color.
        private const byte LineAboveValue = PixelValueCount / 2;

        private readonly byte[][] _pixels;

        public Plane(int width, int height, int stripWidth)
        {
            Width = width;
            Height = height;
            StripWidth = stripWidth;
            Pitch = (width + 15) & ~0xF;
            _pixels = [Create(), Create()];
        }

        public int Width { get; }

        public int Height { get; }

        public int Pitch { get; }

        /// <summary>The width in blocks of the columns a wide cell splits into.</summary>
        public int StripWidth { get; }

        public byte[] Pixels(int picture) => _pixels[picture];

        public int Offset(int x, int y) => ((y + 1) * Pitch) + x;

        public ReadOnlySpan<byte> Row(int picture, int y) => _pixels[picture].AsSpan(Offset(0, y), length: Width);

        private byte[] Create()
        {
            byte[] pixels = new byte[Pitch * (Height + 1)];
            pixels.AsSpan(0, length: Pitch).Fill(LineAboveValue);
            return pixels;
        }
    }

    // The data of one plane. The two-bit codes of the tree and the bytes of the cells share one stream:
    // the bytes a code needs start at the next whole byte, and the codes go on behind them once the byte
    // that holds the current codes is used up.
    private ref struct CellReader(ReadOnlySpan<byte> vectors, ReadOnlySpan<byte> data, ReadOnlySpan<byte> alternateTables, int tableOffset)
    {
        private readonly ReadOnlySpan<byte> _vectors = vectors;
        private readonly ReadOnlySpan<byte> _data = data;
        private int _bitPosition;
        private int _bytePosition;
        private bool _hasBytesInside;

        public readonly ReadOnlySpan<byte> AlternateTables { get; } = alternateTables;

        public readonly int TableOffset { get; } = tableOffset;

        public int ReadCode()
        {
            if (_hasBytesInside && (_bitPosition & 0b0111) == 0)
            {
                _bitPosition = _bytePosition * 8;
                _hasBytesInside = false;
            }

            int index = _bitPosition >> 3;
            if (index >= _data.Length)
            {
                throw Damaged("a cell tree without an end");
            }

            int code = (_data[index] >> (6 - (_bitPosition & 0b0111))) & 0b0011;
            _bitPosition += 2;
            return code;
        }

        public int ReadByte()
        {
            if (!_hasBytesInside)
            {
                _bytePosition = (_bitPosition + 7) >> 3;
                _hasBytesInside = true;
            }

            return _bytePosition < _data.Length ? _data[_bytePosition++] : throw Damaged("a cell without an end");
        }

        public MotionVector ReadMotion()
        {
            int index = ReadByte() * MotionVectorLength;
            return index < _vectors.Length
                ? new(X: unchecked((sbyte)_vectors[index + 1]), Y: unchecked((sbyte)_vectors[index]))
                : throw Damaged($"motion vector {index / MotionVectorLength}");
        }
    }
}
