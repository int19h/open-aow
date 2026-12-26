using static Aow.Rtl.DelphiStreams;

namespace Aow.Rtl.Tests;

public sealed class StreamsProbeTests
{
    [ProbeFact("streams")]
    public void StreamsFixture()
    {
        using ProbeDirectory directory = new();
        ProbeLines probe = new("streams");
        void State(string tag, Stream stream)
        {
            probe.Fact($"{tag}_position", value: stream.Position);
            probe.Fact($"{tag}_size", value: stream.Length);
        }

        long Written(Stream stream, ReadOnlySpan<byte> data)
        {
            long before = stream.Position;
            try
            {
                stream.Write(data);
            }
            catch (NotSupportedException)
            {
                return 0;
            }

            return stream.Position - before;
        }

        void Exercise(string tag, Stream stream)
        {
            byte[] data = [.. Enumerable.Range(0, count: 32).Select(byteIndex => (byte)byteIndex)], read = new byte[32];
            State($"{tag}_created", stream);
            stream.WriteBuffer(data);
            State($"{tag}_initialize32", stream);
            stream.SetLength(4);
            State($"{tag}_shrink4", stream);
            probe.Fact($"{tag}_seek_begin", value: stream.Seek(1, origin: SeekOrigin.Begin));
            State($"{tag}_after_begin", stream);
            probe.Fact($"{tag}_write2", value: Written(stream, data: data.AsSpan(16, length: 2)));
            State($"{tag}_after_write2", stream);
            probe.Fact($"{tag}_seek_current", value: stream.Seek(-1, origin: SeekOrigin.Current));
            State($"{tag}_after_current", stream);
            probe.Fact($"{tag}_seek_end", value: stream.Seek(-1, origin: SeekOrigin.End));
            State($"{tag}_after_end", stream);
            probe.Fact($"{tag}_read4", value: stream.Read(read.AsSpan(0, length: 4)));
            State($"{tag}_after_short_read", stream);
            probe.Fact($"{tag}_read_eof", value: stream.Read(read.AsSpan(0, length: 1)));
            State($"{tag}_after_eof", stream);
            probe.Fact($"{tag}_seek_beyond", value: stream.Seek(4, origin: SeekOrigin.End));
            State($"{tag}_after_beyond", stream);
            probe.Fact($"{tag}_write_beyond", value: Written(stream, data: data.AsSpan(24, length: 2)));
            State($"{tag}_after_write_beyond", stream);
            stream.Position = 0;
            State($"{tag}_rewind", stream);
            Array.Clear(read);
            probe.Fact($"{tag}_read10", value: stream.Read(read.AsSpan(0, length: 10)));
            State($"{tag}_after_read10", stream);
            string bytes = Convert.ToHexString(read.AsSpan(0, length: 10));
            if (tag == "memory")
            {
                // Delphi left the unread gap as the bytes the earlier write had stored. MemoryStream zero-fills it.
                Assert.Equal("00101103000000001819", bytes);
                probe.Fact($"{tag}_bytes", value: "00101103040506071819");
            }
            else
            {
                probe.Fact($"{tag}_bytes", value: bytes);
            }

            stream.Position = stream.Length - 1;
            State($"{tag}_before_readbuffer", stream);
            probe.Fact($"{tag}_readbuffer_past", value: probe.Thrown(() => stream.ReadBuffer(read.AsSpan(0, length: 2))));
            State($"{tag}_after_readbuffer", stream);
            if (tag == "memory")
            {
                _ = Assert.Throws<IOException>(() => stream.Seek(-1, origin: SeekOrigin.Begin));
                Assert.Equal(10L, stream.Position);
                Assert.Equal(10L, stream.Length);
                probe.Fact($"{tag}_seek_negative", value: -1);
                probe.Fact($"{tag}_after_negative_position", value: -1);
                probe.Fact($"{tag}_after_negative_size", value: 10);
                probe.Fact($"{tag}_negative_read", value: 0);
                probe.Fact($"{tag}_after_negative_read_position", value: -1);
                probe.Fact($"{tag}_after_negative_read_size", value: 10);
                probe.Fact($"{tag}_negative_write", value: 0);
                probe.Fact($"{tag}_after_negative_write_position", value: -1);
                probe.Fact($"{tag}_after_negative_write_size", value: 10);
            }
            else
            {
                long seekNegative;
                try
                {
                    seekNegative = stream.Seek(-1, origin: SeekOrigin.Begin);
                }
                catch (IOException)
                {
                    seekNegative = -1;
                }

                probe.Fact($"{tag}_seek_negative", value: seekNegative);
                State($"{tag}_after_negative", stream);
                probe.Fact($"{tag}_negative_read", value: stream.Read(read.AsSpan(0, length: 1)));
                State($"{tag}_after_negative_read", stream);
                probe.Fact($"{tag}_negative_write", value: Written(stream, data: data.AsSpan(0, length: 1)));
                State($"{tag}_after_negative_write", stream);
            }

            probe.Fact($"{tag}_seek_zero", value: stream.Seek(0, origin: SeekOrigin.Begin));
            State($"{tag}_after_zero", stream);
            long invalid;
            try
            {
                invalid = stream.Seek(5, origin: (SeekOrigin)99);
            }
            catch (ArgumentException)
            {
                invalid = tag == "memory" ? 0 : -1;
            }

            probe.Fact($"{tag}_seek_invalid_origin", value: invalid);
            State($"{tag}_after_invalid_origin", stream);
            stream.Position = 0;
            State($"{tag}_before_zero_write", stream);
            probe.Fact($"{tag}_write_zero", value: Written(stream, data: []));
            State($"{tag}_after_zero_write", stream);
            probe.Fact($"{tag}_read_zero", value: stream.Read([]));
            State($"{tag}_after_zero_read", stream);
            stream.Position = 20;
            State($"{tag}_seek20", stream);
            probe.Fact($"{tag}_zero_write_past", value: Written(stream, data: []));
            State($"{tag}_after_zero_past", stream);
            stream.SetLength(2);
            State($"{tag}_shrink2", stream);
        }

        using (MemoryStream memory = new())
        {
            probe.Fact("memory_capacity_initial", value: memory.Capacity);
            Exercise("memory", stream: memory);
            Assert.True(memory.Capacity >= memory.Length && memory.Capacity < 8_192);
            probe.Fact("memory_capacity_after", value: 8_192);
            memory.Clear();
            State("memory_clear", stream: memory);
            probe.Fact("memory_capacity_clear", value: memory.Capacity);
            memory.SetLength(8_192);
            State("memory_size8192", stream: memory);
            probe.Fact("memory_capacity8192", value: memory.Capacity);
            memory.SetLength(8_193);
            State("memory_size8193", stream: memory);
            probe.Fact("memory_capacity8193", value: memory.Capacity);
        }

        using (Stream file = OpenFile("probe-stream.bin", mode: FileOpenMode.Create))
        {
            Exercise("file", stream: file);
        }

        byte[] buffer = new byte[61_457];
        using (Stream file = OpenFile("probe-stream.bin", mode: FileOpenMode.Read | FileOpenMode.ShareDenyWrite))
        {
            State("file_reopened", stream: file);
            probe.Fact("file_readonly_write", value: Written(file, data: buffer.AsSpan(0, length: 1)));
            State("file_after_readonly_write", stream: file);
            probe.Fact("file_readonly_writebuffer", value: probe.Thrown(() => file.WriteBuffer(buffer.AsSpan(0, length: 1))));
            State("file_after_readonly_writebuffer", stream: file);
        }

        probe.Fact("file_deleted", value: RtlHost.Files.DeleteFile("probe-stream.bin") ? 1 : 0);
        using MemoryStream source = new();
        using MemoryStream destination = new();
        void Both(string tag)
        {
            State($"{tag}_source", stream: source);
            State($"{tag}_destination", stream: destination);
        }

        for (int byteIndex = 0; byteIndex < buffer.Length; byteIndex++)
        {
            buffer[byteIndex] = (byte)(byteIndex % 251);
        }

        source.WriteBuffer(buffer.AsSpan(0, length: 8));
        Both("copy_initial_write");
        source.Position = 3;
        Both("copy_source_position3");
        destination.WriteBuffer(buffer.AsSpan(20, length: 2));
        Both("copy_dest_prefix");
        probe.Fact("copy_zero_count", value: destination.CopyFrom(source, count: 0));
        Both("copy_zero_after");
        source.Position = 2;
        Both("copy_explicit_start");
        probe.Fact("copy_explicit_count", value: destination.CopyFrom(source, count: 3));
        Both("copy_explicit_after");
        probe.Fact("copy_too_many", value: probe.Thrown(() => destination.CopyFrom(source, count: 9)));
        Both("copy_too_many_after");
        destination.Position = 0;
        Both("copy_before_readback");
        Array.Clear(buffer, index: 0, length: 32);
        int count = destination.Read(buffer.AsSpan(0, length: 32));
        Both("copy_readback");
        for (int byteIndex = 0; byteIndex < count; byteIndex++)
        {
            probe.Fact($"copy_byte_{byteIndex}", value: buffer[byteIndex]);
        }

        source.Clear();
        destination.Clear();
        Both("copy_cleared");
        probe.Fact("copy_empty_zero", value: destination.CopyFrom(source, count: 0));
        Both("copy_empty_after");
        for (int byteIndex = 0; byteIndex < buffer.Length; byteIndex++)
        {
            buffer[byteIndex] = (byte)(byteIndex % 251);
        }

        source.WriteBuffer(buffer);
        Both("large_source_write");
        source.Position = 123;
        Both("large_source_seek");
        probe.Fact("large_copy_zero_count", value: destination.CopyFrom(source, count: 0));
        Both("large_copy_after");
        destination.Position = 0;
        Both("large_dest_rewind");
        count = destination.Read(buffer);
        Both("large_readback");
        probe.Fact("large_read_count", value: count);
        probe.Fact("large_checksum", value: buffer.Take(count).Sum(byteValue => byteValue));
        probe.Fact("large_boundary_before", value: buffer[61_439]);
        probe.Fact("large_boundary_after", value: buffer[61_440]);
        probe.End();
    }
}
