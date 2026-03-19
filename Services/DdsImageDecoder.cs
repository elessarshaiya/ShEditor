using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ShEditor.Services;

public sealed class DdsImageDecoder
{
    private const int DdsHeaderSize = 124;
    private const int DdsPixelFormatSize = 32;
    private const int DdpfFourCc = 0x00000004;
    private const int DdpfRgb = 0x00000040;
    private const int DdpfAlphaPixels = 0x00000001;
    private const int DdpfLuminance = 0x00020000;
    private const int DdpfAlpha = 0x00000002;
    private const uint FourCcDx10 = 0x30315844; // DX10
    private const uint FourCcDxt1 = 0x31545844; // DXT1
    private const uint FourCcDxt3 = 0x33545844; // DXT3
    private const uint FourCcDxt5 = 0x35545844; // DXT5
    private const uint FourCcAti1 = 0x31495441; // ATI1
    private const uint FourCcAti2 = 0x32495441; // ATI2
    private const uint FourCcBc4U = 0x55344342; // BC4U
    private const uint FourCcBc4S = 0x53344342; // BC4S
    private const uint FourCcBc5U = 0x55354342; // BC5U
    private const uint FourCcBc5S = 0x53354342; // BC5S

    public BitmapSource Load(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream);

        var magic = reader.ReadUInt32();
        if (magic != 0x20534444) // "DDS "
            throw new InvalidOperationException("Not a DDS payload.");

        var headerSize = reader.ReadInt32();
        if (headerSize != DdsHeaderSize)
            throw new InvalidOperationException("Unsupported DDS header size.");

        _ = reader.ReadInt32(); // flags
        var height = reader.ReadInt32();
        var width = reader.ReadInt32();
        _ = reader.ReadInt32(); // pitch / linear size
        _ = reader.ReadInt32(); // depth
        _ = reader.ReadInt32(); // mipMapCount
        reader.ReadBytes(44);   // reserved1

        var pfSize = reader.ReadInt32();
        if (pfSize != DdsPixelFormatSize)
            throw new InvalidOperationException("Unsupported DDS pixel format header.");

        var pfFlags = reader.ReadInt32();
        var fourCC = reader.ReadUInt32();
        var rgbBitCount = reader.ReadInt32();
        var rMask = reader.ReadUInt32();
        var gMask = reader.ReadUInt32();
        var bMask = reader.ReadUInt32();
        var aMask = reader.ReadUInt32();
        _ = reader.ReadInt32(); // caps
        _ = reader.ReadInt32(); // caps2
        _ = reader.ReadInt32(); // caps3
        _ = reader.ReadInt32(); // caps4
        _ = reader.ReadInt32(); // reserved2

        if (fourCC == FourCcDx10)
            throw new NotSupportedException("DDS DX10 header is not supported by this build yet.");

        var data = reader.ReadBytes((int)(stream.Length - stream.Position));
        var pixels = DecodePixelData(data, width, height, pfFlags, fourCC, rgbBitCount, rMask, gMask, bMask, aMask);

        var bitmap = BitmapSource.Create(
            width,
            height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            pixels,
            width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] DecodePixelData(byte[] data, int width, int height, int pfFlags, uint fourCC, int rgbBitCount, uint rMask, uint gMask, uint bMask, uint aMask)
    {
        if ((pfFlags & DdpfFourCc) != 0)
        {
            return fourCC switch
            {
                FourCcDxt1 => DecodeDxt1(data, width, height),
                FourCcDxt3 => DecodeDxt3(data, width, height),
                FourCcDxt5 => DecodeDxt5(data, width, height),
                FourCcAti1 or FourCcBc4U => DecodeBc4(data, width, height, signedMode: false),
                FourCcBc4S => DecodeBc4(data, width, height, signedMode: true),
                FourCcAti2 or FourCcBc5U => DecodeBc5(data, width, height, signedMode: false),
                FourCcBc5S => DecodeBc5(data, width, height, signedMode: true),
                _ => throw new NotSupportedException($"Unsupported DDS FourCC: {FourCcToString(fourCC)}")
            };
        }

        if ((pfFlags & DdpfRgb) != 0)
            return DecodeUncompressedColor(data, width, height, rgbBitCount, rMask, gMask, bMask, aMask, (pfFlags & DdpfAlphaPixels) != 0);

        if ((pfFlags & DdpfLuminance) != 0)
            return DecodeLuminance(data, width, height, rgbBitCount, rMask, aMask);

        if ((pfFlags & DdpfAlpha) != 0 && rgbBitCount == 8)
            return DecodeAlphaOnly(data, width, height);

        throw new NotSupportedException("Unsupported DDS pixel format.");
    }

