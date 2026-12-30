namespace Aow.Rtl.Tests;

public sealed class BitsTests
{
    // One sample of each form. The body is that mask, and a shift plus a mask does not throw in a checked block.
    [Fact]
    public void EachFormMatchesTheMaskForTheSample()
    {
        checked
        {
            int mixed = 0x12_34_56_78;
            Assert.Equal(mixed & 0xFF, mixed.GetByte(0));
            Assert.Equal((mixed >>> 8) & 0xFF, mixed.GetByte(1));
            Assert.Equal((mixed >>> 16) & 0xFF, mixed.GetByte(2));
            Assert.Equal((mixed >>> 24) & 0xFF, mixed.GetByte(3));
            Assert.Equal(mixed & 0xFFFF, mixed.LowWord());
            Assert.Equal((mixed >>> 16) & 0xFFFF, mixed.HighWord());

            int negative = -1;
            Assert.Equal(negative & 0xFF, negative.GetByte(0));
            Assert.Equal((negative >>> 24) & 0xFF, negative.GetByte(3));
            Assert.Equal(negative & 0xFFFF, negative.LowWord());
            Assert.Equal((negative >>> 16) & 0xFFFF, negative.HighWord());

            uint packed = 0xA1B2_C3D4u;
            Assert.Equal(packed & 0xFFu, packed.GetByte(0));
            Assert.Equal((int)(packed >> 8) & 0xFF, (int)packed.GetByte(1));
            Assert.Equal(packed & 0xFFFFu, packed.LowWord());
            Assert.Equal((packed >> 16) & 0xFFFFu, packed.HighWord());

            ushort pair = 0xAB_CD;
            Assert.Equal(pair & 0xFF, pair.GetByte(0));
            uint sum = unchecked(0xFFFF_FFF0u + 0x20u);
            Assert.Equal(sum & 0xFFFFu, sum.LowWord());
        }
    }
}
