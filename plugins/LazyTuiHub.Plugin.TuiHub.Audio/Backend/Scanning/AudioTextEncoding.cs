using System.Text;

namespace LazyTuiHub.Plugin.TuiHub.Audio;

internal static class AudioTextEncoding
{
    private const int ShiftJisCodePage = 932;
    private const int Gb18030CodePage = 54936;
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true
    );
    private static readonly (Encoding Encoding, byte[] Preamble)[] BomEncodings =
    [
        (Encoding.UTF8, Encoding.UTF8.GetPreamble()),
        (Encoding.Unicode, Encoding.Unicode.GetPreamble()),
        (Encoding.BigEndianUnicode, Encoding.BigEndianUnicode.GetPreamble()),
    ];
    private static int providerRegistered;

    public static string ReadAutoDecodedText(string path)
    {
        EnsureCodePagesRegistered();
        var bytes = File.ReadAllBytes(path);
        return DecodeBytes(bytes);
    }

    public static string DecodeBytes(byte[] bytes)
    {
        EnsureCodePagesRegistered();
        if (bytes.Length == 0)
            return string.Empty;

        var span = bytes.AsSpan();
        foreach (var (encoding, preamble) in BomEncodings)
        {
            if (preamble.Length > 0 && span.StartsWith(preamble))
                return encoding.GetString(span[preamble.Length..]);
        }

        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            // Fall through to legacy East Asian CUE/LRC encodings.
        }

        if (TryDecodeStrict(ShiftJisCodePage, bytes, out var shiftJis))
            return shiftJis;
        if (TryDecodeStrict(Gb18030CodePage, bytes, out var gb))
            return gb;
        return Encoding.UTF8.GetString(bytes);
    }

    private static bool TryDecodeStrict(int codePage, byte[] bytes, out string text)
    {
        try
        {
            var encoding = Encoding.GetEncoding(
                codePage,
                EncoderFallback.ExceptionFallback,
                DecoderFallback.ExceptionFallback
            );
            text = encoding.GetString(bytes);
            return true;
        }
        catch (Exception error) when (error is DecoderFallbackException or ArgumentException or NotSupportedException)
        {
            text = string.Empty;
            return false;
        }
    }

    private static void EnsureCodePagesRegistered()
    {
        if (Interlocked.Exchange(ref providerRegistered, 1) == 0)
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }
}