    private static byte[] DecodeUncompressedColor(byte[] input, int width, int height, int rgbBitCount, uint rMask, uint gMask, uint bMask, uint aMask, bool hasExplicitAlpha)
    {
        var bytesPerPixel = rgbBitCount / 8;
        if (rgbBitCount != 16 && rgbBitCount != 24 && rgbBitCount != 32)
            throw new NotSupportedException($"Unsupported uncompressed DDS bit depth: {rgbBitCount}");

        var expectedLength = width * height * bytesPerPixel;
        if (input.Length < expectedLength)
            throw new InvalidOperationException("DDS pixel data is smaller than expected.");

        var output = new byte[width * height * 4];
        for (int i = 0; i < width * height; i++)
        {
            ulong value = bytesPerPixel switch
            {
                2 => BitConverter.ToUInt16(input, i * 2),
                3 => (ulong)(input[i * 3 + 0] | (input[i * 3 + 1] << 8) | (input[i * 3 + 2] << 16)),
                4 => BitConverter.ToUInt32(input, i * 4),
                _ => throw new NotSupportedException()
            };

            byte r;
            byte g;
            byte b;
            byte a;

            if (rMask != 0 || gMask != 0 || bMask != 0)
            {
                r = ExtractChannel(value, rMask);
                g = ExtractChannel(value, gMask);
                b = ExtractChannel(value, bMask);
                a = (hasExplicitAlpha && aMask != 0) ? ExtractChannel(value, aMask) : (byte)255;
            }
            else
            {
                b = input[i * bytesPerPixel + 0];
                g = input[i * bytesPerPixel + 1];
                r = input[i * bytesPerPixel + 2];
                a = bytesPerPixel == 4 ? input[i * bytesPerPixel + 3] : (byte)255;
            }

            var dest = i * 4;
            output[dest + 0] = b;
            output[dest + 1] = g;
            output[dest + 2] = r;
            output[dest + 3] = a;
        }

        return output;
    }

    private static byte[] DecodeLuminance(byte[] input, int width, int height, int rgbBitCount, uint luminanceMask, uint alphaMask)
    {
        var bytesPerPixel = rgbBitCount / 8;
        if (rgbBitCount != 8 && rgbBitCount != 16)
            throw new NotSupportedException($"Unsupported DDS luminance bit depth: {rgbBitCount}");

        var expectedLength = width * height * bytesPerPixel;
        if (input.Length < expectedLength)
            throw new InvalidOperationException("DDS luminance data is smaller than expected.");

        var output = new byte[width * height * 4];
        for (int i = 0; i < width * height; i++)
        {
            ulong value = bytesPerPixel == 1 ? input[i] : BitConverter.ToUInt16(input, i * 2);
            var l = luminanceMask != 0 ? ExtractChannel(value, luminanceMask) : (byte)(value & 0xFF);
            var a = alphaMask != 0 ? ExtractChannel(value, alphaMask) : (byte)255;
            var dest = i * 4;
            output[dest + 0] = l;
            output[dest + 1] = l;
            output[dest + 2] = l;
            output[dest + 3] = a;
        }

        return output;
    }

    private static byte[] DecodeAlphaOnly(byte[] input, int width, int height)
    {
        var expectedLength = width * height;
        if (input.Length < expectedLength)
            throw new InvalidOperationException("DDS alpha data is smaller than expected.");

        var output = new byte[width * height * 4];
        for (int i = 0; i < width * height; i++)
        {
            var a = input[i];
            var dest = i * 4;
            output[dest + 0] = 255;
            output[dest + 1] = 255;
            output[dest + 2] = 255;
            output[dest + 3] = a;
        }

        return output;
    }

