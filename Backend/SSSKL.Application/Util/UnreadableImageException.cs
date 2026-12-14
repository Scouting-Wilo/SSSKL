namespace SSSKL.Application.Util;

/// <summary>The data isn't an image the server can decode, or it is larger than <see cref="SafeImageLoader.MaxPixels"/>.</summary>
public sealed class UnreadableImageException(string message, Exception? innerException = null)
    : Exception(message, innerException);
