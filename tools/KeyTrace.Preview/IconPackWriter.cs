using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;
using KeyTrace.Native;

namespace KeyTrace.Preview;

internal static class IconPackWriter
{
    static readonly int[] s_icoSizes = [16, 32, 48, 64, 128, 256];

    static readonly (string Type, int Size)[] s_icnsEntries =
    [
        ("icp4", 16),
        ("icp5", 32),
        ("icp6", 64),
        ("ic07", 128),
        ("ic08", 256),
        ("ic09", 512),
        ("ic10", 1024),
        ("ic11", 32),
        ("ic12", 64),
        ("ic13", 256),
        ("ic14", 512),
    ];

    public static void WriteIco(string path)
    {
        byte[][] frames = new byte[s_icoSizes.Length][];
        for (int i = 0; i < s_icoSizes.Length; i++)
            frames[i] = s_icoSizes[i] >= 256 ? RenderPng(AppIconFactory.RenderAppIconRgba(s_icoSizes[i]), s_icoSizes[i]) : RenderDib(s_icoSizes[i]);

        using FileStream stream = File.Create(path);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)s_icoSizes.Length);

        int offset = 6 + 16 * s_icoSizes.Length;
        for (int i = 0; i < s_icoSizes.Length; i++)
        {
            byte dimension = s_icoSizes[i] >= 256 ? (byte)0 : (byte)s_icoSizes[i];
            writer.Write(dimension);
            writer.Write(dimension);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write((uint)frames[i].Length);
            writer.Write((uint)offset);
            offset += frames[i].Length;
        }

        for (int i = 0; i < frames.Length; i++)
            writer.Write(frames[i]);
    }

    public static void WriteIcns(string path)
    {
        var chunks = new List<(string Type, byte[] Data)>(s_icnsEntries.Length);
        long totalLength = 8;
        foreach ((string type, int size) in s_icnsEntries)
        {
            byte[] data = RenderPng(MacAppIcon.Render(size), size);
            chunks.Add((type, data));
            totalLength += 8 + data.Length;
        }

        using FileStream stream = File.Create(path);
        stream.Write("icns"u8);
        WriteBigEndian(stream, (uint)totalLength);
        foreach ((string type, byte[] data) in chunks)
        {
            for (int i = 0; i < 4; i++)
                stream.WriteByte((byte)type[i]);
            WriteBigEndian(stream, (uint)(8 + data.Length));
            stream.Write(data);
        }
    }

    static byte[] RenderPng(byte[] rgba, int size)
    {
        using Bitmap bitmap = Bitmap.FromRgbaUnpremultiplied(rgba, new PixelSize(size, size));
        return PngCodec.Encode(bitmap);
    }

    static byte[] RenderDib(int size)
    {
        byte[] rgba = AppIconFactory.RenderAppIconRgba(size);
        int maskStride = (size + 31) / 32 * 4;
        int pixelBytes = size * size * 4;
        int maskBytes = maskStride * size;
        byte[] frame = new byte[40 + pixelBytes + maskBytes];

        using var stream = new MemoryStream(frame);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(40u);
        writer.Write(size);
        writer.Write(size * 2);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write(0u);
        writer.Write((uint)(pixelBytes + maskBytes));
        writer.Write(0);
        writer.Write(0);
        writer.Write(0u);
        writer.Write(0u);

        for (int y = size - 1; y >= 0; y--)
        {
            int row = y * size * 4;
            for (int x = 0; x < size; x++)
            {
                int i = row + x * 4;
                writer.Write(rgba[i + 2]);
                writer.Write(rgba[i + 1]);
                writer.Write(rgba[i]);
                writer.Write(rgba[i + 3]);
            }
        }

        return frame;
    }

    static void WriteBigEndian(Stream stream, uint value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(buffer, value);
        stream.Write(buffer);
    }
}