    private static byte[] DecodeBc4(byte[] data, int width, int height, bool signedMode)
    {
        var output = new byte[width * height * 4];
        var offset = 0;

        for (int y = 0; y < height; y += 4)
        {
            for (int x = 0; x < width; x += 4)
            {
                DecodeBc4Block(data, offset, signedMode, out var values);
                for (int py = 0; py < 4; py++)
                {
                    for (int px = 0; px < 4; px++)
                    {
                        var v = values[(py * 4) + px];
                        if ((uint)(x + px) >= (uint)width || (uint)(y + py) >= (uint)height)
                            continue;

                        var dest = (((y + py) * width) + (x + px)) * 4;
                        output[dest + 0] = v;
                        output[dest + 1] = v;
                        output[dest + 2] = v;
                        output[dest + 3] = 255;
                    }
                }

                offset += 8;
            }
        }

        return output;
    }

    private static byte[] DecodeBc5(byte[] data, int width, int height, bool signedMode)
    {
        var output = new byte[width * height * 4];
        var offset = 0;

        for (int y = 0; y < height; y += 4)
        {
            for (int x = 0; x < width; x += 4)
            {
                DecodeBc4Block(data, offset + 0, signedMode, out var redValues);
                DecodeBc4Block(data, offset + 8, signedMode, out var greenValues);

                for (int py = 0; py < 4; py++)
                {
                    for (int px = 0; px < 4; px++)
                    {
                        if ((uint)(x + px) >= (uint)width || (uint)(y + py) >= (uint)height)
                            continue;

                        var idx = (py * 4) + px;
                        var r = redValues[idx];
                        var g = greenValues[idx];
                        var b = ReconstructBc5Blue(r, g);

                        var dest = (((y + py) * width) + (x + px)) * 4;
                        output[dest + 0] = b;
                        output[dest + 1] = g;
                        output[dest + 2] = r;
                        output[dest + 3] = 255;
                    }
                }

                offset += 16;
            }
        }

        return output;
    }

    private static byte ReconstructBc5Blue(byte r, byte g)
    {
        var nx = (r / 127.5f) - 1f;
        var ny = (g / 127.5f) - 1f;
        var nz2 = 1f - (nx * nx) - (ny * ny);
        var nz = nz2 > 0f ? MathF.Sqrt(nz2) : 0f;
        var bz = (nz + 1f) * 127.5f;
        return (byte)Math.Clamp((int)MathF.Round(bz), 0, 255);
    }

    private static void DecodeBc4Block(byte[] data, int offset, bool signedMode, out byte[] values)
    {
        var endpoint0 = data[offset + 0];
        var endpoint1 = data[offset + 1];

        ulong indexBits = 0;
        for (int i = 0; i < 6; i++)
            indexBits |= (ulong)data[offset + 2 + i] << (8 * i);

        var palette = signedMode
            ? BuildSignedBc4Palette(unchecked((sbyte)endpoint0), unchecked((sbyte)endpoint1))
            : BuildUnsignedBc4Palette(endpoint0, endpoint1);

        values = new byte[16];
        for (int i = 0; i < 16; i++)
        {
            var paletteIndex = (int)((indexBits >> (i * 3)) & 0x7);
            values[i] = palette[paletteIndex];
        }
    }

    private static byte[] BuildUnsignedBc4Palette(byte a0, byte a1)
    {
        var palette = new byte[8];
        palette[0] = a0;
        palette[1] = a1;

        if (a0 > a1)
        {
            palette[2] = (byte)((6 * a0 + 1 * a1) / 7);
            palette[3] = (byte)((5 * a0 + 2 * a1) / 7);
            palette[4] = (byte)((4 * a0 + 3 * a1) / 7);
            palette[5] = (byte)((3 * a0 + 4 * a1) / 7);
            palette[6] = (byte)((2 * a0 + 5 * a1) / 7);
            palette[7] = (byte)((1 * a0 + 6 * a1) / 7);
        }
        else
        {
            palette[2] = (byte)((4 * a0 + 1 * a1) / 5);
            palette[3] = (byte)((3 * a0 + 2 * a1) / 5);
            palette[4] = (byte)((2 * a0 + 3 * a1) / 5);
            palette[5] = (byte)((1 * a0 + 4 * a1) / 5);
            palette[6] = 0;
            palette[7] = 255;
        }

        return palette;
    }

