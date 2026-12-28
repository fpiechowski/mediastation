namespace MediaStation.Core.Tests;

/// <summary>The bytes of a made-up PNG: the signature, a content and the last chunk. It is no picture, but it has the marks that the covers need.</summary>
internal static class TestPng
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] End = [0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82];

    public static byte[] Of(params byte[] content) => [.. Signature, .. content, .. End];

    /// <summary>A PNG of exactly <paramref name="length"/> bytes.</summary>
    public static byte[] OfLength(int length) => Of(new byte[length - Signature.Length - End.Length]);
}
