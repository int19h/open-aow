using System.Runtime.CompilerServices;

namespace Aow.Rtl;

// A byte or a word taken out of an integer. Each body is the mask it replaces.
// A shift and a mask do not overflow, so checked arithmetic keeps the same bits for every input.
public static class Bits
{
    extension(int value)
    {
        // Index 0 is the low byte. The call sites pass 0, 1, 2 or 3.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetByte(int index) => (value >>> (index * 8)) & 0xFF;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int LowWord() => value & 0xFFFF;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int HighWord() => (value >>> 16) & 0xFFFF;
    }

    extension(uint value)
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public uint GetByte(int index) => (value >>> (index * 8)) & 0xFFu;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public uint LowWord() => value & 0xFFFFu;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public uint HighWord() => (value >>> 16) & 0xFFFFu;
    }

    extension(ushort value)
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetByte(int index) => (value >>> (index * 8)) & 0xFF;
    }
}