    private static byte[] BuildSignedBc4Palette(sbyte a0, sbyte a1)
    {
        var palette = new sbyte[8];
        palette[0] = a0;
        palette[1] = a1;

        if (a0 > a1)
        {
            palette[2] = (sbyte)((6 * a0 + 1 * a1) / 7);
            palette[3] = (sbyte)((5 * a0 + 2 * a1) / 7);
            palette[4] = (sbyte)((4 * a0 + 3 * a1) / 7);
            palette[5] = (sbyte)((3 * a0 + 4 * a1) / 7);
            palette[6] = (sbyte)((2 * a0 + 5 * a1) / 7);
            palette[7] = (sbyte)((1 * a0 + 6 * a1) / 7);
        }
        else
        {
            palette[2] = (sbyte)((4 * a0 + 1 * a1) / 5);
            palette[3] = (sbyte)((3 * a0 + 2 * a1) / 5);
            palette[4] = (sbyte)((2 * a0 + 3 * a1) / 5);
            palette[5] = (sbyte)((1 * a0 + 4 * a1) / 5);
            palette[6] = -128;
            palette[7] = 127;
        }

        var output = new byte[8];
        for (int i = 0; i < 8; i++)
        {
            var normalized = ((int)palette[i] + 128) * 255 / 255;
            output[i] = (byte)Math.Clamp(normalized, 0, 255);
        }
        return output;
    }

    private static byte ExtractChannel(ulong value, uint mask)
    {
        if (mask == 0)
            return 0;

        var shift = 0;
        while (((mask >> shift) & 1u) == 0u)
            shift++;

        var bits = 0;
        while ((shift + bits) < 32 && ((mask >> (shift + bits)) & 1u) != 0u)
            bits++;

        var channel = (value & mask) >> shift;
        var max = (1ul << bits) - 1ul;
        if (max == 0)
            return 0;
        return (byte)((channel * 255ul) / max);
    }

    private static string FourCcToString(uint fourCC)
    {
        var chars = new[]
        {
            (char)(fourCC & 0xFF),
            (char)((fourCC >> 8) & 0xFF),
            (char)((fourCC >> 16) & 0xFF),
            (char)((fourCC >> 24) & 0xFF)
        };
        return new string(chars);
    }

    private static byte[] DecodeDxt1(byte[] data, int width, int height)
    {
        var output = new byte[width * height * 4];
        var offset = 0;

        for (int y = 0; y < height; y += 4)
        {
            for (int x = 0; x < width; x += 4)
            {
                var c0 = BitConverter.ToUInt16(data, offset + 0);
                var c1 = BitConverter.ToUInt16(data, offset + 2);
                var lookup = BitConverter.ToUInt32(data, offset + 4);
                var colors = BuildDxt1Colors(c0, c1, transparentMode: true);
                WriteColorBlock(output, width, height, x, y, lookup, colors);
                offset += 8;
            }
        }

        return output;
    }

    private static byte[] DecodeDxt3(byte[] data, int width, int height)
    {
        var output = new byte[width * height * 4];
        var offset = 0;

        for (int y = 0; y < height; y += 4)
        {
            for (int x = 0; x < width; x += 4)
            {
                var alpha = BitConverter.ToUInt64(data, offset + 0);
                var c0 = BitConverter.ToUInt16(data, offset + 8);
                var c1 = BitConverter.ToUInt16(data, offset + 10);
                var lookup = BitConverter.ToUInt32(data, offset + 12);
                var colors = BuildDxt1Colors(c0, c1, transparentMode: false);

                for (int py = 0; py < 4; py++)
                {
                    for (int px = 0; px < 4; px++)
                    {
                        var pixelIndex = py * 4 + px;
                        var alpha4 = (byte)((alpha >> (pixelIndex * 4)) & 0xF);
                        var a = (byte)((alpha4 << 4) | alpha4);
                        var colorIndex = (int)((lookup >> (pixelIndex * 2)) & 0x3);
                        WritePixel(output, width, height, x + px, y + py, colors[colorIndex], a);
                    }
                }

                offset += 16;
            }
        }

        return output;
    }

