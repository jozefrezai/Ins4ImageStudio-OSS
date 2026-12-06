namespace Ins4ImageStudio.Services;

public sealed class VideoProviderException(
    int httpStatusCode,
    string publicMessage,
    Exception? innerException = null) : Exception(publicMessage, innerException)
{
    public int HttpStatusCode { get; } = httpStatusCode;
    public string PublicMessage { get; } = publicMessage;
}