    private static byte[] DecodeDxt5(byte[] data, int width, int height)
    {
        var output = new byte[width * height * 4];
        var offset = 0;

        for (int y = 0; y < height; y += 4)
        {
            for (int x = 0; x < width; x += 4)
            {
                var a0 = data[offset + 0];
                var a1 = data[offset + 1];
                ulong alphaBits = 0;
                for (int i = 0; i < 6; i++)
                    alphaBits |= (ulong)data[offset + 2 + i] << (8 * i);

                var alphas = BuildDxt5AlphaPalette(a0, a1);
                var c0 = BitConverter.ToUInt16(data, offset + 8);
                var c1 = BitConverter.ToUInt16(data, offset + 10);
                var lookup = BitConverter.ToUInt32(data, offset + 12);
                var colors = BuildDxt1Colors(c0, c1, transparentMode: false);

                for (int py = 0; py < 4; py++)
                {
                    for (int px = 0; px < 4; px++)
                    {
                        var pixelIndex = py * 4 + px;
                        var alphaIndex = (int)((alphaBits >> (pixelIndex * 3)) & 0x7);
                        var colorIndex = (int)((lookup >> (pixelIndex * 2)) & 0x3);
                        WritePixel(output, width, height, x + px, y + py, colors[colorIndex], alphas[alphaIndex]);
                    }
                }

                offset += 16;
            }
        }

        return output;
    }

    private static Color32[] BuildDxt1Colors(ushort c0, ushort c1, bool transparentMode)
    {
        var palette = new Color32[4];
        palette[0] = FromRgb565(c0, 255);
        palette[1] = FromRgb565(c1, 255);

        if (c0 > c1 || !transparentMode)
        {
            palette[2] = Interpolate(palette[0], palette[1], 2, 1, 3);
            palette[3] = Interpolate(palette[0], palette[1], 1, 2, 3);
        }
        else
        {
            palette[2] = Interpolate(palette[0], palette[1], 1, 1, 2);
            palette[3] = new Color32(0, 0, 0, 0);
        }

        return palette;
    }

    private static byte[] BuildDxt5AlphaPalette(byte a0, byte a1)
    {
        var palette = new byte[8];
        palette[0] = a0;
        palette[1] = a1;

        if (a0 > a1)
        {
            palette[2] = (byte)((6 * a0 + 1 * a1) / 7);
            palette[3] = (byte)((5 * a0 + 2 * a1) / 7);
            palette[4] = (byte)((4 * a0 + 3 * a1) / 7);
            palette[5] = (byte)((3 * a0 + 4 * a1) / 7);
            palette[6] = (byte)((2 * a0 + 5 * a1) / 7);
            palette[7] = (byte)((1 * a0 + 6 * a1) / 7);
        }
        else
        {
            palette[2] = (byte)((4 * a0 + 1 * a1) / 5);
            palette[3] = (byte)((3 * a0 + 2 * a1) / 5);
            palette[4] = (byte)((2 * a0 + 3 * a1) / 5);
            palette[5] = (byte)((1 * a0 + 4 * a1) / 5);
            palette[6] = 0;
            palette[7] = 255;
        }

        return palette;
    }

    private static void WriteColorBlock(byte[] output, int width, int height, int blockX, int blockY, uint lookup, Color32[] colors)
    {
        for (int py = 0; py < 4; py++)
        {
            for (int px = 0; px < 4; px++)
            {
                var pixelIndex = py * 4 + px;
                var colorIndex = (int)((lookup >> (pixelIndex * 2)) & 0x3);
                var color = colors[colorIndex];
                WritePixel(output, width, height, blockX + px, blockY + py, color, color.A);
            }
        }
    }

    private static void WritePixel(byte[] output, int width, int height, int x, int y, Color32 color, byte alpha)
    {
        if ((uint)x >= (uint)width || (uint)y >= (uint)height)
            return;

        var index = ((y * width) + x) * 4;
        output[index + 0] = color.B;
        output[index + 1] = color.G;
        output[index + 2] = color.R;
        output[index + 3] = alpha;
    }

    private static Color32 FromRgb565(ushort value, byte alpha)
    {
        var r = (byte)((((value >> 11) & 0x1F) * 255 + 15) / 31);
        var g = (byte)((((value >> 5) & 0x3F) * 255 + 31) / 63);
        var b = (byte)(((value & 0x1F) * 255 + 15) / 31);
        return new Color32(r, g, b, alpha);
    }

    private static Color32 Interpolate(Color32 a, Color32 b, int wa, int wb, int div)
    {
        return new Color32(
            (byte)((a.R * wa + b.R * wb) / div),
            (byte)((a.G * wa + b.G * wb) / div),
            (byte)((a.B * wa + b.B * wb) / div),
            (byte)((a.A * wa + b.A * wb) / div));
    }

    private readonly struct Color32
    {
        public Color32(byte r, byte g, byte b, byte a)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        public byte R { get; }
        public byte G { get; }
        public byte B { get; }
        public byte A { get; }
    }
}
